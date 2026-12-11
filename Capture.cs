using System.Drawing;
using System.Runtime.InteropServices;

namespace Chromalamp;

internal sealed class Frame
{
    public double R;
    public double G;
    public double B;
    public double Lum;
    public double AvgR;
    public double AvgG;
    public double AvgB;
    public int Dominant = -1;
    public double[] Weights = new double[Analyzer.Buckets];
    public Color[] BucketColors = new Color[Analyzer.Buckets];
}

internal sealed class MonitorInfo
{
    public Rectangle Bounds { get; init; }
    public bool Primary { get; init; }
    public string Name { get; init; } = "";

    public static List<MonitorInfo> List()
    {
        var list = new List<MonitorInfo>();
        Native.MonitorEnumProc proc = (IntPtr handle, IntPtr dc, ref Native.RECT rect, IntPtr data) =>
        {
            var info = new Native.MONITORINFOEX { cbSize = Marshal.SizeOf<Native.MONITORINFOEX>(), szDevice = "" };
            if (Native.GetMonitorInfo(handle, ref info))
            {
                var r = info.rcMonitor;
                list.Add(new MonitorInfo
                {
                    Bounds = Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom),
                    Primary = (info.dwFlags & 1) != 0,
                    Name = info.szDevice ?? ""
                });
            }
            return true;
        };
        Native.EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, proc, IntPtr.Zero);
        GC.KeepAlive(proc);

        return list
            .OrderByDescending(m => m.Primary)
            .ThenBy(m => m.Bounds.X)
            .ThenBy(m => m.Bounds.Y)
            .ToList();
    }

    public static List<MonitorInfo> ListPhysical()
    {
        IntPtr previous = IntPtr.Zero;
        try
        {
            previous = Native.SetThreadDpiAwarenessContext(new IntPtr(-4));
        }
        catch
        {
        }

        try
        {
            return List();
        }
        finally
        {
            if (previous != IntPtr.Zero)
            {
                try
                {
                    Native.SetThreadDpiAwarenessContext(previous);
                }
                catch
                {
                }
            }
        }
    }

    public string Describe(int index)
    {
        return $"Display {index + 1}{(Primary ? " (primary)" : "")}  {Bounds.Width}x{Bounds.Height}";
    }
}

internal sealed class ScreenCapture : IDisposable
{
    public const int Width = 64;
    public const int Height = 36;
    public const int Pixels = Width * Height;

    private IntPtr memDc = IntPtr.Zero;
    private IntPtr bitmap = IntPtr.Zero;
    private IntPtr oldBitmap = IntPtr.Zero;
    private IntPtr bits = IntPtr.Zero;
    private readonly byte[] buffer = new byte[Pixels * 4];
    private int rop = Native.SRCCOPY | Native.CAPTUREBLT;

    private void EnsureInit(IntPtr screenDc)
    {
        if (memDc != IntPtr.Zero) return;

        memDc = Native.CreateCompatibleDC(screenDc);
        if (memDc == IntPtr.Zero) throw new InvalidOperationException("Could not create a capture context");

        var info = new Native.BITMAPINFO();
        info.bmiHeader.biSize = (uint)Marshal.SizeOf<Native.BITMAPINFOHEADER>();
        info.bmiHeader.biWidth = Width;
        info.bmiHeader.biHeight = -Height;
        info.bmiHeader.biPlanes = 1;
        info.bmiHeader.biBitCount = 32;
        info.bmiHeader.biCompression = 0;

        bitmap = Native.CreateDIBSection(memDc, ref info, 0, out bits, IntPtr.Zero, 0);
        if (bitmap == IntPtr.Zero || bits == IntPtr.Zero) throw new InvalidOperationException("Could not create a capture surface");

        oldBitmap = Native.SelectObject(memDc, bitmap);
        Native.SetStretchBltMode(memDc, Native.HALFTONE);
    }

    public byte[] Grab(Rectangle region)
    {
        if (region.Width <= 0 || region.Height <= 0) throw new InvalidOperationException("The selected display has no size");

        IntPtr screenDc = Native.GetDC(IntPtr.Zero);
        if (screenDc == IntPtr.Zero) throw new InvalidOperationException("Could not read the screen");

        try
        {
            EnsureInit(screenDc);
            bool ok = Native.StretchBlt(memDc, 0, 0, Width, Height, screenDc, region.X, region.Y, region.Width, region.Height, rop);
            if (!ok && rop != Native.SRCCOPY)
            {
                rop = Native.SRCCOPY;
                ok = Native.StretchBlt(memDc, 0, 0, Width, Height, screenDc, region.X, region.Y, region.Width, region.Height, rop);
            }
            if (!ok) throw new InvalidOperationException("Windows refused the screen capture");
        }
        finally
        {
            Native.ReleaseDC(IntPtr.Zero, screenDc);
        }

        Marshal.Copy(bits, buffer, 0, buffer.Length);
        return buffer;
    }

    public void Dispose()
    {
        if (memDc != IntPtr.Zero)
        {
            if (oldBitmap != IntPtr.Zero) Native.SelectObject(memDc, oldBitmap);
            if (bitmap != IntPtr.Zero) Native.DeleteObject(bitmap);
            Native.DeleteDC(memDc);
            memDc = IntPtr.Zero;
            bitmap = IntPtr.Zero;
            bits = IntPtr.Zero;
        }
    }
}

internal static class Analyzer
{
    public const int Buckets = 18;

    public static Frame Analyze(byte[] buf, int pixels, bool average, bool ignoreBars)
    {
        var w = new double[Buckets];
        var sr = new double[Buckets];
        var sg = new double[Buckets];
        var sb = new double[Buckets];
        double ar = 0, ag = 0, ab = 0, lum = 0;
        int avgCount = 0;

        for (int i = 0; i < pixels; i++)
        {
            int o = i * 4;
            double b = buf[o];
            double g = buf[o + 1];
            double r = buf[o + 2];

            lum += (0.2126 * r + 0.7152 * g + 0.0722 * b) / 255.0;

            double max = Math.Max(r, Math.Max(g, b));
            double min = Math.Min(r, Math.Min(g, b));

            if (!(ignoreBars && max < 14))
            {
                ar += r;
                ag += g;
                ab += b;
                avgCount++;
            }

            double delta = max - min;
            if (delta <= 0) continue;

            double v = max / 255.0;
            double sat = delta / max;
            double weight = sat * sat * (0.15 + v);
            if (weight < 0.01) continue;

            double h;
            if (max == r) h = ((g - b) / delta) % 6.0;
            else if (max == g) h = (b - r) / delta + 2.0;
            else h = (r - g) / delta + 4.0;
            if (h < 0) h += 6.0;

            int k = (int)(h / 6.0 * Buckets) % Buckets;
            w[k] += weight;
            sr[k] += r * weight;
            sg[k] += g * weight;
            sb[k] += b * weight;
        }

        if (avgCount == 0) avgCount = 1;
        double avgR = ar / avgCount;
        double avgG = ag / avgCount;
        double avgB = ab / avgCount;

        int best = -1;
        double bestScore = 0;
        for (int k = 0; k < Buckets; k++)
        {
            double score = w[k] + 0.5 * (w[(k + Buckets - 1) % Buckets] + w[(k + 1) % Buckets]);
            if (score > bestScore)
            {
                bestScore = score;
                best = k;
            }
        }

        var frame = new Frame { Lum = lum / pixels, AvgR = avgR, AvgG = avgG, AvgB = avgB };

        if (average || best < 0 || bestScore < pixels * 0.01)
        {
            frame.R = avgR;
            frame.G = avgG;
            frame.B = avgB;
            frame.Dominant = -1;
        }
        else
        {
            double tw = 0, rr = 0, gg = 0, bb = 0;
            for (int d = -1; d <= 1; d++)
            {
                int k = (best + d + Buckets) % Buckets;
                tw += w[k];
                rr += sr[k];
                gg += sg[k];
                bb += sb[k];
            }
            frame.R = rr / tw;
            frame.G = gg / tw;
            frame.B = bb / tw;
            frame.Dominant = best;
        }

        for (int k = 0; k < Buckets; k++)
        {
            frame.Weights[k] = w[k];
            if (w[k] > 0)
            {
                frame.BucketColors[k] = Color.FromArgb(ClampByte(sr[k] / w[k]), ClampByte(sg[k] / w[k]), ClampByte(sb[k] / w[k]));
            }
            else
            {
                frame.BucketColors[k] = FromHsv(k * 360.0 / Buckets + 10.0, 0.55, 0.45);
            }
        }

        return frame;
    }

    public static int ClampByte(double v)
    {
        return (int)Math.Clamp(Math.Round(v), 0, 255);
    }

    public static Color FromHsv(double h, double s, double v)
    {
        h = ((h % 360.0) + 360.0) % 360.0;
        double c = v * s;
        double x = c * (1 - Math.Abs((h / 60.0) % 2 - 1));
        double m = v - c;
        double r, g, b;
        if (h < 60) { r = c; g = x; b = 0; }
        else if (h < 120) { r = x; g = c; b = 0; }
        else if (h < 180) { r = 0; g = c; b = x; }
        else if (h < 240) { r = 0; g = x; b = c; }
        else if (h < 300) { r = x; g = 0; b = c; }
        else { r = c; g = 0; b = x; }
        return Color.FromArgb(ClampByte((r + m) * 255), ClampByte((g + m) * 255), ClampByte((b + m) * 255));
    }

    public static Color TempToColor(int temp)
    {
        var stops = new (int Kelvin, int R, int G, int B)[]
        {
            (2700, 255, 169, 87),
            (4500, 255, 228, 206),
            (6500, 201, 226, 255)
        };
        var from = temp <= stops[1].Kelvin ? stops[0] : stops[1];
        var to = temp <= stops[1].Kelvin ? stops[1] : stops[2];
        double t = Math.Clamp((temp - from.Kelvin) / (double)(to.Kelvin - from.Kelvin), 0.0, 1.0);
        return Color.FromArgb(
            ClampByte(from.R + (to.R - from.R) * t),
            ClampByte(from.G + (to.G - from.G) * t),
            ClampByte(from.B + (to.B - from.B) * t));
    }
}
