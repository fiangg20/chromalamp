using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Chromalamp;

internal enum Severity
{
    Info,
    Success,
    Warning,
    Error
}

internal sealed class InfoBar : BufferedControl
{
    private Severity kind = Severity.Info;
    private string title = "";
    private string message = "";

    public Control? ActionControl { get; set; }

    public InfoBar()
    {
        BackColor = Theme.InfoBg;
        Height = Px(56);
    }

    public Severity Kind
    {
        get => kind;
        set
        {
            kind = value;
            BackColor = BackFor(value);
            Invalidate();
        }
    }

    public string Title
    {
        get => title;
        set
        {
            title = value;
            Invalidate();
        }
    }

    public string Message
    {
        get => message;
        set
        {
            message = value;
            Invalidate();
        }
    }

    private static Color BackFor(Severity s)
    {
        return s switch
        {
            Severity.Success => Theme.SuccessBg,
            Severity.Warning => Theme.WarnBg,
            Severity.Error => Theme.ErrorBg,
            _ => Theme.InfoBg
        };
    }

    private static Color IconFor(Severity s)
    {
        return s switch
        {
            Severity.Success => Theme.Good,
            Severity.Warning => Theme.Warn,
            Severity.Error => Theme.Bad,
            _ => Theme.Accent
        };
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        if (ActionControl != null)
        {
            ActionControl.Location = new Point(Width - ActionControl.Width - Px(16), (Height - ActionControl.Height) / 2);
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = Begin(e);
        FillRound(g, new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f), Px(4), BackColor, Theme.Border);

        float d = Px(18);
        var icon = new RectangleF(Px(16), (Height - d) / 2f, d, d);
        using (var brush = new SolidBrush(IconFor(kind)))
        {
            g.FillEllipse(brush, icon);
        }
        DrawGlyph(g, icon);

        int x = Px(46);
        int actionWidth = ActionControl != null ? ActionControl.Width + Px(16) : 0;
        var measured = TextRenderer.MeasureText(g, title, Theme.Semi, new Size(int.MaxValue, Height), TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
        Theme.Draw(g, title, Theme.Semi, Theme.Fg, new Rectangle(x, 0, measured.Width + Px(2), Height));
        int messageX = x + measured.Width + Px(12);
        Theme.Draw(g, message, Theme.Body, Theme.Muted, new Rectangle(messageX, 0, Math.Max(Px(20), Width - messageX - actionWidth - Px(16)), Height));
    }

    private void DrawGlyph(Graphics g, RectangleF icon)
    {
        float d = icon.Width;
        float cx = icon.X + d / 2f;
        float cy = icon.Y + d / 2f;
        using var pen = new Pen(Color.Black, Math.Max(1.5f, Theme.Pxf(1.6))) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
        using var fill = new SolidBrush(Color.Black);
        float dot = d * 0.07f;
        switch (kind)
        {
            case Severity.Success:
                g.DrawLines(pen, new[] { new PointF(cx - d * 0.22f, cy), new PointF(cx - d * 0.06f, cy + d * 0.16f), new PointF(cx + d * 0.24f, cy - d * 0.16f) });
                break;
            case Severity.Warning:
                g.DrawLine(pen, cx, cy - d * 0.26f, cx, cy + d * 0.06f);
                g.FillEllipse(fill, cx - dot, cy + d * 0.2f - dot, dot * 2, dot * 2);
                break;
            case Severity.Error:
                g.DrawLine(pen, cx - d * 0.18f, cy - d * 0.18f, cx + d * 0.18f, cy + d * 0.18f);
                g.DrawLine(pen, cx + d * 0.18f, cy - d * 0.18f, cx - d * 0.18f, cy + d * 0.18f);
                break;
            default:
                g.FillEllipse(fill, cx - dot, cy - d * 0.24f - dot, dot * 2, dot * 2);
                g.DrawLine(pen, cx, cy - d * 0.06f, cx, cy + d * 0.26f);
                break;
        }
    }
}

internal sealed class PreviewSwatch : BufferedControl
{
    public Color Value { get; private set; } = Color.FromArgb(32, 32, 32);

    public PreviewSwatch()
    {
        BackColor = Theme.Card;
        Size = new Size(Px(64), Px(32));
    }

    public void Set(Color color)
    {
        if (color.ToArgb() == Value.ToArgb()) return;
        Value = color;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = Begin(e);
        FillRound(g, new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f), Px(4), Value, Color.FromArgb(80, 255, 255, 255));
    }
}

internal sealed class QuickSwatch
{
    public Color Color { get; init; }
    public string Name { get; init; } = "";
    public int Temp { get; init; }
}

internal sealed class SwatchRow : BufferedControl
{
    private int hover = -1;

    public List<QuickSwatch> Items { get; } = new();

    public event Action<QuickSwatch>? Picked;

    public SwatchRow()
    {
        BackColor = Theme.Card;
        Cursor = Cursors.Hand;
    }

    private int Cell => Px(28);
    private int CellGap => Px(8);

    private Rectangle CellRect(int i)
    {
        int total = Items.Count * Cell + Math.Max(0, Items.Count - 1) * CellGap;
        int x = Width - Px(16) - total + i * (Cell + CellGap);
        return new Rectangle(x, (Height - Cell) / 2, Cell, Cell);
    }

    private int HitTest(Point p)
    {
        for (int i = 0; i < Items.Count; i++)
        {
            if (CellRect(i).Contains(p)) return i;
        }
        return -1;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        int h = HitTest(e.Location);
        if (h != hover)
        {
            hover = h;
            Invalidate();
        }
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        hover = -1;
        Invalidate();
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (e.Button != MouseButtons.Left) return;
        int h = HitTest(e.Location);
        if (h >= 0) Picked?.Invoke(Items[h]);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = Begin(e);
        FillRound(g, new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f), Px(8), BackColor, Theme.Border);

        int textWidth = Math.Max(Px(40), CellRect(0).X - Px(32));
        int top = (Height - Px(40)) / 2;
        Theme.Draw(g, "Quick colors", Theme.Body, Theme.Fg, new Rectangle(Px(16), top, textWidth, Px(22)));
        Theme.Draw(g, hover >= 0 ? Items[hover].Name : "Pick a color or a white", Theme.Small, Theme.Muted, new Rectangle(Px(16), top + Px(21), textWidth, Px(18)));

        for (int i = 0; i < Items.Count; i++)
        {
            var r = CellRect(i);
            Color fill = Items[i].Temp > 0 ? Analyzer.TempToColor(Items[i].Temp) : Items[i].Color;
            FillRound(g, r, Px(4), fill, Color.FromArgb(80, 255, 255, 255));
            if (i == hover)
            {
                var ring = RectangleF.Inflate(r, Px(3), Px(3));
                using var path = Theme.Round(ring, Px(6));
                using var pen = new Pen(Theme.Fg, Math.Max(1.5f, Theme.Pxf(1.5)));
                g.DrawPath(pen, path);
            }
        }
        DimIfDisabled(g);
    }
}

internal sealed class ColorPicker : BufferedControl
{
    private readonly InputBox hexBox = new();
    private double hue;
    private double sat = 1;
    private double val = 1;
    private Bitmap? spectrum;
    private int spectrumKey = -1;
    private Size spectrumSize;
    private bool dragSv;
    private bool dragHue;

    public event Action? ColorChanged;

    public ColorPicker()
    {
        BackColor = Theme.Card;
        hexBox.Width = Px(120);
        hexBox.Committed += OnHexCommitted;
        Controls.Add(hexBox);
        UpdateHex();
    }

    public Color Value => Analyzer.FromHsv(hue, sat, val);

    private Rectangle SvRect
    {
        get
        {
            int pad = Px(16);
            int w = Math.Clamp(Width - Px(300), Px(160), Px(340));
            int h = Math.Max(Px(80), Height - pad * 2 - Px(34));
            return new Rectangle(pad, pad, w, h);
        }
    }

    private Rectangle HueRect
    {
        get
        {
            var sv = SvRect;
            return new Rectangle(sv.X, sv.Bottom + Px(10), sv.Width, Px(24));
        }
    }

    private Rectangle PreviewRect
    {
        get
        {
            var sv = SvRect;
            return new Rectangle(sv.Right + Px(28), sv.Y, Px(72), Px(72));
        }
    }

    private void PlaceChildren()
    {
        var pv = PreviewRect;
        hexBox.Location = new Point(pv.X, pv.Bottom + Px(34));
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        PlaceChildren();
    }

    public void SetValue(Color color, bool raise)
    {
        double r = color.R / 255.0;
        double g = color.G / 255.0;
        double b = color.B / 255.0;
        double max = Math.Max(r, Math.Max(g, b));
        double min = Math.Min(r, Math.Min(g, b));
        double delta = max - min;
        val = max;
        sat = max <= 0 ? 0 : delta / max;
        if (delta > 0)
        {
            double h;
            if (max == r) h = ((g - b) / delta) % 6.0;
            else if (max == g) h = (b - r) / delta + 2.0;
            else h = (r - g) / delta + 4.0;
            h *= 60.0;
            if (h < 0) h += 360.0;
            hue = h;
        }
        UpdateHex();
        Invalidate();
        if (raise) ColorChanged?.Invoke();
    }

    private void UpdateHex()
    {
        var c = Value;
        hexBox.Text = "#" + c.R.ToString("X2", CultureInfo.InvariantCulture) + c.G.ToString("X2", CultureInfo.InvariantCulture) + c.B.ToString("X2", CultureInfo.InvariantCulture);
    }

    private void OnHexCommitted()
    {
        string text = hexBox.Text.Trim().TrimStart('#');
        if (text.Length == 6 && int.TryParse(text, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int rgb))
        {
            var c = Color.FromArgb((rgb >> 16) & 0xFF, (rgb >> 8) & 0xFF, rgb & 0xFF);
            if (c.ToArgb() != Value.ToArgb())
            {
                SetValue(c, true);
                return;
            }
        }
        UpdateHex();
    }

    private void Changed()
    {
        UpdateHex();
        Invalidate();
        ColorChanged?.Invoke();
    }

    private void FromSv(Point p)
    {
        var sv = SvRect;
        sat = Math.Clamp((p.X - sv.X) / (double)Math.Max(1, sv.Width), 0.0, 1.0);
        val = 1.0 - Math.Clamp((p.Y - sv.Y) / (double)Math.Max(1, sv.Height), 0.0, 1.0);
        Changed();
    }

    private void FromHue(Point p)
    {
        var hr = HueRect;
        hue = Math.Clamp((p.X - hr.X) / (double)Math.Max(1, hr.Width), 0.0, 1.0) * 359.99;
        Changed();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left) return;
        var hitHue = Rectangle.Inflate(HueRect, 0, Px(4));
        if (SvRect.Contains(e.Location))
        {
            dragSv = true;
            FromSv(e.Location);
        }
        else if (hitHue.Contains(e.Location))
        {
            dragHue = true;
            FromHue(e.Location);
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (dragSv) FromSv(e.Location);
        else if (dragHue) FromHue(e.Location);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        dragSv = false;
        dragHue = false;
    }

    private void EnsureSpectrum(Size size)
    {
        int key = (int)Math.Round(hue);
        if (spectrum != null && key == spectrumKey && size == spectrumSize) return;

        spectrum?.Dispose();
        int w = Math.Max(2, size.Width / 2);
        int h = Math.Max(2, size.Height / 2);
        var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        var data = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
        var buf = new byte[data.Stride * h];
        for (int y = 0; y < h; y++)
        {
            double v = 1.0 - y / (double)(h - 1);
            for (int x = 0; x < w; x++)
            {
                double s = x / (double)(w - 1);
                var c = Analyzer.FromHsv(key, s, v);
                int i = y * data.Stride + x * 4;
                buf[i] = c.B;
                buf[i + 1] = c.G;
                buf[i + 2] = c.R;
                buf[i + 3] = 255;
            }
        }
        Marshal.Copy(buf, 0, data.Scan0, buf.Length);
        bmp.UnlockBits(data);
        spectrum = bmp;
        spectrumKey = key;
        spectrumSize = size;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = Begin(e);
        FillRound(g, new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f), Px(8), BackColor, Theme.Border);

        var sv = SvRect;
        EnsureSpectrum(sv.Size);
        using (var path = Theme.Round(sv, Px(4)))
        {
            g.SetClip(path);
            g.InterpolationMode = InterpolationMode.HighQualityBilinear;
            g.DrawImage(spectrum!, sv);
            g.ResetClip();
            using var edge = new Pen(Color.FromArgb(70, 255, 255, 255));
            g.DrawPath(edge, path);
        }

        float tx = sv.X + (float)sat * sv.Width;
        float ty = sv.Y + (float)(1.0 - val) * sv.Height;
        float tr = Px(8);
        using (var dark = new Pen(Color.FromArgb(160, 0, 0, 0), Px(3)))
        using (var light = new Pen(Color.White, Math.Max(1.5f, Theme.Pxf(1.6))))
        {
            g.DrawEllipse(dark, tx - tr, ty - tr, tr * 2, tr * 2);
            g.DrawEllipse(light, tx - tr, ty - tr, tr * 2, tr * 2);
        }

        var hr = HueRect;
        var track = new RectangleF(hr.X, hr.Y + (hr.Height - Px(12)) / 2f, hr.Width, Px(12));
        using (var path = Theme.Round(track, Px(6)))
        using (var brush = new LinearGradientBrush(track, Color.Red, Color.Red, LinearGradientMode.Horizontal))
        {
            brush.InterpolationColors = new ColorBlend(7)
            {
                Positions = new[] { 0f, 1f / 6f, 2f / 6f, 3f / 6f, 4f / 6f, 5f / 6f, 1f },
                Colors = new[]
                {
                    Color.FromArgb(255, 0, 0), Color.FromArgb(255, 255, 0), Color.FromArgb(0, 255, 0),
                    Color.FromArgb(0, 255, 255), Color.FromArgb(0, 0, 255), Color.FromArgb(255, 0, 255), Color.FromArgb(255, 0, 0)
                }
            };
            g.FillPath(brush, path);
        }
        float hx = hr.X + (float)(hue / 360.0) * hr.Width;
        float hy = hr.Y + hr.Height / 2f;
        float hd = Px(10);
        using (var dark = new Pen(Color.FromArgb(160, 0, 0, 0), Px(3)))
        using (var light = new Pen(Color.White, Math.Max(1.5f, Theme.Pxf(1.6))))
        using (var fill = new SolidBrush(Analyzer.FromHsv(hue, 1, 1)))
        {
            g.FillEllipse(fill, hx - hd, hy - hd, hd * 2, hd * 2);
            g.DrawEllipse(dark, hx - hd, hy - hd, hd * 2, hd * 2);
            g.DrawEllipse(light, hx - hd, hy - hd, hd * 2, hd * 2);
        }

        var c = Value;
        var pv = PreviewRect;
        FillRound(g, pv, Px(4), c, Color.FromArgb(80, 255, 255, 255));
        Theme.Draw(g, "Hex", Theme.Small, Theme.Muted, new Rectangle(pv.X, pv.Bottom + Px(10), Px(120), Px(20)));
        Theme.Draw(g, $"R {c.R}    G {c.G}    B {c.B}", Theme.Small, Theme.Muted, new Rectangle(pv.X, pv.Bottom + Px(34) + hexBox.Height + Px(8), Px(220), Px(20)));
        DimIfDisabled(g);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) spectrum?.Dispose();
        base.Dispose(disposing);
    }
}
