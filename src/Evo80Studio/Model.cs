// 键码表, 键位布局, 宏编码, 备份文件
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using Avalonia.Input;

// Cap: 键帽文字 (英文, 可分两行); Label: 单行英文名; Tip: 中文说明
class KeyDef { public ushort Code; public string Cap, Label, Tip; }

static class Codes
{
    public static readonly List<KeyValuePair<string, List<KeyDef>>> Groups = new List<KeyValuePair<string, List<KeyDef>>>();
    static readonly Dictionary<ushort, KeyDef> map = new Dictionary<ushort, KeyDef>();
    static List<KeyDef> cur;

    static void Group(string name) { cur = new List<KeyDef>(); Groups.Add(new KeyValuePair<string, List<KeyDef>>(name, cur)); }
    static void Add(int code, string cap, string tip = null, string label = null)
    {
        label = label ?? cap.Replace('\n', ' ');
        var k = new KeyDef { Code = (ushort)code, Cap = cap, Label = label, Tip = tip ?? label };
        cur.Add(k); map[k.Code] = k;
    }
    static void Run(int first, string labels) { foreach (var s in labels.Split(' ')) Add(first++, s); }

    static Codes()
    {
        Group("基础");
        Run(0x04, "A B C D E F G H I J K L M N O P Q R S T U V W X Y Z 1 2 3 4 5 6 7 8 9 0 Enter Esc Backspace Tab Space - = [ ] \\");
        Run(0x33, "; ' ` , . / Caps");
        Add(0x64, "ISO \\");
        string[] mod = { "Ctrl", "Shift", "Alt", "Win" };
        for (int i = 0; i < 8; i++) Add(0xE0 + i, mod[i % 4], (i < 4 ? "左 " : "右 ") + mod[i % 4], (i < 4 ? "L " : "R ") + mod[i % 4]);
        Group("功能与导航");
        Run(0x3A, "F1 F2 F3 F4 F5 F6 F7 F8 F9 F10 F11 F12");
        Add(0x46, "Print", "截屏 Print Screen"); Add(0x47, "Scroll", "Scroll Lock"); Add(0x48, "Pause");
        Run(0x49, "Insert Home PgUp Delete End PgDn → ← ↓ ↑");
        Run(0x68, "F13 F14 F15 F16 F17 F18 F19 F20 F21 F22 F23 F24");
        Add(0x65, "Menu", "菜单键");
        Group("小键盘");
        Add(0x53, "Num\nLock", "小键盘锁定");
        string pad = "/*-+E1234567890.";
        for (int i = 0; i < pad.Length; i++) { string s = pad[i] == 'E' ? "Enter" : pad[i].ToString(); Add(0x54 + i, "Num\n" + s, "小键盘 " + s); }
        Group("媒体与系统");
        Add(0xA8, "Mute", "静音"); Add(0xA9, "Vol +", "音量增大"); Add(0xAA, "Vol -", "音量减小"); Add(0xAB, "Next\nTrack", "下一曲"); Add(0xAC, "Prev\nTrack", "上一曲");
        Add(0xAD, "Stop", "停止播放"); Add(0xAE, "Play\nPause", "播放 / 暂停"); Add(0xBD, "Screen\nBright+", "屏幕变亮"); Add(0xBE, "Screen\nBright-", "屏幕变暗");
        Add(0xB2, "Calc", "计算器"); Add(0xB3, "My PC", "我的电脑"); Add(0xB4, "Web\nSearch", "浏览器搜索"); Add(0xB5, "Web\nHome", "浏览器主页");
        Add(0xB6, "Web\nBack", "浏览器后退"); Add(0xB7, "Web\nForward", "浏览器前进"); Add(0xB8, "Web\nStop", "浏览器停止"); Add(0xB9, "Web\nRefresh", "浏览器刷新");
        Add(0xAF, "Media\nPlayer", "打开播放器"); Add(0xB1, "Mail", "邮件"); Add(0xA5, "Power", "关机"); Add(0xA6, "Sleep", "睡眠"); Add(0xA7, "Wake", "唤醒");
        Group("鼠标");
        Add(0xD1, "Left\nClick", "鼠标左键"); Add(0xD2, "Right\nClick", "鼠标右键"); Add(0xD3, "Middle\nClick", "鼠标中键"); Add(0xD4, "Mouse\nBack", "鼠标侧键后退"); Add(0xD5, "Mouse\nForward", "鼠标侧键前进");
        Add(0xCD, "Mouse\n↑", "鼠标上移"); Add(0xCE, "Mouse\n↓", "鼠标下移"); Add(0xCF, "Mouse\n←", "鼠标左移"); Add(0xD0, "Mouse\n→", "鼠标右移");
        Add(0xD9, "Wheel\n↑", "滚轮向上"); Add(0xDA, "Wheel\n↓", "滚轮向下"); Add(0xDB, "Wheel\n←", "滚轮向左"); Add(0xDC, "Wheel\n→", "滚轮向右");
        Group("宏");
        for (int i = 0; i < 16; i++) Add(0x7700 + i, "Macro\n" + i, "执行宏 " + i);
        Group("层");
        for (int i = 0; i < 4; i++) Add(0x5220 + i, "Fn\nLayer " + i, "按住时切到第 " + i + " 层");
        for (int i = 0; i < 4; i++) Add(0x5260 + i, "Toggle\nLayer " + i, "按一下打开或关闭第 " + i + " 层");
        for (int i = 0; i < 4; i++) Add(0x5200 + i, "Go to\nLayer " + i, "切到第 " + i + " 层并停留");
        Group("键盘与灯光");
        string[] kb = { "2.4G|2.4G 模式", "BT 1|蓝牙 1", "BT 2|蓝牙 2", "BT 3|蓝牙 3", "Wired|有线模式", "Battery|查看电量", "Win\nLock|锁定 Win 键", "NKRO\n6KRO|全键 / 六键无冲切换", "Light\nOn/Off|按键灯开关", "Siri|Siri" };
        for (int i = 0; i < kb.Length; i++) { var p = kb[i].Split('|'); Add(0x7E00 + i, p[0], p[1]); }
        string[] act = { "On/Off|开关", "Next|下一个效果", "Prev|上一个效果", "Hue +|色相增加", "Hue -|色相减少", "Sat +|饱和度增加", "Sat -|饱和度减少", "Bright+|亮度增加", "Bright-|亮度减少", "Speed +|速度加快", "Speed -|速度减慢" };
        for (int i = 0; i < act.Length; i++) { var p = act[i].Split('|'); Add(0x7E0A + i, "Logo\n" + p[0], "Logo 灯" + p[1]); }
        for (int i = 0; i < act.Length; i++) { var p = act[i].Split('|'); Add(0x7820 + i, "Light\n" + (i == 0 ? "Toggle" : p[0]), "按键灯" + p[1]); }
        Group("特殊");
        Add(0, "", "无，按下没有任何反应", "None"); Add(1, "▽", "透传，使用下面一层的设置", "Transparent");
        Add(0x7C03, "Factory\nReset", "恢复出厂。注意：按下会清空键盘里的全部设置（出厂在 Fn+Del）");
    }

    // Mac 层里同一个键码叫法不同: Win = Cmd, Alt = Option
    public static bool IsMac(int layer) { return layer == 1 || layer == 3; }
    static string Name(ushort c, string s, bool mac)
    {
        return mac && (c == 0xE2 || c == 0xE3 || c == 0xE6 || c == 0xE7) ? s.Replace("Alt", "Option").Replace("Win", "Cmd") : s;
    }
    // Mac 截图快捷键 Shift+Cmd+3/4/5
    static bool IsMacShot(ushort c, bool mac) { return mac && c >= 0x0A20 && c <= 0x0A22; }

    // 单行英文名
    public static string Label(ushort c, bool mac = false)
    {
        KeyDef k;
        if (map.TryGetValue(c, out k)) return Name(c, k.Label, mac);
        if (c >= 0x0100 && c < 0x2000) return Mods(c >> 8, mac) + Label((ushort)(c & 0xFF), mac);
        if (c >= 0x2000 && c < 0x4000) return Label((ushort)(c & 0xFF), mac) + " / " + Mods(c >> 8 & 0x1F, mac).TrimEnd('+');
        if (c >= 0x4000 && c < 0x5000) return Label((ushort)(c & 0xFF), mac) + " / Layer " + (c >> 8 & 0xF);
        if (c >= 0x7E00 && c < 0x7E40) return "Custom " + (c - 0x7E00);
        return "0x" + c.ToString("X4");
    }

    // 键帽文字, 最多两行
    public static string Cap(ushort c, bool mac = false)
    {
        KeyDef k;
        if (IsMacShot(c, mac)) return "Screen\nShot";
        if (map.TryGetValue(c, out k)) return Name(c, k.Cap, mac);
        if (c >= 0x0100 && c < 0x2000) return ShortMods(c >> 8, mac) + " +\n" + Label((ushort)(c & 0xFF), mac);
        if (c >= 0x2000 && c < 0x4000) return Label((ushort)(c & 0xFF), mac) + "\n" + ShortMods(c >> 8 & 0x1F, mac);
        if (c >= 0x4000 && c < 0x5000) return Label((ushort)(c & 0xFF), mac) + "\nLayer " + (c >> 8 & 0xF);
        return Label(c).Replace(' ', '\n');
    }

    // 中文说明
    public static string Describe(ushort c, bool mac = false)
    {
        KeyDef k;
        if (IsMacShot(c, mac)) return (c == 0x0A20 ? "Mac 全屏截图（" : c == 0x0A21 ? "Mac 区域截图（" : "Mac 截图工具（") + Label(c, mac) + "）";
        if (map.TryGetValue(c, out k)) return Name(c, k.Tip, mac);
        return c >= 0x7E00 && c < 0x7E40 ? "厂商自定义功能，含义未公开（0x" + c.ToString("X4") + "）" : Label(c, mac);
    }

    static string[] ModNames(bool mac) { return new[] { "Ctrl", "Shift", mac ? "Option" : "Alt", mac ? "Cmd" : "Win" }; }
    static string Mods(int m, bool mac)
    {
        string r = (m & 0x10) != 0 ? "R " : "";
        return string.Concat(ModNames(mac).Where((s, i) => (m >> i & 1) != 0).Select(s => r + s + "+"));
    }
    // 一个修饰键写全名, 多个只写首字母, 保证键帽放得下; Cmd 始终写全, 免得与 Ctrl 混淆
    static string ShortMods(int m, bool mac)
    {
        var l = ModNames(mac).Where((s, i) => (m >> i & 1) != 0).ToList();
        return l.Count == 1 ? l[0] : string.Join("+", l.Select(s => s == "Cmd" ? s : s.Substring(0, 1)));
    }

    public static bool IsBasic(ushort c) { return c >= 4 && c <= 0xE7; }

    // 物理按键 -> HID 键码, 用于录制; 两个系统相同, 与输入法和键盘语言无关
    static readonly Dictionary<PhysicalKey, byte> physical = BuildPhysical();
    static Dictionary<PhysicalKey, byte> BuildPhysical()
    {
        var d = new Dictionary<PhysicalKey, byte>();
        Action<int, string> run = (code, names) => { foreach (var n in names.Split(' ')) d[Enum.Parse<PhysicalKey>(n)] = (byte)code++; };
        run(0x04, "A B C D E F G H I J K L M N O P Q R S T U V W X Y Z Digit1 Digit2 Digit3 Digit4 Digit5 Digit6 Digit7 Digit8 Digit9 Digit0");
        run(0x28, "Enter Escape Backspace Tab Space Minus Equal BracketLeft BracketRight Backslash");
        run(0x33, "Semicolon Quote Backquote Comma Period Slash CapsLock F1 F2 F3 F4 F5 F6 F7 F8 F9 F10 F11 F12 PrintScreen ScrollLock Pause Insert Home PageUp Delete End PageDown ArrowRight ArrowLeft ArrowDown ArrowUp");
        run(0x53, "NumLock NumPadDivide NumPadMultiply NumPadSubtract NumPadAdd NumPadEnter NumPad1 NumPad2 NumPad3 NumPad4 NumPad5 NumPad6 NumPad7 NumPad8 NumPad9 NumPad0 NumPadDecimal IntlBackslash ContextMenu");
        run(0x68, "F13 F14 F15 F16 F17 F18 F19 F20 F21 F22 F23 F24");
        run(0xE0, "ControlLeft ShiftLeft AltLeft MetaLeft ControlRight ShiftRight AltRight MetaRight");
        return d;
    }
    public static byte FromKey(PhysicalKey k) { byte b; return physical.TryGetValue(k, out b) ? b : (byte)0; }
}

class KeyPos
{
    public int Row, Col; public float X, Y, W;
    public int Index { get { return Row * Keyboard.Cols + Col; } }
}

static class KeyMap
{
    public const float Width = 18.25f, Height = 6.25f;
    public static readonly List<KeyPos> Keys = Build();

    static List<KeyPos> Build()
    {
        var l = new List<KeyPos>();
        // 行,起始列,数量,x,y,宽
        string[] runs = {
            "0,0,1,0,0,1", "0,1,4,1.25,0,1", "0,5,4,5.5,0,1", "0,9,4,9.75,0,1", "4,12,1,14,0,1", "0,13,3,15.25,0,1",
            "1,0,13,0,1.25,1", "1,13,1,13,1.25,2", "1,14,2,15.25,1.25,1", "3,14,1,17.25,1.25,1",
            "2,0,1,0,2.25,1.5", "2,1,12,1.5,2.25,1", "2,13,1,13.5,2.25,1.5", "2,14,2,15.25,2.25,1", "3,15,1,17.25,2.25,1",
            "3,0,1,0,3.25,1.75", "3,1,11,1.75,3.25,1", "3,13,1,12.75,3.25,2.25",
            "4,0,1,0,4.25,2.25", "4,2,10,2.25,4.25,1", "4,13,1,12.25,4.25,2.75", "4,14,1,16.25,4.25,1",
            "5,0,3,0,5.25,1.25", "5,5,1,3.75,5.25,6.25", "5,9,4,10,5.25,1.25", "5,13,3,15.25,5.25,1" };
        foreach (var r in runs)
        {
            var p = r.Split(',').Select(s => float.Parse(s, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
            for (int i = 0; i < (int)p[2]; i++)
                l.Add(new KeyPos { Row = (int)p[0], Col = (int)p[1] + i, X = p[3] + i * p[5], Y = p[4], W = p[5] });
        }
        return l;
    }

    // CapsLock 在矩阵里有两个位置 (普通/阶梯键帽), 一起写入, 两种板都生效
    public static IEnumerable<int[]> Targets(KeyPos k)
    {
        yield return new[] { k.Row, k.Col };
        if (k.Row == 3 && k.Col == 0) yield return new[] { 5, 4 };
    }
}

enum StepKind { Text, Tap, Down, Up, Delay }

class Step
{
    public StepKind Kind; public byte Key; public int Ms; public string Text;
    public override string ToString()
    {
        switch (Kind)
        {
            case StepKind.Text: return "输入文字\t" + Text.Replace("\n", "⏎").Replace("\t", "⇥");
            case StepKind.Delay: return "等待\t" + Ms + " 毫秒";
            default: return (Kind == StepKind.Tap ? "按一下\t" : Kind == StepKind.Down ? "按住 ↓\t" : "松开 ↑\t") + Codes.Label(Key, OperatingSystem.IsMacOS());
        }
    }
}

// 固件格式: 每个宏以 0 结尾; 普通字符直接存; 1,1/2/3,键码 = 点按/按下/松开; 1,4,"毫秒"| = 延时
static class Macro
{
    public static bool IsTypeable(char c) { return c >= 32 && c < 127 || c == '\n' || c == '\t'; }

    public static byte[] Encode(List<Step> steps)
    {
        var b = new List<byte>();
        foreach (var s in steps)
            switch (s.Kind)
            {
                case StepKind.Text:
                    foreach (char c in s.Text)
                    {
                        if (!IsTypeable(c)) throw new FormatException("键盘宏只能输入英文、数字和符号, 不支持 \"" + c + "\"");
                        b.Add((byte)c);
                    }
                    break;
                case StepKind.Delay:
                    b.Add(1); b.Add(4); b.AddRange(Encoding.ASCII.GetBytes(s.Ms.ToString())); b.Add((byte)'|');
                    break;
                default:
                    if (s.Key == 0) throw new FormatException("宏里有无效按键");
                    b.Add(1); b.Add((byte)(s.Kind == StepKind.Tap ? 1 : s.Kind == StepKind.Down ? 2 : 3)); b.Add(s.Key);
                    break;
            }
        return b.ToArray();
    }

    public static List<Step> Decode(byte[] d)
    {
        var l = new List<Step>();
        var text = new StringBuilder();
        for (int i = 0; i < d.Length; i++)
        {
            if (d[i] != 1) { text.Append((char)d[i]); continue; }
            if (text.Length > 0) { l.Add(new Step { Kind = StepKind.Text, Text = text.ToString() }); text.Clear(); }
            if (i + 2 >= d.Length) break;
            byte op = d[++i];
            if (op == 4)
            {
                int ms = 0;
                while (++i < d.Length && d[i] >= '0' && d[i] <= '9') ms = ms * 10 + d[i] - '0';
                l.Add(new Step { Kind = StepKind.Delay, Ms = ms });
            }
            else if (op >= 1 && op <= 3) l.Add(new Step { Kind = op == 1 ? StepKind.Tap : op == 2 ? StepKind.Down : StepKind.Up, Key = d[++i] });
        }
        if (text.Length > 0) l.Add(new Step { Kind = StepKind.Text, Text = text.ToString() });
        return l;
    }

    public static List<byte[]> Split(byte[] buf, int count)
    {
        var l = new List<byte[]>();
        int start = 0;
        for (int i = 0; i < buf.Length && l.Count < count; i++)
            if (buf[i] == 0) { l.Add(buf.Skip(start).Take(i - start).ToArray()); start = i + 1; }
        while (l.Count < count) l.Add(new byte[0]);
        return l;
    }

    public static int Used(List<byte[]> macros) { return macros.Sum(m => m.Length + 1); }

    public static byte[] Join(List<byte[]> macros, int size)
    {
        if (Used(macros) > size) throw new FormatException("宏太长: 需要 " + Used(macros) + " 字节, 键盘只有 " + size + " 字节");
        var b = new byte[size];
        int o = 0;
        foreach (var m in macros) { m.CopyTo(b, o); o += m.Length + 1; }
        return b;
    }
}

static class Backup
{
    // Mac 的程序包内不能写文件, 放到 ~/Library/Application Support
    public static readonly string Dir = OperatingSystem.IsMacOS()
        ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "EVO80 Studio", "backups")
        : Path.Combine(AppContext.BaseDirectory, "backups");

    public static void Save(string path, Snapshot s)
    {
        var d = new Dictionary<string, object> {
            { "keyboard", "EVO80" }, { "layers", s.Layers }, { "keys", s.Keys.Select(k => (int)k).ToArray() },
            { "macros", Convert.ToBase64String(s.Macros) }, { "logo", s.Logo.Select(b => (int)b).ToArray() }, { "matrix", s.Matrix.Select(b => (int)b).ToArray() } };
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
        File.WriteAllText(path, JsonSerializer.Serialize(d));
    }

    static int[] Ints(JsonElement o) { return o.EnumerateArray().Select(x => x.GetInt32()).ToArray(); }

    public static Snapshot Load(string path)
    {
        try
        {
            var d = JsonDocument.Parse(File.ReadAllText(path)).RootElement;
            if (d.GetProperty("keyboard").GetString() != "EVO80") throw new FormatException();
            var s = new Snapshot
            {
                Layers = d.GetProperty("layers").GetInt32(),
                Keys = Ints(d.GetProperty("keys")).Select(i => checked((ushort)i)).ToArray(),
                Macros = Convert.FromBase64String(d.GetProperty("macros").GetString()),
                Logo = Ints(d.GetProperty("logo")).Select(i => checked((byte)i)).ToArray(),
                Matrix = Ints(d.GetProperty("matrix")).Select(i => checked((byte)i)).ToArray()
            };
            if (s.Keys.Length != s.Layers * Keyboard.PerLayer || s.Logo.Length != 5 || s.Matrix.Length != 5
                || s.Macros.Length == 0 || s.Macros[s.Macros.Length - 1] != 0) throw new FormatException();
            return s;
        }
        catch (IOException) { throw; }
        catch (Exception) { throw new FormatException("这不是有效的 EVO80 备份文件"); }
    }
}
