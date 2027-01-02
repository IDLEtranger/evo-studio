// VIA 协议 (v12) 与 HID 通信
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using HidSharp;

interface ILink : IDisposable
{
    string Name { get; }
    bool Alive { get; }
    byte[] Exchange(byte[] cmd); // 32 字节入, 32 字节出
}

class DeviceException : Exception { public DeviceException(string m) : base(m) { } }

// Windows 和 macOS 共用同一套 HID 实现 (HidSharp)
static class Hid
{
    const int Vid = 0x36B0, Wired = 0x300E, Receiver = 0x3002;
    const uint ViaUsage = 0xFF600061;
    public static bool IsReceiver(HidDevice d) { return d.ProductID == Receiver; }

    // EVO80 的 VIA 接口, 有线排在接收器前面
    public static List<HidDevice> Find()
    {
        return DeviceList.Local.GetHidDevices(Vid).Where(d => (d.ProductID == Wired || d.ProductID == Receiver) && IsVia(d)).OrderBy(IsReceiver).ToList();
    }
    static bool IsVia(HidDevice d)
    {
        try { return d.GetReportDescriptor().DeviceItems.Any(i => i.Usages.GetAllValues().Contains(ViaUsage)); }
        catch (Exception) { return false; } // 系统独占的键盘接口读不到描述符
    }
}

class HidLink : ILink
{
    readonly HidStream stream;
    public int Retries; // 超时重发次数, 正常应为 0
    readonly Queue<byte[]> inbox = new Queue<byte[]>();
    readonly object gate = new object();
    bool dead;
    public bool Alive { get { lock (inbox) return !dead; } }
    public string Name { get; private set; }

    public HidLink(HidDevice d)
    {
        Name = Hid.IsReceiver(d) ? "2.4G" : "有线";
        if (!d.TryOpen(out stream)) throw new DeviceException(OperatingSystem.IsMacOS()
            ? "无法打开键盘。请在 系统设置 > 隐私与安全性 > 输入监控 里允许 EVO80 Studio，然后重新打开软件"
            : "无法打开键盘接口，可能被其他改键软件或网页驱动占用");
        stream.ReadTimeout = Timeout.Infinite; stream.WriteTimeout = 800;
        new Thread(ReadLoop) { IsBackground = true, Name = "hid-read" }.Start();
    }

    void ReadLoop()
    {
        try
        {
            while (true)
            {
                var b = new byte[33];
                if (stream.Read(b, 0, 33) <= 0) break;
                lock (inbox) { inbox.Enqueue(b); Monitor.PulseAll(inbox); }
            }
        }
        catch (Exception) { } // 拔线, 睡眠断电或关闭
        lock (inbox) { dead = true; Monitor.PulseAll(inbox); }
    }

    // 回复的第 0 字节是原指令或 0xFF(不支持); 其余位置要与参数一致, 防止错配到迟到的旧回复
    static bool Matches(byte[] cmd, byte[] r)
    {
        if (r[1] != cmd[0] && r[1] != 0xFF) return false;
        int args;
        switch (cmd[0])
        {
            case 0x04: case 0x05: case 0x0E: case 0x0F: case 0x12: case 0x13: args = 3; break;
            case 0x07: case 0x08: args = 2; break;
            case 0x02: case 0x09: args = 1; break;
            default: args = 0; break;
        }
        for (int i = 1; i <= args; i++) if (r[i + 1] != cmd[i]) return false;
        return true;
    }

    public byte[] Exchange(byte[] cmd)
    {
        lock (gate)
        {
            var o = new byte[33];
            Array.Copy(cmd, 0, o, 1, cmd.Length);
            for (int attempt = 0; attempt < 2; attempt++)
            {
                if (attempt > 0) Retries++;
                lock (inbox) { if (dead) throw new DeviceException("键盘已断开"); inbox.Clear(); }
                try { stream.Write(o, 0, 33); }
                catch (TimeoutException) { throw new DeviceException("键盘没有响应"); }
                catch (Exception e) when (e is System.IO.IOException || e is ObjectDisposedException) { throw new DeviceException("键盘已断开"); }

                int end = Environment.TickCount + 500;
                lock (inbox)
                    while (true)
                    {
                        while (inbox.Count > 0)
                        {
                            var r = inbox.Dequeue();
                            if (!Matches(cmd, r)) continue;
                            var data = new byte[32];
                            Array.Copy(r, 1, data, 0, 32);
                            return data;
                        }
                        if (dead) throw new DeviceException("键盘已断开");
                        int left = end - Environment.TickCount;
                        if (left <= 0) break;
                        Monitor.Wait(inbox, left);
                    }
            }
            throw new DeviceException("键盘没有响应");
        }
    }

    public void Dispose() { stream.Dispose(); }
}

class Snapshot
{
    public int Layers;
    public ushort[] Keys;      // [层 * 96 + 行 * 16 + 列]
    public byte[] Macros;
    public byte[] Logo, Matrix; // 亮度, 效果, 速度, 色相, 饱和度
}

class Keyboard : IDisposable
{
    public const int Rows = 6, Cols = 16, PerLayer = Rows * Cols, Chunk = 28;
    public const byte LogoChannel = 2, MatrixChannel = 3;
    readonly ILink link;
    public int Layers, MacroCount, MacroSize;
    public string Name { get { return link.Name; } }
    public bool Alive { get { return link.Alive; } }
    public int Retries { get { var h = link as HidLink; return h == null ? 0 : h.Retries; } }

    public Keyboard(ILink l)
    {
        link = l;
        var v = Ask(0x01);
        int version = v[1] << 8 | v[2];
        if (version != 12) throw new DeviceException("固件的 VIA 协议版本是 " + version + ", 本软件只支持 12");
        Layers = Ask(0x11)[1];
        MacroCount = Ask(0x0C)[1];
        var s = Ask(0x0D);
        MacroSize = s[1] << 8 | s[2];
        if (Layers < 1 || Layers > 16 || MacroSize > 8192) throw new DeviceException("键盘返回的参数异常");
    }

    // 依次尝试所有接口, 返回第一个有回应的
    public static Keyboard Connect(out string error)
    {
        error = null;
        var paths = Hid.Find();
        foreach (var p in paths)
        {
            HidLink l = null;
            try { l = new HidLink(p); return new Keyboard(l); }
            catch (DeviceException e)
            {
                if (l != null) l.Dispose();
                if (error == null) error = Hid.IsReceiver(p) ? "检测到 2.4G 接收器, 但它不支持改设置。请插上 USB 线并切到有线模式" : e.Message;
            }
        }
        if (paths.Count == 0) error = "没有检测到 EVO80, 请插上 USB 线并切到有线模式";
        return null;
    }

    byte[] Ask(params byte[] cmd)
    {
        var r = link.Exchange(cmd);
        if (r[0] == 0xFF) throw new DeviceException("键盘不支持该操作 (0x" + cmd[0].ToString("X2") + ")");
        return r;
    }

    byte[] ReadBuffer(byte op, int size)
    {
        var data = new byte[size];
        for (int off = 0; off < size; off += Chunk)
        {
            int n = Math.Min(Chunk, size - off);
            Array.Copy(Ask(op, (byte)(off >> 8), (byte)off, (byte)n), 4, data, off, n);
        }
        return data;
    }

    void WriteBuffer(byte op, int off, byte[] data, int start, int n)
    {
        var c = new byte[4 + n];
        c[0] = op; c[1] = (byte)(off >> 8); c[2] = (byte)off; c[3] = (byte)n;
        Array.Copy(data, start, c, 4, n);
        Ask(c);
    }

    public ushort[] ReadKeys()
    {
        var b = ReadBuffer(0x12, Layers * PerLayer * 2);
        var k = new ushort[b.Length / 2];
        for (int i = 0; i < k.Length; i++) k[i] = (ushort)(b[i * 2] << 8 | b[i * 2 + 1]);
        return k;
    }

    public void SetKey(int layer, int row, int col, ushort code)
    {
        Ask(0x05, (byte)layer, (byte)row, (byte)col, (byte)(code >> 8), (byte)code);
        var r = Ask(0x04, (byte)layer, (byte)row, (byte)col);
        if ((r[4] << 8 | r[5]) != code) throw new DeviceException("写入后校验不一致");
    }

    public byte[] ReadMacros() { return ReadBuffer(0x0E, MacroSize); }

    public void WriteMacros(byte[] data)
    {
        if (data.Length != MacroSize || data[MacroSize - 1] != 0) throw new ArgumentException("宏数据长度不对");
        // 末字节非 0 时固件拒绝执行宏: 先标记, 写完整后再清除, 中途拔线也不会执行半截的宏
        WriteBuffer(0x0F, MacroSize - 1, new byte[] { 0xFF }, 0, 1);
        for (int off = 0; off < MacroSize - 1; off += Chunk)
            WriteBuffer(0x0F, off, data, off, Math.Min(Chunk, MacroSize - 1 - off));
        WriteBuffer(0x0F, MacroSize - 1, data, MacroSize - 1, 1);
        var back = ReadMacros();
        for (int i = 0; i < data.Length; i++) if (back[i] != data[i]) throw new DeviceException("宏写入后校验不一致");
    }

    public byte[] ReadLight(byte ch)
    {
        var c = Ask(0x08, ch, 4);
        int b = Ask(0x08, ch, 1)[3];
        // 固件怪癖: 按键灯亮度按 0-180 写入, 却按 0-255 读出 (实测)
        if (ch == MatrixChannel) b = (b * 180 + 254) / 255; // 固件向下取整, 这里向上取整
        return new[] { (byte)b, Ask(0x08, ch, 2)[3], Ask(0x08, ch, 3)[3], c[3], c[4] };
    }

    // 立即生效但不保存; SaveLight 才写入键盘存储
    // 给出 old 时只发送变化的项: 重发效果编号会让动画从头开始, 拖动滑块时会抖
    public void SetLight(byte ch, byte[] v, byte[] old = null)
    {
        // 按键灯关闭时固件会忽略颜色和亮度。先开再写，关闭放在最后。
        bool effect = old == null || old[1] != v[1];
        bool waking = effect && v[1] != 0 && old != null && old[1] == 0;
        if (effect && v[1] != 0) Ask(0x07, ch, 2, v[1]);
        // Logo 灯关闭后仍回报上一个效果编号，以零亮度确保熄灭。
        bool dark = ch == LogoChannel && v[1] == 0;
        if (old == null || waking || old[0] != v[0] || (dark && effect)) Ask(0x07, ch, 1, dark ? (byte)0 : v[0]);
        if (old == null || waking || old[2] != v[2]) Ask(0x07, ch, 3, v[2]);
        if (old == null || waking || old[3] != v[3] || old[4] != v[4]) Ask(0x07, ch, 4, v[3], v[4]);
        if (effect && v[1] == 0) Ask(0x07, ch, 2, 0);
    }

    public void VerifyLight(byte ch, byte[] expected)
    {
        var actual = ReadLight(ch);
        if (ch == LogoChannel && expected[1] == 0 && actual[0] == 0 && actual.AsSpan(2).SequenceEqual(expected.AsSpan(2))) return;
        if (!actual.SequenceEqual(expected))
            throw new InvalidOperationException((ch == MatrixChannel ? "按键灯" : "Logo 灯") +
                "参数回读不一致（亮度、效果、速度、色相、饱和度）。\n发送 " + string.Join(", ", expected) + "\n回读 " + string.Join(", ", actual));
    }
    public void SaveLight(byte ch) { Ask(0x09, ch); }

    public void SaveLights(byte[] logo, byte[] matrix, byte[] oldLogo = null, byte[] oldMatrix = null)
    {
        SetLight(LogoChannel, logo, oldLogo);
        SetLight(MatrixChannel, matrix, oldMatrix);
        VerifyLight(LogoChannel, logo);
        VerifyLight(MatrixChannel, matrix);
        SaveLight(LogoChannel);
        SaveLight(MatrixChannel);
    }

    public Snapshot Read()
    {
        return new Snapshot { Layers = Layers, Keys = ReadKeys(), Macros = ReadMacros(), Logo = ReadLight(LogoChannel), Matrix = ReadLight(MatrixChannel) };
    }

    // 只写有差异的键, 减少键盘存储的写入次数
    public void Write(Snapshot s)
    {
        if (s.Layers != Layers || s.Macros.Length != MacroSize) throw new DeviceException("备份与当前键盘不匹配");
        var now = ReadKeys();
        for (int i = 0; i < now.Length; i++)
            if (now[i] != s.Keys[i]) SetKey(i / PerLayer, i % PerLayer / Cols, i % Cols, s.Keys[i]);
        WriteMacros(s.Macros);
        SaveLights(s.Logo, s.Matrix);
    }

    public void Dispose() { link.Dispose(); }
}

// 内存里的假键盘, 用于测试和 --demo
class FakeLink : ILink
{
    public readonly byte[] Keys = new byte[4 * 96 * 2], Macros = new byte[338];
    public readonly byte[,] Light = new byte[4, 6];
    public int Writes, FailAfter = -1;
    public string Name { get { return "演示"; } }
    public bool Alive { get { return true; } }

    public FakeLink()
    {
        // 取自真实 EVO80 第 0 层
        ushort[] l0 = {
            0x29,0x3A,0x3B,0x3C,0x3D,0x3E,0x3F,0x40,0x41,0x42,0x43,0x44,0x45,0x46,0x47,0x48,
            0x35,0x1E,0x1F,0x20,0x21,0x22,0x23,0x24,0x25,0x26,0x27,0x2D,0x2E,0x2A,0x49,0x4A,
            0x2B,0x14,0x1A,0x08,0x15,0x17,0x1C,0x18,0x0C,0x12,0x13,0x2F,0x30,0x31,0x4C,0x4D,
            0x39,0x04,0x16,0x07,0x09,0x0A,0x0B,0x0D,0x0E,0x0F,0x33,0x34,0x32,0x28,0x4B,0x4E,
            0xE1,0x64,0x1D,0x1B,0x06,0x19,0x05,0x11,0x10,0x36,0x37,0x38,0x68,0xE5,0x52,0,
            0xE0,0xE3,0xE2,0,0x39,0x2C,0,0,0x28,0xE6,0xE7,0x5222,0xE4,0x50,0x51,0x4F };
        for (int i = 0; i < 384; i++)
        {
            ushort k = i < 96 ? l0[i] : (ushort)1;
            Keys[i * 2] = (byte)(k >> 8); Keys[i * 2 + 1] = (byte)k;
        }
        byte[] a = { 45, 1, 2, 0, 255 }, b = { 84, 1, 207, 208, 255 };
        for (int i = 0; i < 5; i++) { Light[2, i + 1] = a[i]; Light[3, i + 1] = b[i]; }
    }

    public byte[] Exchange(byte[] cmd)
    {
        var r = new byte[32];
        Array.Copy(cmd, r, cmd.Length);
        int off = r[1] << 8 | r[2], key = ((r[1] * 6 + r[2]) * 16 + r[3]) * 2;
        bool write = cmd[0] == 0x05 || cmd[0] == 0x0F || cmd[0] == 0x07;
        if (write && FailAfter >= 0 && Writes >= FailAfter) throw new DeviceException("键盘已断开");
        if (write) Writes++;
        bool light = r[1] == 2 || r[1] == 3;
        switch (cmd[0])
        {
            case 0x01: r[1] = 0; r[2] = 12; break;
            case 0x11: r[1] = 4; break;
            case 0x0C: r[1] = 16; break;
            case 0x0D: r[1] = 1; r[2] = 0x52; break;
            case 0x04: r[4] = Keys[key]; r[5] = Keys[key + 1]; break;
            case 0x05: Keys[key] = r[4]; Keys[key + 1] = r[5]; break;
            case 0x0E: Array.Copy(Macros, off, r, 4, r[3]); break;
            case 0x0F: Array.Copy(r, 4, Macros, off, r[3]); break;
            case 0x12: Array.Copy(Keys, off, r, 4, r[3]); break;
            case 0x07: if (!light) { r[0] = 0xFF; break; } Light[r[1], r[2]] = r[3]; if (r[2] == 4) Light[r[1], 5] = r[4]; break;
            case 0x08: if (!light) { r[0] = 0xFF; break; } r[3] = Light[r[1], r[2]]; if (r[1] == 3 && r[2] == 1) r[3] = (byte)(r[3] * 255 / 180); if (r[2] == 4) r[4] = Light[r[1], 5]; break;
            case 0x09: break;
            default: r[0] = 0xFF; break;
        }
        return r;
    }
    public void Dispose() { }
}
