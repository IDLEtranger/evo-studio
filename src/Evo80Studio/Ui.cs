// 外观: 配色, 线场背景, 键盘图, 滑块, 取色器. 全部矢量绘制, 由显卡渲染
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Media.Immutable;
using Avalonia.Platform;
using Avalonia.Threading;
using Avalonia.VisualTree;

static class Skin
{
    static Color C(uint rgb) { return Color.FromUInt32(0xFF000000 | rgb); }
    public static Color A(int a, Color c) { return Color.FromArgb((byte)a, c.R, c.G, c.B); }

    public static readonly Color Back = C(0x17161A), BackLow = C(0x0C0B0E), Card = C(0x1E1D22), Line = C(0x3A3841), Text = C(0xEDEBF0), Dim = C(0x8D8998),
        Accent = C(0x745F9B), Bright = C(0xCBBDE8), Good = C(0x9AD9B6), Bad = C(0xF2A08C);

    // 键盘配色, 取自紫色款实物照片
    public static readonly Color CaseHi = C(0xA796C6), CaseTop = C(0x715C93), CaseLow = C(0x4B3D63), Plate = C(0x121015),
        AlphaTop = C(0xDAD9D6), AlphaSide = C(0x99958F), AlphaInk = C(0x3B3258),
        ModTop = C(0x9A97A3), ModSide = C(0x4C4B55), ModInk = C(0x2B2536),
        PopTop = C(0x80598A), PopSide = C(0x482E4E), PopInk = C(0xF3ECF6);

    // 中英文用同一套字形: 优先 MiSans, Mac 上用系统自带的苹方
    public static readonly FontFamily Face = new FontFamily("MiSans, PingFang SC, Microsoft YaHei UI");
    static readonly Typeface type = new Typeface(Face);
    public static FormattedText Write(string s, double size, Color c) { return new FormattedText(s, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, type, size, Solid(c)); }

    public static Color Mix(Color a, Color b, double t) { return Color.FromRgb((byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t)); }
    public static IImmutableBrush Solid(Color c) { return new ImmutableSolidColorBrush(c); }

    // 渐变, 用画布坐标; angle 为方向, 90 = 从上到下
    public static IBrush Grad(Rect r, double angle, params (double at, Color c)[] stops)
    {
        double a = angle * Math.PI / 180, cx = Math.Cos(a), cy = Math.Sin(a), half = (Math.Abs(r.Width * cx) + Math.Abs(r.Height * cy)) / 2;
        return new ImmutableLinearGradientBrush(stops.Select(s => new ImmutableGradientStop(s.at, s.c)).ToList(),
            startPoint: new RelativePoint(r.Center.X - cx * half, r.Center.Y - cy * half, RelativeUnit.Absolute),
            endPoint: new RelativePoint(r.Center.X + cx * half, r.Center.Y + cy * half, RelativeUnit.Absolute));
    }
    public static IBrush Grad(Rect r, double angle, Color a, Color b) { return Grad(r, angle, (0, a), (1, b)); }

    // 细颗粒, 模拟喷砂铝和磨砂塑料
    static IBrush Grain(int strength)
    {
        var rnd = new Random(3); var px = new byte[128 * 128 * 4];
        for (int i = 0; i < px.Length; i += 4) { byte al = (byte)rnd.Next(strength), v = rnd.Next(2) == 0 ? al : (byte)0; px[i] = px[i + 1] = px[i + 2] = v; px[i + 3] = al; }
        var b = new WriteableBitmap(new PixelSize(128, 128), new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Premul);
        using (var f = b.Lock()) for (int y = 0; y < 128; y++) System.Runtime.InteropServices.Marshal.Copy(px, y * 512, f.Address + y * f.RowBytes, 512);
        return new ImageBrush(b) { TileMode = TileMode.Tile, Stretch = Stretch.None, DestinationRect = new RelativeRect(0, 0, 128, 128, RelativeUnit.Absolute) };
    }
    public static readonly Lazy<IBrush> MetalGrain = new Lazy<IBrush>(() => Grain(15)), PlasticGrain = new Lazy<IBrush>(() => Grain(7));

    public static TextBlock Label(string s, bool dim = false)
    {
        var t = new TextBlock { Text = s, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center, Margin = new Thickness(4, 0) };
        if (dim) t.Classes.Add("dim");
        return t;
    }
    public static Button Button(string s, Action click, string cls = null)
    {
        var b = new Button { Content = s };
        if (cls != null) b.Classes.Add(cls);
        b.Click += delegate { click(); };
        return b;
    }
    // 一组互斥按钮
    public static ToggleButton[] Choice(Panel into, string[] names, Action<int> picked)
    {
        var all = names.Select(n => new ToggleButton { Content = n }).ToArray();
        for (int i = 0; i < all.Length; i++)
        {
            int n = i;
            all[i].IsChecked = i == 0;
            all[i].Click += delegate { Pick(all, n); picked(n); };
            into.Children.Add(all[i]);
        }
        return all;
    }
    public static void Pick(ToggleButton[] all, int n) { for (int j = 0; j < all.Length; j++) all[j].IsChecked = j == n; }
}

static class RenderCache
{
    // 保持离屏画布为 96 DPI，避免高 DPI 下恢复裁剪时重复叠加缩放。
    public static RenderTargetBitmap Bake(Size size, double scale, Action<DrawingContext> draw)
    {
        var pixels = new PixelSize((int)Math.Ceiling(size.Width * scale), (int)Math.Ceiling(size.Height * scale));
        var bitmap = new RenderTargetBitmap(pixels, new Vector(96, 96));
        using (var g = bitmap.CreateDrawingContext())
        using (g.PushTransform(Matrix.CreateScale(scale, scale))) draw(g);
        return bitmap;
    }

    public static void Stamp(DrawingContext g, Bitmap bitmap, double scale)
    {
        g.DrawImage(bitmap, new Rect(0, 0, bitmap.Size.Width / scale, bitmap.Size.Height / scale));
    }
}

// 量化线场: 规则网格上的短线, 角度取 22.5 度的整数倍, 长度和亮度各取 4 档. 铺满窗口, 选中键时周围的线转向它
class Field : Control
{
    const int Cell = 20, Levels = 4;
    static readonly IPen[] pens = new uint[] { 0xFF1D1C21, 0xFF24222A, 0xFF302C3A, 0xFF423B52, 0xFF706192, 0xFFB8A8DA }
        .Select((c, i) => (IPen)new ImmutablePen(new ImmutableSolidColorBrush(Color.FromUInt32(c)), i < 4 ? 1 : 1.6, null, PenLineCap.Round)).ToArray();
    readonly List<Control> quiet = new List<Control>(); // 线条避开这些文字
    List<Rect> holes = new List<Rect>();
    Point? focus; Point from; double radius; int step = Steps;
    const int Steps = 8;
    readonly DispatcherTimer anim = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(16) };

    public Field()
    {
        IsHitTestVisible = false;
        anim.Tick += delegate { if (++step >= Steps) anim.Stop(); InvalidateVisual(); };
        LayoutUpdated += delegate
        {
            var now = quiet.Where(q => q.IsEffectivelyVisible).Select(q => q.TranslatePoint(default, this) is Point p ? new Rect(p, q.Bounds.Size).Inflate(6) : default).ToList();
            if (!now.SequenceEqual(holes)) { holes = now; InvalidateVisual(); }
        };
    }
    public T Quiet<T>(T c) where T : Control { quiet.Add(c); return c; }

    public void Focus(Point? p, double r, bool animate)
    {
        if (p == null) { if (focus != null) { focus = null; InvalidateVisual(); } return; }
        from = focus ?? p.Value; focus = p; radius = r;
        if (animate) { step = 0; anim.Start(); } else step = Steps;
        InvalidateVisual();
    }

    // 静止时画成一张图, 否则上方的动画每帧都会连带重画上千条线
    RenderTargetBitmap still; object drawn;
    public override void Render(DrawingContext g)
    {
        if (Bounds.Width < 1 || Bounds.Height < 1) return;
        if (step < Steps) { Draw(g); return; }
        double s = TopLevel.GetTopLevel(this)?.RenderScaling ?? 1;
        object key = (Bounds.Size, s, focus, radius, holes);
        if (!key.Equals(drawn))
        {
            still?.Dispose(); drawn = key;
            still = RenderCache.Bake(Bounds.Size, s, Draw);
        }
        RenderCache.Stamp(g, still, s);
    }
    void Draw(DrawingContext g)
    {
        g.DrawRectangle(Skin.Grad(new Rect(Bounds.Size), 90, Skin.Back, Skin.BackLow), null, new Rect(Bounds.Size));
        double t = (double)step / Steps, fx = 0, fy = 0;
        if (focus is Point f) { fx = from.X + (f.X - from.X) * t; fy = from.Y + (f.Y - from.Y) * t; }
        for (double y = Cell / 2; y < Bounds.Height + Cell; y += Cell)
            for (double x = Cell / 2; x < Bounds.Width + Cell; x += Cell)
            {
                bool skip = false;
                foreach (var h in holes) if (h.Contains(new Point(x, y))) { skip = true; break; }
                if (skip) continue;
                double a = Math.Sin(x * 0.0052 + 0.6) * 1.5 + Math.Cos(y * 0.0085 - x * 0.0021) * 1.3;
                double m = 0.5 + 0.5 * Math.Sin(x * 0.0071 - y * 0.0102 + Math.Cos(y * 0.006) * 1.7);
                int level = Math.Min(Levels - 1, (int)(m * Levels));
                if (focus != null)
                {
                    double dx = fx - x, dy = fy - y, pull = 1 - Math.Sqrt(dx * dx + dy * dy) / radius;
                    if (pull > 0) { a = Math.Atan2(dy, dx); level = Math.Max(level, Math.Min(pens.Length - 1, 2 + (int)(pull * 4.5))); }
                }
                double q = Math.Round(a / (Math.PI / 8)) * (Math.PI / 8), len = 2.5 + Math.Min(level, Levels) * 1.7;
                double cx = Math.Cos(q) * len, cy = Math.Sin(q) * len;
                g.DrawLine(pens[level], new Point(x - cx, y - cy), new Point(x + cx, y + cy));
            }
    }
}

class KeyCanvas : Control
{
    // 参考实物正视图，开孔外侧留约 0.17U，上下留约 0.4U。
    const double Side = 0.22, End = 0.45, Gap = 0.025;
    public const double WordSize = 0.165;
    public ushort[] Keys; public int Layer; public KeyPos Selected;
    public Color LogoColor = Colors.White;
    public event Action<KeyPos> KeyPicked;
    protected KeyPos Hover;
    RenderTargetBitmap board;

    public KeyCanvas() { ClipToBounds = false; }

    public double Unit { get { return Math.Max(4, Math.Min((Bounds.Width - 24) / (KeyMap.Width + 2 * Side), (Bounds.Height - 16) / (KeyMap.Height + 2 * End))); } }
    protected Point Corner { get { return new Point((Bounds.Width - Unit * KeyMap.Width) / 2, (Bounds.Height - Unit * KeyMap.Height) / 2); } }

    protected Rect Box(KeyPos k)
    {
        double u = Unit, g = u * Gap; var o = Corner;
        return new Rect(o.X + k.X * u + g, o.Y + k.Y * u + g, k.W * u - 2 * g, u - 2 * g);
    }
    public Point Center(KeyPos k) { return Box(k).Center; }

    protected virtual void ClearCache() { board?.Dispose(); board = null; }
    public void Redraw() { ClearCache(); InvalidateVisual(); }
    protected override void OnSizeChanged(SizeChangedEventArgs e) { Redraw(); base.OnSizeChanged(e); }

    // 按屏幕实际像素预先画好, 动画时只贴图
    double cacheScale = 1;
    protected void CheckScale()
    {
        double s = TopLevel.GetTopLevel(this)?.RenderScaling ?? 1;
        if (s != cacheScale) { cacheScale = s; ClearCache(); }
    }
    protected RenderTargetBitmap Bake(Action<DrawingContext> draw) => RenderCache.Bake(Bounds.Size, cacheScale, draw);
    protected void Stamp(DrawingContext g, Bitmap b) => RenderCache.Stamp(g, b, cacheScale);

    public override void Render(DrawingContext g)
    {
        if (Bounds.Width < 20 || Bounds.Height < 20) return;
        g.DrawRectangle(Brushes.Transparent, null, new Rect(Bounds.Size)); // 整块区域都能接收鼠标
        CheckScale();
        if (board == null) board = Bake(DrawBoard);
        Stamp(g, board);
    }

    public string Benchmark()
    {
        var w = System.Diagnostics.Stopwatch.StartNew();
        for (int i = 0; i < 20; i++) Bake(DrawBoard).Dispose();
        return "board " + w.ElapsedMilliseconds / 20.0 + " ms";
    }

    void DrawBoard(DrawingContext g) { DrawCase(g); DrawBadge(g); DrawLamps(g, LogoColor, LogoColor); DrawKeys(g); }

    protected void DrawKeys(DrawingContext g)
    {
        foreach (var k in KeyMap.Keys) if (k != Selected) DrawKey(g, k, Unit);
        if (Selected != null) DrawKey(g, Selected, Unit); // 最后画, 光晕不被邻键盖住
    }

    static void Fill(DrawingContext g, Rect r, double radius, Color top, Color bottom) { g.DrawRectangle(Skin.Grad(r, 90, top, bottom), null, r, radius, radius); }
    static Color Mix(Color a, Color b, double t) { return Skin.Mix(a, b, t); }

    // 喷砂阳极氧化铝: 斜向反光带 + 细颗粒 + 倒角高光
    protected void DrawCase(DrawingContext g)
    {
        double u = Unit, rad = u * 0.26; var o = Corner;
        var body = new Rect(o.X - Side * u, o.Y - End * u, (KeyMap.Width + 2 * Side) * u, (KeyMap.Height + 2 * End) * u);
        for (int i = 6; i > 0; i--) g.DrawRectangle(Skin.Solid(Color.FromArgb(26, 0, 0, 0)), null, new Rect(body.X - i, body.Y + u * 0.08, body.Width + 2 * i, body.Height + i * 1.3), rad + i, rad + i);
        Fill(g, body.Translate(new Vector(0, u * 0.08)), rad, Skin.CaseLow, Mix(Skin.CaseLow, Colors.Black, 0.55));

        Color hi = Skin.CaseHi, top = Skin.CaseTop, low = Skin.CaseLow;
        g.DrawRectangle(Skin.Grad(body, 18, (0, Mix(top, hi, 0.55)), (0.16, Mix(top, hi, 0.1)), (0.34, Mix(top, low, 0.25)), (0.5, Mix(top, hi, 0.42)), (0.62, Mix(top, hi, 0.05)), (0.86, Mix(top, low, 0.55)), (1, Mix(top, hi, 0.12))), null, body, rad, rad);
        g.DrawRectangle(Skin.MetalGrain.Value, null, body, rad, rad);
        var edge = body.Deflate(0.8);
        g.DrawRectangle(null, new Pen(Skin.Grad(edge, 70, Color.FromArgb(235, 226, 216, 242), Skin.A(70, hi)), 1.5), edge, rad, rad);
        g.DrawRectangle(null, new Pen(Skin.Solid(Color.FromArgb(38, 20, 10, 34)), 1), body.Deflate(u * 0.07), rad * 0.8, rad * 0.8);

        foreach (var w in Wells) Fill(g, WellRect(w).Translate(new Vector(0, 1.2)), u * 0.1, Skin.A(60, low), Color.FromArgb(150, 214, 200, 236));
        foreach (var w in Wells) Fill(g, WellRect(w), u * 0.1, Colors.Black, Skin.Plate);
    }

    protected static readonly Rect[] Wells = {
        new(0, 0, 1, 1), new(1.25, 0, 4, 1), new(5.5, 0, 4, 1), new(9.75, 0, 4, 1), new(14, 0, 1, 1), new(15.25, 0, 3, 1),
        new(0, 1.25, 15, 5), new(15.25, 1.25, 3, 2.2), new(16.25, 4.25, 1, 2), new(15.25, 5.25, 3, 1) };
    protected Rect WellRect(Rect w) => new Rect(Corner.X + w.X * Unit, Corner.Y + w.Y * Unit, w.Width * Unit, w.Height * Unit).Inflate(Unit * 0.05);

    static RoundedRect FlatTop(Rect r, double rad) { return new RoundedRect(r, 0, 0, rad, rad); } // 上边平直, 下方两角为圆角

    // 导航键下沿的灯带: 亮面黑色面板贴着按键, 一圈细凸边, 中间弧形棱线从上沿滑向右下
    Rect BadgeRect { get { double u = Unit; var o = Corner; return new Rect(o.X + 15.2 * u, o.Y + 3.24 * u, 3.1 * u, 0.46 * u); } }
    protected void DrawBadge(DrawingContext g)
    {
        double u = Unit; var r = BadgeRect;
        g.DrawRectangle(Skin.Solid(Color.FromArgb(130, 200, 186, 224)), null, FlatTop(new Rect(r.X, r.Y, r.Width, r.Height + 1.2), u * 0.18));
        g.DrawRectangle(Skin.Grad(r, 90, Color.FromRgb(104, 102, 108), Color.FromRgb(58, 56, 62)), null, FlatTop(r, u * 0.18));
        var q = new Rect(r.X + u * 0.045, r.Y + u * 0.05, r.Width - u * 0.09, r.Height - u * 0.09);
        double w = q.Width, h = q.Height, t = q.Y, e = q.Bottom;
        var rim = Mix(Color.FromRgb(104, 102, 108), Color.FromRgb(58, 56, 62), 0.4);
        g.DrawRectangle(Skin.Grad(q, 90, Color.FromRgb(9, 9, 10), Color.FromRgb(22, 21, 23)), null, FlatTop(q, u * 0.14));
        g.DrawRectangle(Skin.Grad(q, 8, (0, Skin.A(6, Colors.White)), (0.3, Skin.A(10, Colors.White)), (0.52, Skin.A(30, Colors.White)), (0.74, Skin.A(6, Colors.White)), (1, Skin.A(14, Colors.White))), null, FlatTop(q, u * 0.14));
        var ridge = new StreamGeometry();
        using (var c = ridge.Open())
        {
            c.BeginFigure(new Point(q.X + w * 0.46, t), true);
            c.CubicBezierTo(new Point(q.X + w * 0.60, t + h * 0.05), new Point(q.X + w * 0.66, t + h * 0.45), new Point(q.X + w * 0.745, e));
            c.LineTo(new Point(q.X + w * 0.765, e));
            c.CubicBezierTo(new Point(q.X + w * 0.70, t + h * 0.6), new Point(q.X + w * 0.68, t + h * 0.2), new Point(q.X + w * 0.60, t));
            c.EndFigure(true);
        }
        g.DrawGeometry(Skin.Solid(rim), null, ridge);
    }

    protected void DrawLamps(DrawingContext g, Color bar, Color dot)
    {
        double u = Unit; var r = BadgeRect; double cy = r.Y + r.Height * 0.5;
        Lamp(g, new Rect(r.X + u * 0.22, cy - u * 0.05, u * 0.58, u * 0.1), bar, u);
        Lamp(g, new Rect(r.Right - u * 0.45, cy - u * 0.1, u * 0.2, u * 0.2), dot, u);
    }
    static void Lamp(DrawingContext g, Rect r, Color c, double u)
    {
        if (Math.Max(c.R, Math.Max(c.G, c.B)) > 90)
            for (int i = 4; i > 0; i--) { double d = i * u * 0.022; g.DrawRectangle(Skin.Solid(Skin.A(22, c)), null, r.Inflate(d), r.Height / 2 + d, r.Height / 2 + d); }
        g.DrawRectangle(Skin.Solid(c), null, r, r.Height / 2, r.Height / 2);
    }

    // 0 浅色字母区, 1 灰紫功能区, 2 紫色点缀
    protected static int Tone(KeyPos k)
    {
        if (k.Row == 0 && k.Col == 0 || k.Row == 3 && k.Col == 13) return 2;
        if (k.X >= 15 || k.Row == 0 && k.Col >= 5 && k.Col <= 8 || k.Row == 4 && k.Col == 12) return 1;
        if (k.Row == 5) return k.Col == 5 ? 0 : 1;
        if (k.Row >= 2 && k.Col == 0 || k.Row == 1 && k.Col == 13 || k.Row == 4 && k.Col == 13) return 1;
        return 0;
    }

    static Geometry Quad(params Point[] p) { return new PolylineGeometry(p, true); }

    // 磨砂塑料键帽: 四面斜壁各有明暗, 顶面微凹, 上沿一道高光
    void DrawKey(DrawingContext g, KeyPos k, double u)
    {
        var r = Box(k); int tone = Tone(k); bool sel = k == Selected;
        Color top = tone == 0 ? Skin.AlphaTop : tone == 1 ? Skin.ModTop : Skin.PopTop;
        Color side = tone == 0 ? Skin.AlphaSide : tone == 1 ? Skin.ModSide : Skin.PopSide;
        Color ink = tone == 0 ? Skin.AlphaInk : tone == 1 ? Skin.ModInk : Skin.PopInk;
        if (k == Hover && !sel) { top = Mix(top, Colors.White, 0.22); side = Mix(side, Colors.White, 0.08); }
        if (sel) { top = Mix(Skin.Bright, Colors.White, 0.12); side = Skin.Accent; ink = Color.FromRgb(38, 26, 62); }
        var face = new Rect(r.X + u * 0.1, r.Y + u * 0.045, r.Width - u * 0.2, r.Height - u * 0.225);

        if (sel) for (int i = 5; i > 0; i--) g.DrawRectangle(Skin.Solid(Skin.A(38, Skin.Bright)), null, r.Inflate(i * u * 0.02), u * (0.1 + i * 0.02), u * (0.1 + i * 0.02));
        Fill(g, r, u * 0.1, Mix(side, Colors.White, 0.16), Mix(side, Colors.Black, 0.3));
        using (g.PushClip(new RoundedRect(r, u * 0.1)))
        {
            g.DrawGeometry(Skin.Solid(Skin.A(34, Colors.White)), null, Quad(r.TopLeft, new Point(face.X + 2, face.Y + 2), new Point(face.X + 2, face.Bottom - 2), r.BottomLeft));
            g.DrawGeometry(Skin.Solid(Skin.A(46, Colors.Black)), null, Quad(r.TopRight, new Point(face.Right - 2, face.Y + 2), new Point(face.Right - 2, face.Bottom - 2), r.BottomRight));
        }
        double fr = u * 0.11;
        g.DrawRectangle(Skin.Grad(face, 62, Mix(top, Colors.White, 0.30), Mix(top, Colors.Black, 0.07)), null, face, fr, fr);
        g.DrawRectangle(Skin.PlasticGrain.Value, null, face, fr, fr);
        g.DrawRectangle(null, new Pen(Skin.Grad(face, 90, Skin.A(tone == 0 ? 220 : 130, Colors.White), Skin.A(0, Colors.White)), 1), face, fr, fr);
        if (Keys == null) return;

        string s = Codes.Cap(Keys[Layer * Keyboard.PerLayer + k.Index], Codes.IsMac(Layer));
        if (s == "") return;
        // 只有两种字号: 单个字符用大号, 其余一律小号
        double size = u * (s.Length == 1 ? 0.3 : WordSize), limit = face.Width - u * 0.1, x = face.X + u * 0.06, y = face.Y + u * (s.Length == 1 ? 0.035 : 0.085);
        foreach (var line in s.Split('\n'))
        {
            var f = Skin.Write(line, size, ink);
            if (f.Width > limit) f = Skin.Write(line, size * limit / f.Width, ink);
            g.DrawText(f, new Point(x, y));
            y += size * 1.22;
        }
    }

    protected KeyPos Hit(PointerEventArgs e) { var p = e.GetPosition(this); return KeyMap.Keys.FirstOrDefault(k => Box(k).Contains(p)); }
    protected override void OnPointerMoved(PointerEventArgs e)
    {
        var k = Hit(e);
        if (k == Hover) return;
        Hover = k; Cursor = new Cursor(k == null ? StandardCursorType.Arrow : StandardCursorType.Hand); Redraw();
    }
    protected override void OnPointerExited(PointerEventArgs e) { if (Hover != null) { Hover = null; Redraw(); } }
    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        var k = Hit(e);
        if (k == null) return;
        Selected = k; Redraw();
        if (KeyPicked != null) KeyPicked(k);
    }
}

// 用一排竖线表示数值的滑块
class LineSlider : Control
{
    int val;
    public int Maximum = 100;
    public Func<int, string> Format = v => v.ToString();
    public event Action ValueChanged;
    public int Value
    {
        get { return val; }
        set { int v = Math.Max(0, Math.Min(Maximum, value)); if (v == val) return; val = v; InvalidateVisual(); if (ValueChanged != null) ValueChanged(); }
    }
    public LineSlider() { Focusable = true; Height = 34; Cursor = new Cursor(StandardCursorType.Hand); }
    int Bars { get { return Math.Min(48, Maximum + 1); } } // 档位少时一档一根线
    double Track { get { return Bounds.Width - 58; } }

    public override void Render(DrawingContext g)
    {
        g.DrawRectangle(Brushes.Transparent, IsFocused ? new Pen(Skin.Solid(Skin.A(90, Skin.Bright)), 1) : null, new Rect(Bounds.Size).Deflate(0.5), 5, 5);
        if (Track < 20) return; // 还没有排版
        double step = (Track - 8) / (Bars - 1);
        int lit = Maximum < 48 ? val + 1 : val == 0 ? 0 : Math.Max(1, (int)Math.Round((double)val / Maximum * Bars));
        for (int i = 0; i < Bars; i++)
        {
            bool head = i + 1 == lit;
            double h = (head ? 1 : i < lit ? 0.35 + 0.12 * (i * 4 / Bars) : 0.25) * (Bounds.Height - 8), x = 4 + i * step;
            g.DrawLine(new Pen(Skin.Solid(head ? Colors.White : i < lit ? Skin.Bright : Skin.Line), 2, null, PenLineCap.Round), new Point(x, (Bounds.Height - h) / 2), new Point(x, (Bounds.Height + h) / 2));
        }
        var t = Skin.Write(Format(val), 12, Skin.Text);
        g.DrawText(t, new Point(Bounds.Width - t.Width - 4, (Bounds.Height - t.Height) / 2));
    }
    void Set(PointerEventArgs e) { Value = (int)Math.Round((e.GetPosition(this).X - 4) / (Track - 8) * Maximum); }
    protected override void OnPointerPressed(PointerPressedEventArgs e) { Focus(); Set(e); }
    protected override void OnPointerMoved(PointerEventArgs e) { if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) Set(e); }
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs e) { base.OnPropertyChanged(e); if (e.Property == IsFocusedProperty) InvalidateVisual(); }
    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.Key == Key.Left || e.Key == Key.Down) { Value--; e.Handled = true; }
        if (e.Key == Key.Right || e.Key == Key.Up) { Value++; e.Handled = true; }
        base.OnKeyDown(e);
    }
}

// 普通取色板: 左右是色相, 上下是深浅
class ColorPicker : Control
{
    double hue, sat;
    static readonly IBrush rainbow = new ImmutableLinearGradientBrush(Enumerable.Range(0, 7).Select(i => new ImmutableGradientStop(i / 6.0, LedColor.Hue(i * 60 % 360, 1))).ToList(), startPoint: new RelativePoint(0, 0, RelativeUnit.Relative), endPoint: new RelativePoint(1, 0, RelativeUnit.Relative));
    static readonly IBrush fade = new ImmutableLinearGradientBrush(new[] { new ImmutableGradientStop(0, Color.FromArgb(0, 255, 255, 255)), new ImmutableGradientStop(1, Colors.White) }, startPoint: new RelativePoint(0, 0, RelativeUnit.Relative), endPoint: new RelativePoint(0, 1, RelativeUnit.Relative));
    public event Action Picked;
    public ColorPicker() { Cursor = new Cursor(StandardCursorType.Cross); }

    public Color Value
    {
        get { return LedColor.Hue(hue, sat); }
        set { var h = value.ToHsv(); hue = h.H; sat = h.S; InvalidateVisual(); }
    }
    public override void Render(DrawingContext g)
    {
        var r = new Rect(Bounds.Size);
        if (r.Width < 20 || r.Height < 20) return; // 还没有排版
        g.DrawRectangle(rainbow, null, r, 5, 5); g.DrawRectangle(fade, null, r, 5, 5);
        var p = new Point(Math.Clamp(hue / 360 * r.Width, 8, r.Width - 8), Math.Clamp((1 - sat) * r.Height, 8, r.Height - 8));
        g.DrawEllipse(Skin.Solid(Value), new Pen(Skin.Solid(Color.FromRgb(40, 36, 50)), 4), p, 6, 6);
        g.DrawEllipse(null, new Pen(Brushes.White, 2), p, 6, 6);
    }
    void Pick(PointerEventArgs e)
    {
        var p = e.GetPosition(this);
        hue = Math.Clamp(p.X / Bounds.Width, 0, 0.9999) * 360; sat = 1 - Math.Clamp(p.Y / Bounds.Height, 0, 1);
        InvalidateVisual(); if (Picked != null) Picked();
    }
    protected override void OnPointerPressed(PointerPressedEventArgs e) { Pick(e); }
    protected override void OnPointerMoved(PointerEventArgs e) { if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) Pick(e); }
}
