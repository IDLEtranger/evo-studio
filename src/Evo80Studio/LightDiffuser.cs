using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

// 键宽为单位，在低分辨率光照图上混合线性 RGB。权重只和物理布局有关。
sealed class LightDiffuser
{
    const int Samples = 12;
    public const double Border = 0.25;
    const int Width = (int)((KeyMap.Width + 2 * Border) * Samples);
    const int Height = (int)((KeyMap.Height + 2 * Border) * Samples);
    static readonly byte[] gamma = BuildGamma();
    static byte[] BuildGamma()
    {
        var table = new byte[16385];
        for (int i = 0; i < table.Length; i++) table[i] = LedColor.Encode(i / 16384.0);
        return table;
    }
    static byte Encode(float value) => gamma[Math.Clamp((int)(value * 16384 + 0.5f), 0, 16384)];

    readonly record struct Tap(int Key, float Weight);
    readonly Tap[] taps;
    readonly int[] offsets = new int[Width * Height + 1];
    readonly byte[] pixels = new byte[Width * Height * 4];
    public readonly Vector3[] Colors = new Vector3[Keyboard.PerLayer];

    public LightDiffuser()
    {
        var weights = new List<Tap>();
        for (int i = 0; i < Width * Height; i++)
        {
            double x = (i % Width + 0.5) / Samples - Border;
            double y = (i / Width + 0.5) / Samples - Border;
            double sum = 0;
            foreach (var k in KeyMap.Keys)
            {
                // 长键沿键身扩散，避免空格键两端断光。
                double dx = x - Math.Clamp(x, k.X + 0.5, k.X + k.W - 0.5);
                double dy = y - k.Y - 0.5;
                double d2 = dx * dx + dy * dy;
                if (d2 > 2.25) continue;
                double w = Math.Exp(-3.6 * d2);
                weights.Add(new Tap(k.Index, (float)w));
                sum += w;
            }
            offsets[i + 1] = weights.Count;
            for (int j = offsets[i]; j < weights.Count; j++)
                weights[j] = new Tap(weights[j].Key, (float)(weights[j].Weight / sum));
        }
        taps = weights.ToArray();
    }

    public Vector3 At(double x, double y) => Sample((int)((y + Border) * Samples) * Width + (int)((x + Border) * Samples));

    Vector3 Sample(int i)
    {
        var rgb = Vector3.Zero;
        for (int j = offsets[i]; j < offsets[i + 1]; j++)
            rgb += Colors[taps[j].Key] * taps[j].Weight;
        return rgb;
    }

    public WriteableBitmap CreateBitmap() => new WriteableBitmap(new PixelSize(Width, Height),
        new Avalonia.Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Opaque);

    public void Update(WriteableBitmap bitmap)
    {
        for (int i = 0; i < Width * Height; i++)
        {
            var rgb = Sample(i);
            pixels[4 * i] = Encode(rgb.Z);
            pixels[4 * i + 1] = Encode(rgb.Y);
            pixels[4 * i + 2] = Encode(rgb.X);
            pixels[4 * i + 3] = 255;
        }
        using var frame = bitmap.Lock();
        for (int y = 0; y < Height; y++)
            Marshal.Copy(pixels, y * Width * 4, frame.Address + y * frame.RowBytes, Width * 4);
    }
}
