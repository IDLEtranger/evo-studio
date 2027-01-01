// 灯光颜色换算
using System;
using System.Linq;
using Avalonia.Media;

// 屏幕颜色是 sRGB (非线性), LED 的亮度与数值成正比 (线性). 两者之间必须换算,
// 否则浅色在灯上会发白, 橙色会偏黄.
static class LedColor
{
    const double Gamma = 2.2;

    // 固件的 HSV (各 0-255) -> 线性 RGB (0-1)
    static double[] Linear(double h, double s, double v)
    {
        double hh = h / 255.0 * 6, sv = s / 255.0;
        Func<double, double> ch = n => { double k = (n + hh) % 6; return v / 255.0 * (1 - sv * Math.Max(0, Math.Min(Math.Min(k, 4 - k), 1))); };
        return new[] { ch(5), ch(3), ch(1) };
    }

    // 灯实际看起来的颜色
    public static Color ToScreen(double h, double s, double v = 255)
    {
        h = (h % 256 + 256) % 256; s = Math.Max(0, Math.Min(255, s)); v = Math.Max(0, Math.Min(255, v));
        var c = Linear(h, s, v).Select(x => (int)Math.Round(255 * Math.Pow(x, 1 / Gamma))).ToArray();
        return Color.FromRgb((byte)c[0], (byte)c[1], (byte)c[2]);
    }

    // 想要的屏幕颜色 -> 应该发给固件的 { 色相, 饱和度 }
    public static byte[] ToDevice(Color c)
    {
        double r = Math.Pow(c.R / 255.0, Gamma), g = Math.Pow(c.G / 255.0, Gamma), b = Math.Pow(c.B / 255.0, Gamma);
        double max = Math.Max(r, Math.Max(g, b)), d = max - Math.Min(r, Math.Min(g, b));
        if (max == 0 || d == 0) return new byte[] { 0, 0 };
        double h = max == r ? (g - b) / d : max == g ? 2 + (b - r) / d : 4 + (r - g) / d;
        if (h < 0) h += 6;
        return new[] { (byte)(Math.Round(h / 6 * 255) % 255), (byte)Math.Round(d / max * 255) };
    }

    // 屏幕空间的色相 (0-360) 与饱和度 (0-1)
    public static Color Hue(double h, double s)
    {
        Func<double, int> ch = n => { double k = (n + h / 60) % 6; return (int)Math.Round(255 * (1 - s * Math.Max(0, Math.Min(Math.Min(k, 4 - k), 1)))); };
        return Color.FromRgb((byte)ch(5), (byte)ch(3), (byte)ch(1));
    }
}
