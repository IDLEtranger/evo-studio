// 主窗口: 改键, 宏, 灯光, 睡眠与连接
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Microsoft.Win32;

class MainWindow : Window
{
    readonly bool demo;
    Keyboard kb; Snapshot snap;
    bool busy, backedUp, closing;
    readonly Stack<(int layer, KeyPos key, ushort code)> undo = new Stack<(int, KeyPos, ushort)>();
    readonly Control[] pages = new Control[4];
    readonly Field field = new Field();
    readonly TextBlock status = new TextBlock { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(20, 0), TextTrimming = TextTrimming.CharacterEllipsis };
    readonly DispatcherTimer plugTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(800) }, lightTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(80) },
        watch = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
    ToggleButton[] nav, layers;

    // 改键
    readonly KeyCanvas canvas = new KeyCanvas();
    readonly WrapPanel palette = new WrapPanel();
    readonly ToggleButton[] mods = new[] { "Ctrl", "Shift", "Alt", "Win" }.Select(s => new ToggleButton { Content = s }).ToArray();
    readonly TextBlock picked = Skin.Label("先点下面的一个键，再点最下方的功能", true);
    List<KeyDef> shown;

    // 宏
    readonly ListBox macroList = Columns(70), stepList = Columns(110);
    readonly TextBlock macroInfo = Skin.Label("", true), emptyHint = Skin.Label("这个宏还是空的。点“开始录制”后直接敲键盘，或用上面的按钮添加步骤。", true);
    readonly ToggleButton recordDelay = new ToggleButton { Content = "录制间隔时间" };
    Button recordButton;
    List<byte[]> macros; List<Step> steps = new List<Step>();
    int macroIndex; bool macroDirty, switching, recording;
    readonly Stopwatch recordClock = new Stopwatch();
    readonly HashSet<byte> held = new HashSet<byte>();

    // 灯光
    readonly LightPanel logo = new LightPanel("Logo 灯", 105, 4, new[] { "关闭", "波浪", "波浪 1", "波浪 2", "固定波浪", "彩色波浪", "光谱循环", "呼吸", "彩色呼吸", "常亮" });
    readonly LightPanel matrix = new LightPanel("按键灯", 180, 255, new[] { "关闭", "单色常亮", "字母与功能键分色", "上下渐变", "左右渐变", "呼吸", "饱和度光带", "亮度光带", "风车光带（饱和度）", "风车光带（亮度）",
        "螺旋光带（饱和度）", "螺旋光带（亮度）", "全键循环", "左右循环", "上下循环", "由外向内循环", "双中心循环", "彩虹箭头", "风车循环", "螺旋循环", "双信标", "彩虹信标", "彩虹风车", "花朵绽放",
        "雨滴", "彩豆雨滴", "色相呼吸", "色相摆动", "色相波浪", "像素流动", "数字雨", "按键响应", "按键响应（宽）", "按键响应（多键宽）", "按键十字", "按键十字（多键）", "按键光线", "按键光线（多键）",
        "彩色涟漪", "彩色涟漪（多键）", "单色涟漪", "单色涟漪（多键）", "星光", "星光双色相", "星光双饱和", "河流" });
    bool logoDirty, matrixDirty, savePending;
    byte[] logoSent, matrixSent; // 键盘当前的灯光值
    readonly LightPreview preview = new LightPreview();

    readonly Grid health = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,Auto") };

    public MainWindow(bool demo)
    {
        this.demo = demo;
        Title = "EVO80 Studio" + (demo ? "（演示）" : "");
        FontFamily = Skin.Face;
        Width = 1180; Height = 900; MinWidth = 1060; MinHeight = 740;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Icon = new WindowIcon(AppIcon.Draw(64));

        var bar = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), Margin = new Thickness(17, 10, 17, 6) };
        bar.Children.Add(field.Quiet(new TextBlock { Text = "EVO80", FontSize = 23, Foreground = Skin.Solid(Skin.Text), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(3, 0, 20, 0) }));
        var menu = Row(); nav = Skin.Choice(menu, new[] { "改键", "宏", "灯光", "睡眠与连接" }, ShowPage);
        var right = Row(Skin.Button("重新连接", Connect), Skin.Button("导出备份", Export), Skin.Button("还原备份", Import));
        Grid.SetColumn(menu, 1); Grid.SetColumn(right, 2); bar.Children.Add(menu); bar.Children.Add(right);

        pages[0] = KeysPage(); pages[1] = MacroPage(); pages[2] = LightPage(); pages[3] = HealthPage();
        var stack = new Panel(); foreach (var p in pages) { p.IsVisible = p == pages[0]; stack.Children.Add(p); }
        var foot = new Border { Height = 32, Background = Skin.Solid(Skin.Card), Child = status };
        var dock = new DockPanel(); DockPanel.SetDock(bar, Dock.Top); DockPanel.SetDock(foot, Dock.Bottom);
        dock.Children.Add(bar); dock.Children.Add(foot); dock.Children.Add(stack);
        var root = new Panel(); root.Children.Add(field); root.Children.Add(dock);
        Content = root;

        // 插拔, 睡眠唤醒都会触发设备变化; 稍等设备稳定再检查
        HidSharp.DeviceList.Local.Changed += delegate { Dispatcher.UIThread.Post(() => { if (demo) return; plugTimer.Stop(); plugTimer.Start(); }); };
        plugTimer.Tick += async delegate
        {
            plugTimer.Stop();
            if (busy) { plugTimer.Start(); return; }
            var k = kb;
            if (k != null && k.Alive && await Task.Run(() => Hid.Find().Any(d => Hid.IsReceiver(d) == (k.Name == "2.4G")))) return;
            if (kb != null) Lost("键盘已断开");
            Connect();
        };
        // 兜底: 系统漏报设备变化时, 也能发现读取线程已经断开
        watch.Tick += delegate { if (kb != null && !kb.Alive && !plugTimer.IsEnabled) plugTimer.Start(); };
        lightTimer.Tick += delegate { if (savePending) SaveLight(); else PushLight(); };
        AddHandler(KeyDownEvent, (s, e) => Record(e, true), RoutingStrategies.Tunnel);
        AddHandler(KeyUpEvent, (s, e) => Record(e, false), RoutingStrategies.Tunnel);
        Deactivated += delegate { if (recording) ToggleRecord(); };
        Closing += async (s, e) =>
        {
            if (!macroDirty || closing) return;
            e.Cancel = true;
            if (await Confirm("宏还没有保存，确定退出吗？")) { closing = true; Close(); }
        };
        Closed += delegate { if (kb != null) kb.Dispose(); };
        SetEnabled(false);
        Opened += delegate { watch.Start(); Connect(); };
        canvas.SizeChanged += delegate { Point(false); };
    }

    static StackPanel Row(params Control[] items) { var r = new StackPanel { Orientation = Orientation.Horizontal }; r.Children.AddRange(items); return r; }

    // 两栏列表, 每项用 \t 分隔
    static ListBox Columns(double first)
    {
        return new ListBox
        {
            ItemTemplate = new FuncDataTemplate<string>((s, _) =>
            {
                var g = new Grid { ColumnDefinitions = new ColumnDefinitions(first + ",*"), VerticalAlignment = VerticalAlignment.Center };
                var p = (s ?? "").Split('\t', 2);
                var a = new TextBlock { Text = p[0] }; a.Classes.Add("dim"); g.Children.Add(a);
                if (p.Length > 1) { var b = new TextBlock { Text = p[1], TextTrimming = TextTrimming.CharacterEllipsis }; Grid.SetColumn(b, 1); g.Children.Add(b); }
                return g;
            })
        };
    }

    void ShowPage(int n)
    {
        if (recording) ToggleRecord();
        for (int i = 0; i < pages.Length; i++) pages[i].IsVisible = i == n;
        Point(false);
        if (n == 2) preview.Loop();
        if (n == 3) ShowHealth();
    }

    // 让线场指向选中的键
    void Point(bool animate)
    {
        if (!pages[0].IsVisible || canvas.Selected == null) { field.Focus(null, 0, false); return; }
        field.Focus(canvas.TranslatePoint(canvas.Center(canvas.Selected), field), canvas.Unit * 6.2, animate);
    }

    // ---------- 连接 ----------

    void SetEnabled(bool on) { for (int i = 0; i < 3; i++) pages[i].IsEnabled = on; }
    void Say(string s, Color c) { status.Text = s; status.Foreground = Skin.Solid(c); }
    void Ok(string s) { Say("●  " + s, Skin.Good); }

    void Lost(string why)
    {
        lightTimer.Stop(); savePending = false;
        if (kb != null) { kb.Dispose(); kb = null; }
        SetEnabled(false);
        Say("●  未连接：" + why, Skin.Bad);
    }

    async void Connect()
    {
        if (busy) return;
        if (macroDirty && kb != null) { if (!await Confirm("重新连接会丢失未保存的宏，继续吗？")) return; macroDirty = false; }
        if (busy) return;
        busy = true;
        Say("正在连接…", Skin.Dim);
        string error = null; bool saved = false;
        try
        {
            if (kb != null) { kb.Dispose(); kb = null; }
            bool needBackup = !demo && !backedUp;
            kb = await Task.Run(() =>
            {
                var k = demo ? new Keyboard(new FakeLink()) : Keyboard.Connect(out error);
                if (k == null) return null;
                try
                {
                    snap = k.Read();
                    if (needBackup) { Backup.Save(Path.Combine(Backup.Dir, "auto-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".json"), snap); saved = true; }
                    return k;
                }
                catch { k.Dispose(); throw; }
            });
        }
        catch (Exception e) { error = e.Message; }
        busy = false;
        if (kb == null) { Lost(error); return; }
        backedUp |= saved;
        undo.Clear();
        LoadAll();
        SetEnabled(true);
        Ok("已连接（" + kb.Name + "）" + (saved ? "，原设置已自动备份" : ""));
    }

    void LoadAll()
    {
        canvas.Keys = snap.Keys; logoSent = snap.Logo; matrixSent = snap.Matrix;
        logo.Value = snap.Logo; matrix.Value = snap.Matrix; ShowLogoColor(); preview.ShowKeys(snap.Keys); logoDirty = matrixDirty = false;
        if (!macroDirty) macros = Macro.Split(snap.Macros, kb.MacroCount); // 意外断线重连时保留未保存的宏
        ShowMacros(); ShowSteps(); ShowPicked();
    }

    void ShowLogoColor()
    {
        var c = logo.On ? logo.Color : Color.FromRgb(70, 68, 78);
        if (c != canvas.LogoColor) canvas.LogoColor = c;
        canvas.Redraw(); preview.Set(matrix.Value, logo.Value);
    }

    // 在后台执行键盘操作; 返回是否成功
    async Task<bool> Do(Action<Keyboard> work)
    {
        if (busy || kb == null) return false;
        busy = true;
        var k = kb; string error = null;
        try { await Task.Run(() => work(k)); return true; }
        catch (DeviceException e) { Lost(e.Message); plugTimer.Start(); return false; } // 自动重试一次连接
        catch (Exception e) { error = e.Message; }
        finally { busy = false; }
        await Tell(error);
        return false;
    }

    // ---------- 对话框 ----------

    async Task<bool> Dialog(string text, Control body, bool cancel)
    {
        var d = new Window { Title = Title, SizeToContent = SizeToContent.WidthAndHeight, CanResize = false, ShowInTaskbar = false, WindowStartupLocation = WindowStartupLocation.CenterOwner, FontFamily = Skin.Face, Icon = Icon };
        var ok = Skin.Button("确定", () => d.Close(true), "primary"); ok.IsDefault = !(body is TextBox);
        var row = Row(ok); row.HorizontalAlignment = HorizontalAlignment.Right;
        if (cancel) { var no = Skin.Button("取消", () => d.Close(false)); no.IsCancel = true; row.Children.Insert(0, no); }
        var panel = new StackPanel { Margin = new Thickness(22, 20, 19, 15), Spacing = 14, MinWidth = 280 };
        panel.Children.Add(new TextBlock { Text = text, MaxWidth = 460, TextWrapping = TextWrapping.Wrap, LineHeight = 20 });
        if (body != null) { panel.Children.Add(body); d.Opened += delegate { body.Focus(); }; }
        panel.Children.Add(row); d.Content = panel;
        return await d.ShowDialog<bool>(this);
    }
    Task<bool> Confirm(string s) { return Dialog(s, null, true); }
    Task Tell(string s) { return Dialog(s, null, false); }

    static readonly FilePickerFileType[] json = { new FilePickerFileType("EVO80 备份") { Patterns = new[] { "*.json" }, AppleUniformTypeIdentifiers = new[] { "public.json" }, MimeTypes = new[] { "application/json" } } };

    async void Export()
    {
        if (kb == null) return;
        var f = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions { Title = "导出备份", SuggestedFileName = "EVO80-" + DateTime.Now.ToString("yyyyMMdd"), DefaultExtension = "json", FileTypeChoices = json });
        string path = f == null ? null : f.TryGetLocalPath();
        if (path != null && await Do(k => Backup.Save(path, k.Read()))) Ok("已导出备份");
    }

    async void Import()
    {
        if (kb == null) return;
        var start = Directory.Exists(Backup.Dir) ? await StorageProvider.TryGetFolderFromPathAsync(Backup.Dir) : null;
        var f = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions { Title = "还原备份", FileTypeFilter = json, SuggestedStartLocation = start });
        string path = f.Count == 0 ? null : f[0].TryGetLocalPath();
        if (path == null || !await Confirm("将用备份覆盖键盘当前的键位、宏和灯光，继续吗？")) return;
        if (await Do(k => { k.Write(Backup.Load(path)); snap = k.Read(); })) { undo.Clear(); macroDirty = false; LoadAll(); Ok("已还原备份"); }
    }

    // ---------- 改键 ----------

    Control KeysPage()
    {
        var grid = new Grid { RowDefinitions = new RowDefinitions("Auto,66*,Auto,Auto,34*"), Margin = new Thickness(17, 2, 17, 6) };
        var top = Row(); layers = Skin.Choice(top, new[] { "Windows", "Mac", "Windows Fn", "Mac Fn" }, ShowLayer);
        top.Children.Add(Skin.Button("撤销", Undo)); top.Children.Add(field.Quiet(picked));

        // 分类用一排按钮代替下拉框, 少点一次
        var groups = Row(); Skin.Choice(groups, Codes.Groups.Select(g => g.Key).ToArray(), i => FillPalette(Codes.Groups[i].Value));
        var tools = Row(field.Quiet(Skin.Label("组合键")));
        tools.Children.AddRange(mods);
        tools.Children.Add(field.Quiet(Skin.Label("先选中修饰键，再点下面的按键，例如 Ctrl + C", true)));

        canvas.KeyPicked += delegate { ShowPicked(); Point(true); };
        Control[] rows = { top, canvas, groups, tools, new ScrollViewer { Content = palette } };
        for (int i = 0; i < rows.Length; i++) { Grid.SetRow(rows[i], i); grid.Children.Add(rows[i]); }
        FillPalette(Codes.Groups[0].Value);
        return grid;
    }

    void ShowLayer(int n)
    {
        bool mac = Codes.IsMac(n), changed = mac != Codes.IsMac(canvas.Layer);
        canvas.Layer = n; canvas.Redraw(); ShowPicked();
        if (!changed) return;
        mods[2].Content = mac ? "Option" : "Alt"; mods[3].Content = mac ? "Cmd" : "Win";
        FillPalette(shown);
    }

    void FillPalette(List<KeyDef> keys)
    {
        shown = keys; bool mac = Codes.IsMac(canvas.Layer);
        palette.Children.Clear();
        foreach (var k in keys)
        {
            ushort code = k.Code;
            var b = Skin.Button(Codes.Label(code, mac), () => Assign(code));
            b.MinWidth = 50; b.Height = 34; b.Focusable = false;
            ToolTip.SetTip(b, Codes.Describe(code, mac));
            palette.Children.Add(b);
        }
    }

    void ShowPicked()
    {
        if (canvas.Selected == null || snap == null) return;
        picked.Text = "当前功能：" + Codes.Describe(snap.Keys[canvas.Layer * Keyboard.PerLayer + canvas.Selected.Index], Codes.IsMac(canvas.Layer));
    }

    async void Assign(ushort code)
    {
        if (canvas.Selected == null) { Ok("请先在键盘图上点一个键"); return; }
        int m = Enumerable.Range(0, 4).Sum(i => mods[i].IsChecked == true ? 1 << i : 0);
        if (m != 0)
        {
            if (!Codes.IsBasic(code)) { Ok("组合键只能搭配普通按键"); return; }
            code = (ushort)(m << 8 | code);
        }
        int layer = canvas.Layer; var key = canvas.Selected;
        ushort old = snap.Keys[layer * Keyboard.PerLayer + key.Index];
        if (old == code) return;
        if (await SetKey(layer, key, code)) { undo.Push((layer, key, old)); foreach (var c in mods) c.IsChecked = false; }
    }

    async Task<bool> SetKey(int layer, KeyPos key, ushort code)
    {
        if (!await Do(k => { foreach (var t in KeyMap.Targets(key)) k.SetKey(layer, t[0], t[1], code); })) return false;
        foreach (var t in KeyMap.Targets(key)) snap.Keys[layer * Keyboard.PerLayer + t[0] * Keyboard.Cols + t[1]] = code;
        canvas.Redraw(); preview.ShowKeys(snap.Keys); ShowPicked(); Ok("已写入键盘并校验");
        return true;
    }

    async void Undo()
    {
        if (undo.Count == 0) return;
        var u = undo.Peek();
        if (await SetKey(u.layer, u.key, u.code)) undo.Pop();
    }

    // ---------- 宏 ----------

    Control MacroPage()
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("222,*"), RowDefinitions = new RowDefinitions("Auto,*,Auto"), Margin = new Thickness(17, 2, 17, 6) };
        recordButton = Skin.Button("● 开始录制", ToggleRecord);
        recordButton.Focusable = false; // 录制时空格和回车不能触发它
        var add = Row(recordButton, recordDelay, Skin.Button("加文字", AddText), Skin.Button("加按键", AddKey), Skin.Button("加延时", AddDelay), Skin.Button("上移", () => MoveStep(-1)), Skin.Button("下移", () => MoveStep(1)),
            Skin.Button("删除", () => { int i = stepList.SelectedIndex; if (i >= 0) { steps.RemoveAt(i); StepsChanged(i); } }), Skin.Button("清空", () => { steps.Clear(); StepsChanged(-1); }));
        var bottom = Row(Skin.Button("保存所有宏到键盘", SaveMacros, "primary"), field.Quiet(macroInfo));
        macroList.Margin = new Thickness(3, 6, 8, 6); stepList.Margin = new Thickness(3, 6);
        macroList.SelectionChanged += delegate
        {
            if (switching || macroList.SelectedIndex < 0) return;
            if (recording) ToggleRecord();
            macroIndex = macroList.SelectedIndex; ShowSteps();
        };
        emptyHint.HorizontalAlignment = HorizontalAlignment.Center; emptyHint.IsHitTestVisible = false;
        Action<Control, int, int> put = (c, x, y) => { Grid.SetColumn(c, x); Grid.SetRow(c, y); grid.Children.Add(c); };
        put(field.Quiet(Skin.Label("选择一个宏")), 0, 0); put(add, 1, 0);
        put(macroList, 0, 1); put(stepList, 1, 1); put(emptyHint, 1, 1);
        put(field.Quiet(Skin.Label("在“改键”页的“宏”分类里分配", true)), 0, 2); put(bottom, 1, 2);
        return grid;
    }

    void ShowMacros()
    {
        switching = true;
        macroList.ItemsSource = macros.Select((m, i) => "宏 " + i + "\t" + (m.Length == 0 ? "空" : Macro.Decode(m).Count + " 步")).ToList();
        macroList.SelectedIndex = Math.Min(macroIndex, macros.Count - 1);
        switching = false;
        bool over = Macro.Used(macros) > kb.MacroSize;
        macroInfo.Text = "已用 " + Macro.Used(macros) + " / " + kb.MacroSize + " 字节" + (macroDirty ? "，有未保存的修改" : "");
        macroInfo.Foreground = Skin.Solid(over ? Skin.Bad : Skin.Dim);
    }

    void ShowSteps(int select = -1) { steps = Macro.Decode(macros[macroIndex]); RefreshSteps(select); }

    void RefreshSteps(int select)
    {
        stepList.ItemsSource = steps.Select(s => s.ToString()).ToList();
        stepList.SelectedIndex = steps.Count == 0 ? -1 : Math.Min(select, steps.Count - 1);
        if (stepList.SelectedIndex >= 0) stepList.ScrollIntoView(stepList.SelectedIndex);
        emptyHint.IsVisible = steps.Count == 0;
    }

    async void StepsChanged(int select)
    {
        string error = null;
        try { macros[macroIndex] = Macro.Encode(steps); }
        catch (FormatException e) { error = e.Message; }
        if (error != null) { ShowSteps(); await Tell(error); return; }
        macroDirty = true; RefreshSteps(select); if (kb != null) ShowMacros();
    }

    void Insert(Step s)
    {
        int at = stepList.SelectedIndex < 0 ? steps.Count : stepList.SelectedIndex + 1;
        steps.Insert(at, s); StepsChanged(at);
    }

    void MoveStep(int d)
    {
        int i = stepList.SelectedIndex, j = i + d;
        if (i < 0 || j < 0 || j >= steps.Count) return;
        var t = steps[i]; steps[i] = steps[j]; steps[j] = t; StepsChanged(j);
    }

    async void AddText()
    {
        var box = new TextBox { AcceptsReturn = true, Width = 420, Height = 120 };
        if (await Dialog("要输入的文字（英文、数字、符号，可换行）", box, true) && !string.IsNullOrEmpty(box.Text)) Insert(new Step { Kind = StepKind.Text, Text = box.Text.Replace("\r\n", "\n") });
    }

    async void AddKey()
    {
        var all = Codes.Groups.Take(4).SelectMany(g => g.Value).ToList();
        var key = new ComboBox { ItemsSource = all.Select(k => k.Label).ToList(), SelectedIndex = 0, Width = 160, MaxDropDownHeight = 360 };
        var kind = new ComboBox { ItemsSource = new[] { "按一下", "按住", "松开" }, SelectedIndex = 0, Width = 110, Margin = new Thickness(0, 0, 8, 0) };
        if (await Dialog("添加按键", Row(kind, key), true)) Insert(new Step { Kind = StepKind.Tap + kind.SelectedIndex, Key = (byte)all[key.SelectedIndex].Code });
    }

    async void AddDelay()
    {
        var box = new TextBox { Text = "100", Width = 120, MaxLength = 5, HorizontalAlignment = HorizontalAlignment.Left };
        if (!await Dialog("等待多少毫秒（1–60000）", box, true)) return;
        int ms;
        if (int.TryParse(box.Text, out ms) && ms >= 1 && ms <= 60000) Insert(new Step { Kind = StepKind.Delay, Ms = ms }); else await Tell("请输入 1 到 60000 之间的整数");
    }

    async void SaveMacros()
    {
        if (recording) ToggleRecord();
        byte[] data = null; string error = null;
        try { data = Macro.Join(macros, kb.MacroSize); } catch (FormatException e) { error = e.Message; }
        if (error != null) { await Tell(error); return; }
        if (await Do(k => k.WriteMacros(data))) { snap.Macros = data; macroDirty = false; ShowMacros(); Ok("宏已写入键盘并校验"); }
    }

    void ToggleRecord()
    {
        if (!recording) { held.Clear(); recordClock.Reset(); recording = true; Focusable = true; Focus(); }
        else
        {
            recording = false;
            foreach (var k in held.ToList()) steps.Add(new Step { Kind = StepKind.Up, Key = k }); // 避免宏结束后按键卡住
            held.Clear(); StepsChanged(steps.Count - 1);
        }
        recordButton.Content = recording ? "■ 停止录制" : "● 开始录制";
        recordButton.Classes.Set("danger", recording);
    }

    // 录制时拦下本窗口的按键, 不让它们触发界面操作
    void Record(KeyEventArgs e, bool down)
    {
        if (!recording) return;
        e.Handled = true;
        RecordKey(Codes.FromKey(e.PhysicalKey), down, OperatingSystem.IsMacOS());
    }

    void RecordKey(byte key, bool down, bool mac)
    {
        const byte PrtSc = 0x46, Caps = 0x39, CmdL = 0xE3, CmdR = 0xE7;
        if (key == 0 || down && held.Contains(key) || !down && !held.Contains(key) && key != PrtSc) return;
        if (recordDelay.IsChecked == true && recordClock.IsRunning && recordClock.ElapsedMilliseconds > 5)
            steps.Add(new Step { Kind = StepKind.Delay, Ms = (int)Math.Min(60000, recordClock.ElapsedMilliseconds) });
        recordClock.Restart();
        bool modifier = key >= 0xE0, cmd = held.Contains(CmdL) || held.Contains(CmdR);
        // macOS 按住 Cmd 时不上报其他键的松开, 大写锁定也没有成对消息: 直接记为按一下
        if (mac && down && !modifier && (cmd || key == Caps)) steps.Add(new Step { Kind = StepKind.Tap, Key = key });
        else if (down) { held.Add(key); steps.Add(new Step { Kind = StepKind.Down, Key = key }); }
        else if (!held.Remove(key)) steps.Add(new Step { Kind = StepKind.Tap, Key = key }); // Windows 的 PrtSc 只有抬起消息
        else
        {
            var last = steps[steps.Count - 1];
            if (last.Kind == StepKind.Down && last.Key == key) last.Kind = StepKind.Tap; // 合并, 节省空间
            else steps.Add(new Step { Kind = StepKind.Up, Key = key });
        }
        RefreshSteps(steps.Count - 1);
    }

    // ---------- 灯光 ----------

    Control LightPage()
    {
        logo.Changed += delegate { ShowLogoColor(); logoDirty = true; lightTimer.Start(); };
        matrix.Changed += delegate { preview.Set(matrix.Value, logo.Value); matrixDirty = true; lightTimer.Start(); };
        var panels = Row(matrix, logo); panels.Margin = new Thickness(20, 4, 0, 0);
        var row = Row(Skin.Button("保存灯光到键盘", SaveLight, "primary"), field.Quiet(Skin.Label("调整时键盘立即生效，点保存后断电也会保留。上图为效果示意，点击按键可触发按键类灯效。", true)));
        row.Margin = new Thickness(17, 2, 10, 8);
        var dock = new DockPanel(); DockPanel.SetDock(row, Dock.Bottom); DockPanel.SetDock(panels, Dock.Bottom);
        dock.Children.Add(row); dock.Children.Add(panels); dock.Children.Add(preview);
        return dock;
    }

    // 拖动滑块时合并写入, 每 80 毫秒最多一次
    async void PushLight()
    {
        if (busy) return;
        lightTimer.Stop();
        byte[] l = logoDirty ? logo.Value : null, x = matrixDirty ? matrix.Value : null;
        logoDirty = matrixDirty = false;
        if (await Do(k =>
        {
            if (l != null) k.SetLight(Keyboard.LogoChannel, l, logoSent);
            if (x != null) k.SetLight(Keyboard.MatrixChannel, x, matrixSent);
            if (l != null) k.VerifyLight(Keyboard.LogoChannel, l);
            if (x != null) k.VerifyLight(Keyboard.MatrixChannel, x);
        }))
        {
            logoSent = l ?? logoSent; matrixSent = x ?? matrixSent;
            Ok("灯光参数已回读校验，还没有保存");
        }
        else logoSent = matrixSent = null;
    }

    async void SaveLight()
    {
        if (busy) { savePending = true; lightTimer.Start(); return; }
        savePending = false;
        byte[] l = logo.Value, x = matrix.Value;
        lightTimer.Stop(); logoDirty = matrixDirty = false;
        if (await Do(k => k.SaveLights(l, x, logoSent, matrixSent)))
        {
            logoSent = l; matrixSent = x;
            Ok("灯光参数已校验并保存到键盘");
        }
        else logoSent = matrixSent = null;
    }

    // ---------- 睡眠与连接 ----------

    Control HealthPage()
    {
        var row = Row(Skin.Button("重新检查", ShowHealth)); row.Margin = new Thickness(0, 12, 0, 0);
        if (OperatingSystem.IsWindows()) row.Children.Add(Skin.Button("停用 Interception", FixInterception));
        var card = new Border { Padding = new Thickness(22, 14, 26, 16), HorizontalAlignment = HorizontalAlignment.Left, Child = health }; card.Classes.Add("card");
        var s = new StackPanel { Margin = new Thickness(20, 6) }; s.Children.Add(card); s.Children.Add(row);
        return s;
    }

    static bool FilterOn(string cls, string name)
    {
        using (var k = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\" + cls))
        {
            var f = k == null ? null : k.GetValue("UpperFilters") as string[];
            return f != null && f.Contains(name, StringComparer.OrdinalIgnoreCase);
        }
    }

    public static string HealthText()
    {
        var found = Hid.Find();
        string link = "有线连接：" + (found.Any(d => !Hid.IsReceiver(d)) ? "✓ 已检测到" : "未检测到") + "\n\n2.4G 接收器：" + (found.Any(Hid.IsReceiver) ? "✓ 已检测到" : "未检测到");
        if (!OperatingSystem.IsWindows())
            return link + "\n\n改键、宏和灯光需要插 USB 线并切到有线模式；改完存在键盘里，2.4G 和蓝牙照样生效。\n如果检测到键盘却连不上，请在 系统设置 > 隐私与安全性 > 输入监控 里允许 EVO80 Studio。";

        bool on = FilterOn("{4d36e96b-e325-11ce-bfc1-08002be10318}", "keyboard") || FilterOn("{4d36e96f-e325-11ce-bfc1-08002be10318}", "mouse");
        int max = -1;
        using (var k = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DEVICEMAP\KeyboardClass"))
            if (k != null)
                foreach (var n in k.GetValueNames())
                {
                    int v;
                    if (int.TryParse(new string(n.Reverse().TakeWhile(char.IsDigit).Reverse().ToArray()), out v)) max = Math.Max(max, v);
                }
        return "Interception 驱动：" + (on ? "⚠ 已启用。键盘多次重连后可能失灵，只能重启恢复" : "✓ 已停用")
            + "\n\n当前最大键盘编号：" + max + (on ? "（超过 9 之后，新连接的键盘会失灵）" : "（Interception 停用后，编号再大也没关系）")
            + "\n\n" + link + "\n\n如果改键或宏软件重新安装了 Interception，这里会变成警告，\n点下面的按钮停用，再重启电脑即可。";
    }

    async void ShowHealth()
    {
        string text = await Task.Run(HealthText);
        health.Children.Clear(); health.RowDefinitions.Clear();
        int row = 0;
        foreach (var line in text.Split("\n\n"))
        {
            var p = line.Split('：', 2);
            bool note = line.Contains('\n');
            health.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            var a = new TextBlock { Text = note ? line : p[0], Margin = new Thickness(0, 9, 32, 9), LineHeight = 20 }; a.Classes.Add("dim");
            Grid.SetRow(a, row); if (note) Grid.SetColumnSpan(a, 2); health.Children.Add(a);
            if (!note)
            {
                var b = new TextBlock { Text = p[1], Margin = new Thickness(0, 9), LineHeight = 20, Foreground = Skin.Solid(p[1].StartsWith("✓") ? Skin.Good : p[1].StartsWith("⚠") ? Skin.Bad : Skin.Text) };
                Grid.SetRow(b, row); Grid.SetColumn(b, 1); health.Children.Add(b);
            }
            row++;
        }
    }

    async void FixInterception()
    {
        string script = Path.Combine(AppContext.BaseDirectory, "Fix-Interception.ps1");
        if (!File.Exists(script)) { await Tell("找不到 " + script); return; }
        if (!HealthText().Contains("⚠")) { await Tell("Interception 已经停用，不需要处理。"); return; }
        if (!await Confirm("将停用 Interception（会先备份），重启后生效。\n依赖它的改键或宏软件会失效。继续吗？")) return;
        try { Process.Start(new ProcessStartInfo("powershell.exe", "-NoExit -NoProfile -ExecutionPolicy Bypass -File \"" + script + "\" -Apply") { UseShellExecute = true, Verb = "runas" }); }
        catch (System.ComponentModel.Win32Exception) { } // 用户取消了管理员确认
    }

    // ---------- 自动检查界面 (--shots) ----------

    public async Task Shots(string dir, string backup)
    {
        new Tests.KeyRenderTest().Run();
        Directory.CreateDirectory(dir);
        preview.Frozen = true;
        Action<string> save = name =>
        {
            using (var b = new RenderTargetBitmap(new PixelSize((int)Bounds.Width, (int)Bounds.Height), new Vector(96, 96))) { b.Render((Visual)Content); b.Save(Path.Combine(dir, name + ".png")); }
        };
        Action<int> go = n => { Skin.Pick(nav, n); ShowPage(n); };
        if (backup != null) { snap = Backup.Load(backup); snap.Macros = new byte[kb.MacroSize]; LoadAll(); }
        await Task.Delay(300);
        canvas.Selected = KeyMap.Keys[38]; canvas.Redraw(); ShowPicked(); Point(false); await Task.Delay(300); save("tab0");
        Skin.Pick(layers, 1); ShowLayer(1); await Task.Delay(200); save("mac");
        Skin.Pick(layers, 2); ShowLayer(2); await Task.Delay(200); save("fn");
        go(1);
        // 用录制流程生成宏, 顺带验证 Windows 与 macOS 两种按键消息
        ToggleRecord(); RecordKey(0xE0, true, false); RecordKey(6, true, false); RecordKey(6, false, false); RecordKey(0xE0, false, false); ToggleRecord();
        string win = string.Join("|", steps);
        macroIndex = 1; ShowSteps(); ToggleRecord(); RecordKey(0xE3, true, true); RecordKey(6, true, true); RecordKey(0xE3, false, true); ToggleRecord();
        Console.WriteLine("record win: " + win.Replace('\t', ' ')); Console.WriteLine("record mac: " + string.Join("|", steps).Replace('\t', ' '));
        macroIndex = 0; ShowMacros(); ShowSteps(0); await Task.Delay(300); save("tab1");
        go(2); await Task.Delay(500); save("tab2");
        var cpu = Process.GetCurrentProcess(); TimeSpan c0;
        await Task.Delay(2500); // 等 JIT 优化完成再测
        {
            cpu.Refresh();
            int f0 = preview.Frames; c0 = cpu.TotalProcessorTime; var w0 = Stopwatch.StartNew();
            var t0 = cpu.Threads.Cast<ProcessThread>().ToDictionary(t => t.Id, t => t.TotalProcessorTime.TotalMilliseconds);
            await Task.Delay(4000); cpu.Refresh(); double el = w0.ElapsedMilliseconds;
            var top = cpu.Threads.Cast<ProcessThread>().Select(t => { double o; t0.TryGetValue(t.Id, out o); return t.TotalProcessorTime.TotalMilliseconds - o; }).OrderByDescending(x => x).Take(4).Select(x => Math.Round(x / el * 100) + "%");
            Console.WriteLine("preview " + (int)((preview.Frames - f0) * 1000 / el) + " fps, cpu " + (int)((cpu.TotalProcessorTime - c0).TotalMilliseconds / el * 100) + "%, threads " + string.Join(" ", top) + ", mem " + cpu.WorkingSet64 / 1048576 + " MB");
        }
        matrix.Value = new byte[] { 180, 13, 160, 130, 255 }; preview.Set(matrix.Value, logo.Value); await Task.Delay(400); save("fx");
        go(3); await Task.Delay(600); save("tab3");
        c0 = cpu.TotalProcessorTime; await Task.Delay(3000); cpu.Refresh(); Console.WriteLine("idle cpu " + (cpu.TotalProcessorTime - c0).TotalMilliseconds / 30 + "%");
        Console.WriteLine(canvas.Benchmark());
        macroDirty = false;
    }
}
