// Evo80Studio.exe --selftest : 用假键盘测试, 不碰真键盘
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Input;
using Avalonia.Media;

static class Tests
{
    // --shots 已初始化图形后端。只画键帽，检查每个点击中心是否被覆盖。
    public sealed class KeyRenderTest : KeyCanvas
    {
        public void Run()
        {
            Measure(new Size(900, 350));
            Arrange(new Rect(0, 0, 900, 350));
            Keys = new ushort[Keyboard.PerLayer];
            Array.Fill(Keys, (ushort)4);
            foreach (double scale in new[] { 1, 1.25, 2 })
            {
                using var caps = RenderCache.Bake(Bounds.Size, scale, DrawKeys);
                using var output = new RenderTargetBitmap(new PixelSize(900, 350), new Vector(96, 96));
                using (var g = output.CreateDrawingContext()) RenderCache.Stamp(g, caps, scale);
                using var pixel = new WriteableBitmap(new PixelSize(1, 1), new Vector(96, 96), Avalonia.Platform.PixelFormat.Bgra8888, Avalonia.Platform.AlphaFormat.Premul);
                using var buffer = pixel.Lock();
                foreach (var key in KeyMap.Keys)
                {
                    var p = Center(key);
                    output.CopyPixels(new PixelRect((int)p.X, (int)p.Y, 1, 1), buffer.Address, 4, 4);
                    if (System.Runtime.InteropServices.Marshal.ReadByte(buffer.Address, 3) < 250)
                        throw new InvalidOperationException($"Missing key {key.Index} at scale {scale}");
                }
            }
        }
    }
    static int failed;
    static void Check(string name, bool ok) { Console.WriteLine((ok ? "PASS " : "FAIL ") + name); if (!ok) failed++; }
    static bool Throws<T>(Action a) where T : Exception { try { a(); return false; } catch (T) { return true; } }

    // 逐条计时, 找出慢或丢失的回复
    public static int Timing()
    {
        string err;
        using (var k = Keyboard.Connect(out err))
        {
            if (k == null) { Console.WriteLine(err); return 1; }
            var s = k.ReadLight(3);
            Console.WriteLine(k.Name + " matrix " + string.Join(",", s));
            var total = System.Diagnostics.Stopwatch.StartNew();
            var reads = new List<long>(); var writes = new List<long>();
            for (int i = 0; i < 60 && total.ElapsedMilliseconds < 25000; i++)
            {
                var w = System.Diagnostics.Stopwatch.StartNew();
                try { k.ReadLight(3); } catch (DeviceException e) { Console.WriteLine("read " + i + ": " + e.Message); break; }
                reads.Add(w.ElapsedMilliseconds); w.Restart();
                try { k.SetLight(3, s); } catch (DeviceException e) { Console.WriteLine("write " + i + ": " + e.Message); break; }
                writes.Add(w.ElapsedMilliseconds);
            }
            Console.WriteLine("reads  ms: " + string.Join(" ", reads));
            Console.WriteLine("writes ms: " + string.Join(" ", writes));
            Console.WriteLine("matrix " + string.Join(",", k.ReadLight(3)) + "  retries " + k.Retries);
        }
        return 0;
    }

    // 真键盘: 先备份, 写入后校验, 最后恢复原样. 只动一个空键位和宏区, 灯光不保存
    public static int Device()
    {
        string err;
        using (var k = Keyboard.Connect(out err))
        {
            if (k == null) { Console.WriteLine(err); return 1; }
            var s0 = k.Read();
            string path = Path.Combine(Backup.Dir, "before-devicetest-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".json");
            Backup.Save(path, s0);
            Console.WriteLine("backup: " + path);
            const int layer = 3, row = 5, col = 11;
            int idx = layer * Keyboard.PerLayer + row * Keyboard.Cols + col;
            if (s0.Keys[idx] != 0) { Console.WriteLine("测试键位不是空的, 已跳过"); return 1; }
            try
            {
                k.SetKey(layer, row, col, 0x73);
                Check("真键盘改键", k.ReadKeys()[idx] == 0x73);
                var list = Macro.Split(s0.Macros, k.MacroCount);
                list[15] = Macro.Encode(new List<Step> { new Step { Kind = StepKind.Down, Key = 0xE0 }, new Step { Kind = StepKind.Tap, Key = 6 }, new Step { Kind = StepKind.Up, Key = 0xE0 }, new Step { Kind = StepKind.Delay, Ms = 50 } });
                var data = Macro.Join(list, k.MacroSize);
                k.WriteMacros(data);
                Check("真键盘写宏", k.ReadMacros().SequenceEqual(data));
                var l = new byte[] { 60, 1, 128, 85, 255 };
                k.SetLight(Keyboard.MatrixChannel, l);
                var got = k.ReadLight(Keyboard.MatrixChannel);
                Console.WriteLine("light set " + string.Join(",", l) + " got " + string.Join(",", got));
                Check("真键盘灯光", got.SequenceEqual(l));
            }
            finally
            {
                k.SetKey(layer, row, col, s0.Keys[idx]);
                k.WriteMacros(s0.Macros);
                k.SetLight(Keyboard.MatrixChannel, s0.Matrix);
            }
            var s1 = k.Read();
            Check("无超时重发", k.Retries == 0);
            Check("已恢复原样", s1.Keys.SequenceEqual(s0.Keys) && s1.Macros.SequenceEqual(s0.Macros) && s1.Logo.SequenceEqual(s0.Logo) && s1.Matrix.SequenceEqual(s0.Matrix));
        }
        return failed == 0 ? 0 : 1;
    }

    // 仅测试易失性灯光参数，不写入键盘存储。
    public static int LightDevice()
    {
        using var k = Keyboard.Connect(out string error);
        if (k == null) { Console.WriteLine(error); return 1; }
        foreach (var ch in new[] { Keyboard.LogoChannel, Keyboard.MatrixChannel })
        {
            bool matrix = ch == Keyboard.MatrixChannel;
            var original = k.ReadLight(ch);
            Console.WriteLine($"channel {ch} original {string.Join(",", original)}");
            try
            {
                for (int fx = 0; fx <= (matrix ? 45 : 9); fx++)
                {
                    var request = new byte[] { (byte)(10 + fx % 6), (byte)fx, (byte)(matrix ? fx * 5 : fx % 5), (byte)(fx * 37 % 256), (byte)(255 - fx * 4) };
                    k.SetLight(ch, request);
                    if (fx < 2) System.Threading.Thread.Sleep(150);
                    try { k.VerifyLight(ch, request); }
                    catch (InvalidOperationException e) { Check(e.Message, false); }
                }
                var off = new byte[] { 13, 0, 2, 100, 180 };
                var edit = new byte[] { 15, 0, 3, 120, 230 };
                var on = new byte[] { 15, 1, 3, 120, 230 };
                k.SetLight(ch, off);
                k.SetLight(ch, edit, off);
                var whileOff = k.ReadLight(ch);
                Check($"channel {ch} off", matrix ? whileOff[1] == 0 : whileOff[0] == 0);
                k.SetLight(ch, on, edit);
                Check($"channel {ch} wake", k.ReadLight(ch).SequenceEqual(on));
            }
            finally
            {
                k.SetLight(ch, original);
                Check($"channel {ch} restored", k.ReadLight(ch).SequenceEqual(original));
            }
        }
        Console.WriteLine($"mismatches {failed}, retries {k.Retries}");
        return failed == 0 ? 0 : 1;
    }

    public static int Run()
    {
        var f = new FakeLink();
        var k = new Keyboard(f);
        Check("连接参数", k.Layers == 4 && k.MacroCount == 16 && k.MacroSize == 338);
        var s0 = k.Read();
        Check("读取键位", s0.Keys[0] == 0x29 && s0.Keys[91] == 0x5222 && s0.Keys[96] == 1);
        k.SetKey(3, 5, 15, 0x7E09);
        Check("改最后一个键", k.ReadKeys()[383] == 0x7E09);

        var steps = new List<Step> {
            new Step { Kind = StepKind.Text, Text = "Hi 1|2\n" }, new Step { Kind = StepKind.Down, Key = 0xE0 },
            new Step { Kind = StepKind.Tap, Key = 6 }, new Step { Kind = StepKind.Up, Key = 0xE0 },
            new Step { Kind = StepKind.Delay, Ms = 250 }, new Step { Kind = StepKind.Text, Text = "42" } };
        var enc = Macro.Encode(steps);
        Check("宏往返一致", Macro.Encode(Macro.Decode(enc)).SequenceEqual(enc) && Macro.Decode(enc).Count == 6);
        Check("延时后的数字不混淆", Macro.Decode(enc)[4].Ms == 250 && Macro.Decode(enc)[5].Text == "42");
        Check("拒绝中文", Throws<FormatException>(() => Macro.Encode(new List<Step> { new Step { Kind = StepKind.Text, Text = "你" } })));
        var list = Macro.Split(s0.Macros, 16);
        list[0] = enc; list[15] = new byte[] { (byte)'z' };
        k.WriteMacros(Macro.Join(list, 338));
        var back = Macro.Split(k.ReadMacros(), 16);
        Check("宏写入读回", back[0].SequenceEqual(enc) && back[1].Length == 0 && back[15].Length == 1);
        list[1] = Enumerable.Repeat((byte)'a', 400).ToArray();
        Check("宏超长被拒绝", Throws<FormatException>(() => Macro.Join(list, 338)));
        list[1] = Enumerable.Repeat((byte)'a', 338 - Macro.Used(list) + 400).ToArray();
        Check("宏刚好写满", Macro.Used(list) == 338 && Macro.Join(list, 338)[337] == 0);

        f.FailAfter = f.Writes + 4;
        Check("写宏时断线会报错", Throws<DeviceException>(() => k.WriteMacros(Macro.Join(list, 338))));
        Check("断线后半截宏被禁用", f.Macros[337] == 0xFF);
        f.FailAfter = -1;

        k.SetLight(3, new byte[] { 100, 5, 30, 10, 200 });
        Check("灯光往返", k.ReadLight(3).SequenceEqual(new byte[] { 100, 5, 30, 10, 200 }) && k.ReadLight(2)[0] == 45);

        f.Writes = 0;
        k.SetLight(3, new byte[] { 90, 5, 30, 10, 200 }, new byte[] { 100, 5, 30, 10, 200 });
        Check("只发送变化的灯光项", f.Writes == 1 && k.ReadLight(3)[0] == 90);
        var near = new Func<Color, Color, bool>((a, b) => Math.Abs(a.R - b.R) + Math.Abs(a.G - b.G) + Math.Abs(a.B - b.B) <= 24); // 固件色相只有 256 档, 靠近原色处一档就差 21
        bool back2 = true;
        for (int h = 0; h < 360; h += 5)
            foreach (double s in new[] { 0, 0.2, 0.5, 0.8, 1 })
            {
                var c = LedColor.Hue(h, s); var d = LedColor.ToDevice(c);
                if (!near(LedColor.ToScreen(d[0], d[1]), c)) { back2 = false; Console.WriteLine("  " + c + " -> " + LedColor.ToScreen(d[0], d[1])); }
            }
        Check("颜色换算往返一致", back2);
        Check("三原色不变", LedColor.ToDevice(Colors.Red).SequenceEqual(new byte[] { 0, 255 }) && LedColor.ToDevice(Colors.Lime).SequenceEqual(new byte[] { 85, 255 }) && LedColor.ToDevice(Colors.Blue).SequenceEqual(new byte[] { 170, 255 }));
        Console.WriteLine("  浅青 #CCFFFF 旧饱和度 51, 新 " + LedColor.ToDevice(Color.FromRgb(204, 255, 255))[1] + "; 橙 #FF8000 旧色相 21, 新 " + LedColor.ToDevice(Color.FromRgb(255, 128, 0))[0]);
        bool allMatch = true;
        for (int v = 0; v <= 180; v++) { k.SetLight(3, new byte[] { (byte)v, 1, 1, 1, 1 }); allMatch &= k.ReadLight(3)[0] == v; }
        Check("按键灯亮度 0-180 读写一致", allMatch);
        var off = new byte[] { 12, 0, 2, 90, 250 };
        k.SaveLights(off, off);
        Check("Logo 关闭时亮度归零", k.ReadLight(2)[0] == 0);
        var on = new byte[] { 12, 1, 2, 90, 250 };
        k.SaveLights(on, on, off, off);
        Check("重新开启恢复亮度和颜色", k.ReadLight(2).SequenceEqual(on) && k.ReadLight(3).SequenceEqual(on));
        Check("拒绝回读不一致", Throws<InvalidOperationException>(() => k.VerifyLight(3, off)));

        var diffuser = new LightDiffuser();
        Array.Fill(diffuser.Colors, System.Numerics.Vector3.UnitX);
        var red = diffuser.At(2.25, 0.5);
        diffuser.Colors[KeyMap.Keys.First(p => p.X == 2.25 && p.Y == 0).Index] = System.Numerics.Vector3.UnitZ;
        var seam = diffuser.At(2.25, 0.5);
        Check("单色不偏色，红蓝键缝连续混合", Math.Abs(red.X - 1) < 0.001 && red.Z == 0 &&
            seam.X > 0.3 && seam.Z > 0.3 && Math.Abs(seam.X + seam.Z - 1) < 0.001 &&
            diffuser.At(2, 0.5).X > seam.X && seam.X > diffuser.At(2.5, 0.5).X);

        string tmp = Path.GetTempFileName();
        try
        {
            Backup.Save(tmp, s0);
            k.Write(Backup.Load(tmp));
            var s1 = k.Read();
            Check("备份还原", s1.Keys.SequenceEqual(s0.Keys) && s1.Macros.SequenceEqual(s0.Macros) && s1.Logo.SequenceEqual(s0.Logo) && s1.Matrix.SequenceEqual(s0.Matrix));
            int w = f.Writes; f.Writes = 0; k.Write(s0);
            Check("还原不重复写相同键", f.Writes == 15 + 8); // 宏 15 包, 灯光 8 项, 键位 0
            File.WriteAllText(tmp, "{\"keyboard\":\"EVO80\",\"layers\":4,\"keys\":[1]}");
            Check("损坏的备份被拒绝", Throws<FormatException>(() => Backup.Load(tmp)));
        }
        finally { File.Delete(tmp); }

        Check("布局 88 键无重复", KeyMap.Keys.Count == 88 && KeyMap.Keys.Select(p => p.Index).Distinct().Count() == 88);
        bool overlap = KeyMap.Keys.Any(a => KeyMap.Keys.Any(b => a != b && a.Y == b.Y && a.X < b.X + b.W && b.X < a.X + a.W));
        Check("布局不重叠不越界", !overlap && KeyMap.Keys.All(p => p.X + p.W <= KeyMap.Width));
        Check("布局上每个键都有默认功能", KeyMap.Keys.All(p => s0.Keys[p.Index] != 0));
        Check("键名", Codes.Label(0x29) == "Esc" && Codes.Label(0x31) == "\\" && Codes.Label(0x38) == "/" && Codes.Label(0x39) == "Caps" && Codes.Label(0x52) == "↑" && Codes.Label(0x63) == "Num ." && Codes.Label(0xE7) == "R Win");
        Check("键帽文字全为英文且不超过两行", Codes.Groups.SelectMany(x => x.Value).All(x => x.Cap.Split('\n').Length <= 2 && x.Cap.All(ch => ch < 0x3000)));
        Check("Mac 层叫法", Codes.Cap(0x0A21, true) == "Screen\nShot" && Codes.Label(0x0A21, true) == "Shift+Cmd+4" && Codes.Label(0xE2, true) == "L Option" && Codes.Cap(0xE7, true) == "Cmd"
            && Codes.Label(0x0A21) == "Shift+Win+4" && Codes.Cap(0xE3) == "Win" && Codes.Label(0x7E06, true) == "Win Lock");
        Check("组合键名", Codes.Label(0x0106) == "Ctrl+C" && Codes.Label(0x0A16) == "Shift+Win+S");
        Check("录制映射", Codes.FromKey(PhysicalKey.Z) == 0x1D && Codes.FromKey(PhysicalKey.ArrowUp) == 0x52 && Codes.FromKey(PhysicalKey.ShiftRight) == 0xE5 && Codes.FromKey(PhysicalKey.NumPadDecimal) == 0x63 && Codes.FromKey(PhysicalKey.ContextMenu) == 0x65 && Codes.FromKey(PhysicalKey.F24) == 0x73);
        Console.WriteLine(failed == 0 ? "ALL PASS" : failed + " FAILED");
        return failed == 0 ? 0 : 1;
    }
}
