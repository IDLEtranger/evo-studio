// 灯光设置面板与灯效预览
using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;

class LightPanel : Border
{
    static readonly uint[] presets = { 0xFF0000, 0xFF8000, 0xFFFF00, 0x00FF00, 0x00FFFF, 0x0080FF, 0x0000FF, 0x9646FF, 0xFF00FF, 0xFF78B4, 0xFFD6AA, 0xFFFFFF };
    readonly LineSlider bright, speed; readonly ComboBox effect; readonly ColorPicker picker = new ColorPicker { Height = 92, Margin = new Thickness(0, 6) };
    readonly TextBox hex = new TextBox { Width = 78, MaxLength = 7, MinHeight = 26, Height = 26, Padding = new Thickness(6, 4), Margin = new Thickness(6, 0, 10, 0) };
    readonly Border swatch = new Border { Width = 44, Height = 26, CornerRadius = new CornerRadius(5) };
    Color shown; byte hue, sat; bool loading;
    public event Action Changed;

    protected override Type StyleKeyOverride { get { return typeof(Border); } }
    public LightPanel(string title, int maxBright, int maxSpeed, string[] effects)
    {
        Classes.Add("card"); Padding = new Thickness(20, 14, 20, 14); Width = 500; Margin = new Thickness(0, 0, 16, 6);
        effect = new ComboBox { ItemsSource = effects, HorizontalAlignment = HorizontalAlignment.Stretch, MaxDropDownHeight = 420 };
        bright = new LineSlider { Maximum = maxBright, Format = v => Math.Round(v * 100.0 / maxBright) + "%" };
        speed = new LineSlider { Maximum = maxSpeed };
        if (maxSpeed < 10) speed.Format = v => (v + 1) + "/" + (maxSpeed + 1) + " 档"; else speed.Format = v => Math.Round(v * 100.0 / maxSpeed) + "%";

        var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        row.Children.Add(swatch); row.Children.Add(hex);
        foreach (var p in presets)
        {
            var c = Color.FromUInt32(0xFF000000 | p);
            var b = new Border { Width = 20, Height = 20, CornerRadius = new CornerRadius(4), Background = Skin.Solid(c), Margin = new Thickness(1.5, 0), Cursor = new Cursor(StandardCursorType.Hand) };
            b.PointerPressed += delegate { SetColor(c); };
            row.Children.Add(b);
        }
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("40,*"), RowDefinitions = new RowDefinitions("Auto,Auto,Auto,Auto,Auto,Auto") };
        var head = new TextBlock { Text = title, FontSize = 16, Margin = new Thickness(0, 0, 0, 8) };
        Grid.SetColumnSpan(head, 2); grid.Children.Add(head);
        Control[] rows = { effect, bright, speed, picker, row }; string[] names = { "效果", "亮度", "速度", "颜色", "" };
        for (int i = 0; i < rows.Length; i++)
        {
            var t = Skin.Label(names[i]); t.Margin = new Thickness(0, i == 3 ? 8 : 0, 0, 0); if (i == 3) t.VerticalAlignment = VerticalAlignment.Top;
            Grid.SetRow(t, i + 1); Grid.SetRow(rows[i], i + 1); Grid.SetColumn(rows[i], 1);
            grid.Children.Add(t); grid.Children.Add(rows[i]);
        }
        Child = grid;
        effect.SelectionChanged += delegate
        {
            // 关闭后按键灯固件忽略亮度、颜色；防止产生无法保存的值。
            bright.IsEnabled = speed.IsEnabled = picker.IsEnabled = row.IsEnabled = effect.SelectedIndex > 0;
            Fire();
        };
        bright.ValueChanged += Fire; speed.ValueChanged += Fire;
        picker.Picked += delegate { Apply(picker.Value); };
        hex.KeyDown += (s, e) => { if (e.Key == Key.Enter) { e.Handled = true; FromHex(); } };
        hex.LostFocus += delegate { FromHex(); };
    }

    void Fire() { if (!loading && Changed != null) Changed(); }
    public Color Color { get { return LedColor.ToScreen(hue, sat); } }
    public bool On { get { return effect.SelectedIndex != 0 && bright.Value > 0; } }

    void Apply(Color c) { var d = LedColor.ToDevice(c); hue = d[0]; sat = d[1]; ShowColor(Color); Fire(); }
    void SetColor(Color c) { picker.Value = c; Apply(picker.Value); }
    void ShowColor(Color c) { shown = c; swatch.Background = Skin.Solid(c); hex.Text = "#" + c.R.ToString("X2") + c.G.ToString("X2") + c.B.ToString("X2"); }
    void FromHex()
    {
        uint v; string s = (hex.Text ?? "").Trim().TrimStart('#');
        if (s.Length == 6 && uint.TryParse(s, System.Globalization.NumberStyles.HexNumber, null, out v) && v != 0)
        {
            var c = Color.FromUInt32(0xFF000000 | v);
            if (c != shown) { SetColor(c); return; }
        }
        ShowColor(shown); // 无效输入: 恢复显示
    }

    public byte[] Value
    {
        get { return new[] { (byte)bright.Value, (byte)Math.Max(0, effect.SelectedIndex), (byte)speed.Value, hue, sat }; }
        set
        {
            loading = true;
            bright.Value = value[0]; speed.Value = value[2];
            effect.SelectedIndex = value[1] < effect.ItemCount ? value[1] : -1;
            hue = value[3]; sat = value[4]; picker.Value = Color; ShowColor(Color);
            loading = false;
        }
    }
}

// 灯效预览: 按 QMK 公开的效果算法近似模拟; Logo 灯的算法未公开, 只是示意
class LightPreview : KeyCanvas
{
    byte[] keys = new byte[5], logo = new byte[5];
    RenderTargetBitmap under, caps;
    readonly LightDiffuser diffuser = new LightDiffuser();
    WriteableBitmap lightMap;
    bool looping;
    readonly System.Diagnostics.Stopwatch run = System.Diagnostics.Stopwatch.StartNew();
    class Hit_ { public double X, Y; public long At; public int Index; }
    readonly List<Hit_> hits = new List<Hit_>();
    readonly Random rnd = new Random(7);
    long nextHit;
    public bool Frozen; // 截图时窗口不在前台也要刷新
    public int Frames;

    public LightPreview()
    {
        AttachedToVisualTree += delegate { if (TopLevel.GetTopLevel(this) is Window w) w.Activated += delegate { Loop(); }; };
    }

    // 跟随屏幕刷新; 页面隐藏或窗口不在前台时停下, 不耗 CPU
    public void Loop()
    {
        if (looping || !Running) return;
        looping = true; Tick(default);
    }
    bool Running { get { return IsEffectivelyVisible && TopLevel.GetTopLevel(this) is Window w && (Frozen || w.IsActive); } }
    void Tick(TimeSpan t)
    {
        if (!Running) { looping = false; return; }
        InvalidateVisual();
        TopLevel.GetTopLevel(this).RequestAnimationFrame(Tick);
    }

    public void ShowKeys(ushort[] k) { Keys = k; Redraw(); }
    public void Set(byte[] k, byte[] l) { keys = k; logo = l; InvalidateVisual(); }
    protected override void ClearCache() { under?.Dispose(); caps?.Dispose(); under = caps = null; lightMap?.Dispose(); lightMap = null; }

    static double Mod(double a) { return (a % 256 + 256) % 256; }
    static double Clamp(double a) { return Math.Max(0, Math.Min(255, a)); }
    static double Sin8(double a) { return 128 + 127 * Math.Sin(a * Math.PI / 128); }
    static double Hash(int a, long b) { double x = Math.Sin(a * 127.1 + b * 311.7) * 43758.5453; return (x - Math.Floor(x)) * 255; }

    // 返回 { h, s, v }; x 0-224, y 0-64, 与 QMK 坐标一致
    double[] Shade(int fx, int index, bool mod, double x, double y, long ms, double h, double s, double v, double speed)
    {
        double t4 = ms * (speed / 4) / 256, t2 = t4 * 2, t8 = t4 / 2;
        double dx = x - 112, dy = y - 32, dist = Math.Sqrt(dx * dx + dy * dy), ang = Math.Atan2(dy, dx) * 128 / Math.PI;
        double cos = Math.Cos(t4 * Math.PI / 128), sin = Math.Sin(t4 * Math.PI / 128);
        switch (fx)
        {
            case 0: return new[] { 0.0, 0, 0 };
            case 2: return new[] { mod ? h + speed : h, s, v };
            case 3: return new[] { h + speed / 4 * y / 16, s, v };
            case 4: return new[] { h + speed / 4 * x / 32, s, v };
            case 5: return new[] { h, s, v * Math.Abs(Sin8(t8) - 128) / 127 };
            case 6: return new[] { h, Clamp(s - Math.Abs(x * 0.89 + 28 - Mod(t4)) * 8), v };
            case 7: return new[] { h, s, Clamp(v - Math.Abs(x * 0.89 + 28 - Mod(t4)) * 8) };
            case 8: return new[] { h, Mod(s - t4 - ang * 3), v };
            case 9: return new[] { h, s, v * Mod(-t4 - ang * 3) / 255 };
            case 10: return new[] { h, Mod(s + dist - t4 - ang), v };
            case 11: return new[] { h, s, v * Mod(dist - t4 - ang) / 255 };
            case 12: return new[] { t4, s, v };
            case 13: return new[] { x - t4, s, v };
            case 14: return new[] { y - t4, s, v };
            case 15: return new[] { 1.5 * dist + t4, s, v };
            case 16: { double ex = 56 - Math.Abs(dx); return new[] { 3 * Math.Sqrt(ex * ex + dy * dy) + t4, s, v }; }
            case 17: return new[] { h + Math.Abs(dy) + x - t4, s, v };
            case 18: return new[] { ang + t4, s, v };
            case 19: return new[] { dist - t4 - ang, s, v };
            case 20: return new[] { h + dy * cos + dx * sin, s, v };
            case 21: return new[] { h + 2 * (dy * cos + dx * sin), s, v };
            case 22: return new[] { h + 3 * (dy * cos + (56 - Math.Abs(dx)) * sin), s, v };
            case 23: return new[] { x > 112 ? x * 3 - y * 3 + t4 : x * 3 + y * 3 - t4, s, v };
            case 24: { double r = Hash(index, (long)(t2 / 90 + Hash(index, 3) / 40)); return new[] { h + (r > 128 ? 128 : 0) * (r / 255), s, v }; }
            case 25: { long n = (long)(t2 / 90 + Hash(index, 3) / 40); return new[] { Hash(index, n), 127 + Hash(index, n + 9) / 2, v }; }
            case 26: return new[] { h + 12 * Math.Abs(Sin8(t8) - 128) / 127, s, v };
            case 27: return new[] { h + 12 * Math.Abs(Sin8(t8 + x) - 128) / 127, s, v };
            case 28: return new[] { h + 24 * Math.Abs(x - Mod(t4)) / 255, s, v };
            case 29: { long n = (long)(t2 / 40); double r = Hash((int)((n + index) % 9973), 5); return new[] { Hash((int)((n + index) % 9973), 1), 255, r > 127 ? v : 0 }; }
            case 30: { double d = Mod(t2 * (0.6 + Hash((int)(x / 12), 2) / 400) + Hash((int)(x / 12), 1) - y * 2.2); return new[] { 85.0, d < 12 ? 60 : 255, v * Clamp(255 - d * 2) / 255 }; }
            case 42: case 43: case 44:
            {
                double p = Math.Abs(Sin8(t2 * (0.5 + Hash(index, 4) / 255) + Hash(index, 6)) - 128) / 127, r = Hash(index, 8) / 255 * 30;
                return new[] { fx == 43 ? h + r : h, fx == 44 ? Clamp(s - r * 3) : s, v * p };
            }
            case 45: return new[] { h, s, v * Math.Abs(Sin8(t8 + x * 1.2) - 128) / 127 };
        }
        if (fx < 31) return new[] { h, s, v };

        // 31-41: 按键触发类
        double glow = 0, hh = h;
        bool multi = fx == 33 || fx == 35 || fx == 37 || fx == 39 || fx == 41;
        foreach (var hit in multi ? hits : hits.Skip(Math.Max(0, hits.Count - 1)))
        {
            double tick = (ms - hit.At) * (speed + 1) / 256 / 2, ex = x - hit.X, ey = y - hit.Y, d = Math.Sqrt(ex * ex + ey * ey), e;
            if (fx == 31) { if (hit.Index == index) hh = h + 64 * Clamp(255 - tick) / 255; glow = 255; continue; }
            if (fx <= 33) e = tick + d * 5;
            else if (fx <= 35) e = tick + d + (Math.Min(Math.Abs(ex), Math.Abs(ey)) > 5 ? 255 : 0);
            else if (fx <= 37) { e = tick - d; if (e < 0 || d > 72 || Math.Min(Math.Abs(ex), Math.Abs(ey)) > 8) e = 255; else hh = h + ey / 4; }
            else { e = tick - d; if (e < 0) e = 255; else if (fx <= 39) hh = h + e; }
            glow = Math.Max(glow, Clamp(255 - e));
        }
        return new[] { hh, s, v * glow / 255 };
    }

    Color LogoAt(double p, long ms)
    {
        double h = logo[3], s = logo[4], v = logo[0] * 255.0 / 105, t = ms * (logo[2] + 1) / 24.0;
        switch (logo[1])
        {
            case 0: v = 0; break;
            case 1: case 2: case 3: v *= Math.Abs(Sin8(p * 110 * logo[1] - t) - 128) / 127; break;
            case 4: v *= 0.35 + 0.65 * Math.Abs(Sin8(p * 110) - 128) / 127; break;
            case 5: h = p * 200 - t; s = 255; break;
            case 6: h = t / 2; s = 255; break;
            case 7: v *= Math.Abs(Sin8(t / 2) - 128) / 127; break;
            case 8: v *= Math.Abs(Sin8(t / 2) - 128) / 127; h = Math.Floor(t / 256) * 43; s = 255; break;
        }
        return LedColor.ToScreen(h, s, v);
    }

    public override void Render(DrawingContext g)
    {
        if (Bounds.Width < 20 || Bounds.Height < 20) return;
        CheckScale();
        Frames++;
        long ms = run.ElapsedMilliseconds;
        if (under == null) { under = Bake(DrawCase); caps = Bake(DrawCaps); }
        if (ms > nextHit) { Press(KeyMap.Keys[rnd.Next(KeyMap.Keys.Count)], ms); nextHit = ms + 700; } // 没人点击时自动模拟敲键
        hits.RemoveAll(q => ms - q.At > 6000);

        g.DrawRectangle(Brushes.Transparent, null, new Rect(Bounds.Size));
        Stamp(g, under);
        double u = Unit, v = keys[0] * 255.0 / 180;
        foreach (var k in KeyMap.Keys)
        {
            var c = Shade(keys[1], k.Index, Tone(k) == 1, (k.X + k.W / 2) * 224 / KeyMap.Width, k.Y * 64 / 5.25, ms, keys[3], keys[4], v, keys[2]);
            diffuser.Colors[k.Index] = LedColor.Linear(c[0], c[1], c[2]);
        }
        lightMap ??= diffuser.CreateBitmap();
        diffuser.Update(lightMap);
        var area = new Rect(Corner, new Size(KeyMap.Width * u, KeyMap.Height * u)).Inflate(LightDiffuser.Border * u);
        foreach (var well in Wells)
            using (g.PushClip(new RoundedRect(WellRect(well), u * 0.1))) g.DrawImage(lightMap, area);
        Stamp(g, caps);
        DrawLamps(g, LogoAt(0.2, ms), LogoAt(1, ms));
    }

    void DrawCaps(DrawingContext g)
    {
        // 键帽与外壳边缘遮光，保留键缝中间的亮部。与键帽一起缓存。
        for (int i = 3; i > 0; i--)
        {
            double inset = Unit * i * 0.009;
            var shade = Skin.Solid(Color.FromArgb(38, 0, 0, 0));
            var rim = new Pen(shade, inset);
            foreach (var w in Wells)
                g.DrawRectangle(null, rim, WellRect(w).Deflate(inset / 2), Unit * 0.09, Unit * 0.09);
            foreach (var k in KeyMap.Keys)
                g.DrawRectangle(shade, null, Box(k).Inflate(inset), Unit * 0.1 + inset, Unit * 0.1 + inset);
        }
        DrawBadge(g);
        DrawKeys(g);
    }

    void Press(KeyPos k, long ms) { hits.Add(new Hit_ { X = (k.X + k.W / 2) * 224 / KeyMap.Width, Y = k.Y * 64 / 5.25, At = ms, Index = k.Index }); }
    protected override void OnPointerMoved(PointerEventArgs e) { }
    protected override void OnPointerExited(PointerEventArgs e) { }
    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        var k = Hit(e);
        if (k != null) { Press(k, run.ElapsedMilliseconds); nextHit = run.ElapsedMilliseconds + 2500; }
    }
}
