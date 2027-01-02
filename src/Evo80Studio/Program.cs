using System;
using System.Globalization;
using System.IO;
using System.Linq;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using Avalonia.Media.Imaging;

partial class App : Application
{
    public static string[] Args = new string[0];
    public override void Initialize() { AvaloniaXamlLoader.Load(this); Name = "EVO80 Studio"; }
    public override void OnFrameworkInitializationCompleted()
    {
        if (!(ApplicationLifetime is IClassicDesktopStyleApplicationLifetime life)) { base.OnFrameworkInitializationCompleted(); return; }
        string cmd = Args.Length > 0 ? Args[0] : "";
        var w = new MainWindow(cmd == "--demo" || cmd == "--shots");
        life.MainWindow = w;
        if (cmd == "--shots") w.Opened += async delegate
        {
            try { await System.Threading.Tasks.Task.Delay(1000); await w.Shots(Args[1], Args.Length > 2 ? Args[2] : null); life.Shutdown(); }
            catch (Exception e) { Console.WriteLine(e); life.Shutdown(1); }
        };
        base.OnFrameworkInitializationCompleted();
    }
}

static class AppIcon
{
    public static RenderTargetBitmap Draw(int size)
    {
        var b = new RenderTargetBitmap(new PixelSize(size, size), new Vector(96, 96));
        using (var g = b.CreateDrawingContext())
        {
            double s = size / 32.0; var r = new Rect(s, s, 30 * s, 30 * s);
            g.DrawRectangle(Skin.Grad(r, 60, Skin.CaseHi, Skin.CaseLow), null, r, 7 * s, 7 * s);
            g.DrawRectangle(null, new Pen(Skin.Grad(r, 70, Skin.A(200, Colors.White), Skin.A(20, Colors.White)), 0.6 * s), r.Deflate(0.5 * s), 6.6 * s, 6.6 * s);
            var pen = new Pen(Brushes.White, 2.5 * s, null, PenLineCap.Round);
            for (int y = 0; y < 3; y++)
                for (int x = 0; x < 3; x++)
                {
                    double a = (x + y) * Math.PI / 4, cx = (8 + x * 8) * s, cy = (8 + y * 8) * s, dx = Math.Cos(a) * 2.5 * s, dy = Math.Sin(a) * 2.5 * s;
                    g.DrawLine(pen, new Point(cx - dx, cy - dy), new Point(cx + dx, cy + dy));
                }
        }
        return b;
    }
}

static class Program
{
    public static AppBuilder BuildAvaloniaApp() { return AppBuilder.Configure<App>().UsePlatformDetect(); }

    [STAThread]
    static int Main(string[] args)
    {
        App.Args = args;
        string cmd = args.Length > 0 ? args[0] : "";
        if (cmd == "--selftest") return Tests.Run();
        if (cmd == "--lighttest") return Tests.LightDevice();
        if (cmd == "--timing") return Tests.Timing();
        if (cmd == "--devicetest") return Tests.Device();
        if (cmd == "--health") { Console.WriteLine(MainWindow.HealthText()); return 0; }
        if (cmd == "--setlight") // 临时设置按键灯 (不保存): 亮度,效果,速度,色相,饱和度
        {
            string err;
            using (var k = Keyboard.Connect(out err))
            {
                if (k == null) { Console.WriteLine(err); return 1; }
                k.SetLight(Keyboard.MatrixChannel, args[1].Split(',').Select(byte.Parse).ToArray());
                Console.WriteLine("matrix " + string.Join(",", k.ReadLight(Keyboard.MatrixChannel)));
            }
            return 0;
        }
        if (cmd == "--icon") // 生成各尺寸图标, 供打包使用
        {
            BuildAvaloniaApp().SetupWithoutStarting();
            foreach (int n in new[] { 16, 32, 64, 128, 256, 512, 1024 }) using (var b = AppIcon.Draw(n)) b.Save(Path.Combine(args[1], n + ".png"));
            return 0;
        }
        return BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }
}
