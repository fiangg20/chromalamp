using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Chromalamp;

internal sealed class NavItem : AnimControl
{
    private bool selected;

    public string Label { get; set; } = "";
    public int IconKind { get; set; }

    public bool Selected
    {
        get => selected;
        set
        {
            selected = value;
            AnimateTo(value ? 1 : 0);
        }
    }

    public NavItem()
    {
        Cursor = Cursors.Hand;
        Height = Px(40);
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        base.OnMouseEnter(e);
        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = Begin(e);
        bool hovering = ClientRectangle.Contains(PointToClient(Cursor.Position));
        Color fill = selected ? Theme.Selected : (hovering ? Theme.Hover : ParentBack);
        FillRound(g, new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f), Px(4), fill, null);

        if (Level > 0.02)
        {
            float h = Px(16) * (float)Level;
            FillRound(g, new RectangleF(0, (Height - h) / 2f, Px(3), h), Px(1.5), Theme.Accent, null);
        }

        float size = Px(16);
        DrawIcon(g, IconKind, new RectangleF(Px(14), (Height - size) / 2f, size, size), Theme.Fg);
        Theme.Draw(g, Label, Theme.Body, Theme.Fg, new Rectangle(Px(42), 0, Width - Px(50), Height));
    }

    private static void DrawIcon(Graphics g, int kind, RectangleF r, Color color)
    {
        using var pen = new Pen(color, Math.Max(1.2f, Theme.Pxf(1.3))) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
        float s = r.Width;
        switch (kind)
        {
            case 0:
            {
                float gap = s * 0.14f;
                float q = (s - gap) / 2f;
                for (int i = 0; i < 4; i++)
                {
                    float x = r.X + (i % 2) * (q + gap);
                    float y = r.Y + (i / 2) * (q + gap);
                    using var path = Theme.Round(new RectangleF(x, y, q, q), s * 0.1f);
                    g.DrawPath(pen, path);
                }
                break;
            }
            case 1:
            {
                float[] ys = { 0.2f, 0.5f, 0.8f };
                float[] ks = { 0.3f, 0.7f, 0.45f };
                for (int i = 0; i < 3; i++)
                {
                    float y = r.Y + s * ys[i];
                    float kx = r.X + s * ks[i];
                    float kr = s * 0.12f;
                    g.DrawLine(pen, r.X, y, kx - kr, y);
                    g.DrawLine(pen, kx + kr, y, r.Right, y);
                    g.DrawEllipse(pen, kx - kr, y - kr, kr * 2, kr * 2);
                }
                break;
            }
            case 2:
            {
                var bulb = new RectangleF(r.X + s * 0.16f, r.Y, s * 0.68f, s * 0.68f);
                g.DrawEllipse(pen, bulb);
                g.DrawLine(pen, r.X + s * 0.36f, r.Y + s * 0.84f, r.X + s * 0.64f, r.Y + s * 0.84f);
                g.DrawLine(pen, r.X + s * 0.42f, r.Y + s * 0.98f, r.X + s * 0.58f, r.Y + s * 0.98f);
                break;
            }
            case 3:
            {
                var outer = new RectangleF(r.X + s * 0.18f, r.Y + s * 0.18f, s * 0.64f, s * 0.64f);
                g.DrawEllipse(pen, outer);
                float c = s * 0.1f;
                g.DrawEllipse(pen, r.X + s * 0.5f - c, r.Y + s * 0.5f - c, c * 2, c * 2);
                for (int i = 0; i < 8; i++)
                {
                    double a = i * Math.PI / 4;
                    float cx = r.X + s / 2f;
                    float cy = r.Y + s / 2f;
                    g.DrawLine(pen, cx + (float)Math.Cos(a) * s * 0.4f, cy + (float)Math.Sin(a) * s * 0.4f, cx + (float)Math.Cos(a) * s * 0.52f, cy + (float)Math.Sin(a) * s * 0.52f);
                }
                break;
            }
            default:
            {
                float[] ws = { 1f, 0.8f, 0.9f, 0.55f };
                for (int i = 0; i < 4; i++)
                {
                    float y = r.Y + s * (0.12f + i * 0.253f);
                    g.DrawLine(pen, r.X, y, r.X + s * ws[i], y);
                }
                break;
            }
        }
    }
}

internal sealed class RailHeader : BufferedControl
{
    public Icon? AppIcon { get; set; }

    public RailHeader()
    {
        BackColor = Theme.Rail;
        Height = Px(64);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = Begin(e);
        int size = Px(26);
        if (AppIcon != null)
        {
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.DrawIcon(AppIcon, new Rectangle(Px(18), (Height - size) / 2, size, size));
        }
        Theme.Draw(g, "Chromalamp", Theme.Semi, Theme.Fg, new Rectangle(Px(54), 0, Width - Px(62), Height));
    }
}

internal sealed class RailFooter : BufferedControl
{
    public bool Active { get; set; }
    public bool Online { get; set; }
    public string Ip { get; set; } = "";
    public string Hint { get; set; } = "";

    public RailFooter()
    {
        BackColor = Theme.Rail;
        Height = Px(86);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = Begin(e);
        FillRound(g, new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f), Px(8), Theme.Selected, Theme.Border);

        Color dot = !Online ? Theme.Bad : (Active ? Theme.Good : Theme.Warn);
        string state = !Online ? "Lamp not found" : (Active ? "Syncing" : "Paused");
        float d = Px(8);
        using (var brush = new SolidBrush(dot))
        {
            g.FillEllipse(brush, Px(14), Px(17), d, d);
        }
        Theme.Draw(g, state, Theme.Body, Theme.Fg, new Rectangle(Px(30), Px(10), Width - Px(40), Px(22)));
        Theme.Draw(g, Ip, Theme.Small, Theme.Muted, new Rectangle(Px(14), Px(34), Width - Px(28), Px(18)));
        Theme.Draw(g, Hint, Theme.Small, Theme.Dim, new Rectangle(Px(14), Px(54), Width - Px(28), Px(18)));
    }
}

internal sealed class HeroCard : Card
{
    public string Status { get; set; } = "";
    public string StatusSub { get; set; } = "";
    public Color StatusColor { get; set; } = Theme.Muted;
    public Color ScreenColor { get; set; } = Color.FromArgb(20, 22, 30);
    public Color LampColor { get; set; } = Color.FromArgb(20, 22, 30);
    public string ScreenDetail { get; set; } = "";
    public string LampDetail { get; set; } = "";
    public string ModeText { get; set; } = "";
    public int Dimming { get; set; }
    public bool Dark { get; set; }
    public bool Placeholder { get; set; }
    public List<Control> Buttons { get; } = new();

    public HeroCard()
    {
        AutoHeight = false;
        Height = Px(310);
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        int x = Width - Pad;
        for (int i = Buttons.Count - 1; i >= 0; i--)
        {
            var b = Buttons[i];
            x -= b.Width;
            b.Location = new Point(x, Px(22));
            x -= Px(8);
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = Begin(e);
        FillRound(g, new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f), Px(8), BackColor, Theme.Border);

        float dotSize = Px(10);
        using (var dot = new SolidBrush(StatusColor))
        {
            g.FillEllipse(dot, Pad, Px(34), dotSize, dotSize);
        }
        Theme.Draw(g, Status, Theme.H2, Theme.Fg, new Rectangle(Pad + Px(20), Px(20), Width / 2, Px(34)));
        Theme.Draw(g, StatusSub, Theme.Small, Theme.Muted, new Rectangle(Pad + Px(20), Px(54), Width - Pad * 2, Px(20)));

        int orb = Px(104);
        int cy = Px(100) + orb / 2 + Px(8);
        int leftX = (int)(Width * 0.22);
        int rightX = (int)(Width * 0.78);
        DrawOrb(g, leftX, cy, orb, ScreenColor, "Your screen", ScreenDetail);
        DrawOrb(g, rightX, cy, orb, LampColor, "Your lamp", LampDetail);

        int midLeft = leftX + orb / 2 + Px(26);
        int midRight = rightX - orb / 2 - Px(26);
        if (midRight - midLeft > Px(120))
        {
            using var linePen = new Pen(Color.FromArgb(90, 90, 90), Px(2)) { DashStyle = DashStyle.Dash, EndCap = LineCap.ArrowAnchor };
            g.DrawLine(linePen, midLeft, cy - Px(18), midRight, cy - Px(18));

            int w = midRight - midLeft;
            string modeText = Placeholder ? "Waiting" : ModeText;
            Theme.Draw(g, modeText, Theme.Semi, Theme.AccentText, new Rectangle(midLeft, cy - Px(10), w, Px(22)), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);

            var barRect = new RectangleF(midLeft + w * 0.15f, cy + Px(22), w * 0.7f, Px(4));
            FillRound(g, barRect, Px(2), Color.FromArgb(118, 118, 118), null);
            float fillW = Math.Max(Px(4), barRect.Width * Math.Clamp(Dimming, 0, 100) / 100f);
            FillRound(g, new RectangleF(barRect.X, barRect.Y, fillW, barRect.Height), Px(2), Theme.Accent, null);
            Theme.Draw(g, Placeholder ? "" : $"Brightness {Dimming}%", Theme.Small, Theme.Muted, new Rectangle(midLeft, cy + Px(32), w, Px(20)), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }

        if (Dark)
        {
            Theme.Draw(g, "Live preview is off in settings. The lamp keeps syncing.", Theme.Small, Theme.Dim, new Rectangle(Pad, Height - Px(32), Width - Pad * 2, Px(20)), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
    }

    private void DrawOrb(Graphics g, int cx, int cy, int diameter, Color color, string caption, string detail)
    {
        float glow = diameter * 1.7f;
        var glowRect = new RectangleF(cx - glow / 2f, cy - glow / 2f, glow, glow);
        using (var path = new GraphicsPath())
        {
            path.AddEllipse(glowRect);
            using var brush = new PathGradientBrush(path)
            {
                CenterColor = Color.FromArgb(Dark || Placeholder ? 24 : 90, color),
                SurroundColors = new[] { Color.FromArgb(0, color) }
            };
            g.FillPath(brush, path);
        }

        var rect = new RectangleF(cx - diameter / 2f, cy - diameter / 2f, diameter, diameter);
        using (var fill = new SolidBrush(color))
        {
            g.FillEllipse(fill, rect);
        }
        using (var ring = new Pen(Color.FromArgb(70, 255, 255, 255), Math.Max(1f, Theme.Pxf(1.2))))
        {
            g.DrawEllipse(ring, rect);
        }

        int textY = (int)rect.Bottom + Px(12);
        Theme.Draw(g, caption, Theme.Semi, Theme.Fg, new Rectangle(cx - Px(120), textY, Px(240), Px(22)), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        Theme.Draw(g, detail, Theme.Small, Theme.Muted, new Rectangle(cx - Px(130), textY + Px(22), Px(260), Px(20)), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
    }
}

internal sealed class PaletteStrip : BufferedControl
{
    public double[] Weights { get; set; } = new double[Analyzer.Buckets];
    public Color[] Colors { get; set; } = new Color[Analyzer.Buckets];
    public int Dominant { get; set; } = -1;
    public bool Empty { get; set; } = true;

    public PaletteStrip()
    {
        BackColor = Theme.Card;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = Begin(e);
        int n = Analyzer.Buckets;
        double max = 0;
        foreach (double w in Weights) max = Math.Max(max, w);

        float gap = Px(6);
        float barW = (Width - gap * (n - 1)) / n;
        float baseY = Height - Px(24);
        float topY = Px(6);

        for (int i = 0; i < n; i++)
        {
            float x = i * (barW + gap);
            double frac = max > 0 ? Weights[i] / max : 0.0;
            float h = Math.Max(Px(5), (float)frac * (baseY - topY));
            var rect = new RectangleF(x, baseY - h, barW, h);
            Color c = i < Colors.Length ? Colors[i] : Theme.Dim;
            Color fill = Empty || frac <= 0 ? Color.FromArgb(64, 64, 64) : c;
            FillRound(g, rect, Math.Min(barW / 2f, Px(4)), fill, null);

            if (i == Dominant && !Empty)
            {
                using var outline = new Pen(Color.White, Math.Max(1.2f, Theme.Pxf(1.5)));
                using var path = Theme.Round(new RectangleF(rect.X - 1.5f, rect.Y - 1.5f, rect.Width + 3f, rect.Height + 3f), Math.Min(barW / 2f, Px(5)));
                g.DrawPath(outline, path);
            }
        }

        string text = Empty ? "Palette appears while syncing" : (Dominant >= 0 ? "The highlighted hue drives the lamp" : "No dominant hue, using the average color");
        Theme.Draw(g, text, Theme.Small, Theme.Muted, new Rectangle(0, Height - Px(20), Width, Px(20)));
    }
}

internal sealed class HistoryStrip : BufferedControl
{
    private readonly Color[] samples = new Color[160];
    private int count;
    private int head;

    public HistoryStrip()
    {
        BackColor = Theme.Card;
    }

    public void Push(Color color)
    {
        samples[head] = color;
        head = (head + 1) % samples.Length;
        if (count < samples.Length) count++;
        Invalidate();
    }

    public void Reset()
    {
        count = 0;
        head = 0;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = Begin(e);
        var area = new RectangleF(0, 0, Width, Height - Px(2));
        using var clip = Theme.Round(area, Px(4));
        g.SetClip(clip);
        using (var back = new SolidBrush(Theme.FieldFocus))
        {
            g.FillRectangle(back, area);
        }

        if (count > 0)
        {
            float w = area.Width / samples.Length;
            for (int i = 0; i < count; i++)
            {
                int idx = (head - count + i + samples.Length * 2) % samples.Length;
                float x = area.Right - (count - i) * w;
                using var brush = new SolidBrush(samples[idx]);
                g.FillRectangle(brush, x, area.Y, w + 1f, area.Height);
            }
        }
        g.ResetClip();
        using var border = new Pen(Theme.FieldBorder);
        using var outline = Theme.Round(new RectangleF(0.5f, 0.5f, Width - 1f, Height - Px(2) - 1f), Px(4));
        g.DrawPath(border, outline);
    }
}

internal sealed class StatTiles : BufferedControl
{
    public string[] Labels { get; set; } = new[] { "Capture", "Sending", "Latency", "Mode" };
    public string[] Values { get; set; } = new[] { "-", "-", "-", "-" };

    public StatTiles()
    {
        Height = Px(84);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = Begin(e);
        int n = Labels.Length;
        int gap = Px(12);
        float w = (Width - gap * (n - 1)) / (float)n;
        for (int i = 0; i < n; i++)
        {
            var rect = new RectangleF(i * (w + gap) + 0.5f, 0.5f, w - 1f, Height - 1f);
            FillRound(g, rect, Px(8), Theme.Card, Theme.Border);
            var inner = new Rectangle((int)rect.X + Px(16), (int)rect.Y + Px(12), (int)rect.Width - Px(32), Px(20));
            Theme.Draw(g, Labels[i], Theme.Small, Theme.Muted, inner);
            Theme.Draw(g, Values[i], Theme.H2, Theme.Fg, new Rectangle(inner.X, inner.Y + Px(22), inner.Width, Px(32)));
        }
    }
}

internal sealed class InfoRows : BufferedControl
{
    public List<(string Key, string Value, Color Color)> Rows { get; } = new();

    public InfoRows()
    {
        BackColor = Theme.Card;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = Begin(e);
        FillRound(g, new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f), Px(8), Theme.Card, Theme.Border);
        int inset = Px(16);
        int area = Height - Px(16);
        int rowH = area / Math.Max(1, Rows.Count);
        for (int i = 0; i < Rows.Count; i++)
        {
            var row = Rows[i];
            int y = Px(8) + i * rowH;
            Theme.Draw(g, row.Key, Theme.Body, Theme.Muted, new Rectangle(inset, y, Width / 2 - inset, rowH));
            Theme.Draw(g, row.Value, Theme.Semi, row.Color, new Rectangle(Width / 2, y, Width / 2 - inset, rowH), TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
        }
    }
}

internal sealed class LampList : BufferedControl
{
    private int hover = -1;

    public List<DiscoveredLamp> Items { get; } = new();
    public string Current { get; set; } = "";

    public event Action<string>? Picked;

    public LampList()
    {
        BackColor = Theme.Bg;
        Cursor = Cursors.Hand;
    }

    private int RowHeight => Px(52);

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        int h = e.Y / RowHeight;
        if (h >= Items.Count) h = -1;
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
        int i = e.Y / RowHeight;
        if (e.Button == MouseButtons.Left && i >= 0 && i < Items.Count) Picked?.Invoke(Items[i].Ip);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = Begin(e);
        for (int i = 0; i < Items.Count; i++)
        {
            var rect = new RectangleF(0.5f, i * RowHeight + 0.5f, Width - 1f, RowHeight - Px(3) - 1f);
            bool isCurrent = Items[i].Ip == Current;
            FillRound(g, rect, Px(8), i == hover ? Theme.Hover : Theme.Card, isCurrent ? Theme.Accent : Theme.Border);
            int y = i * RowHeight;
            int h = RowHeight - Px(3);
            Theme.Draw(g, Items[i].Ip, Theme.Body, Theme.Fg, new Rectangle(Px(16), y, Width / 2, h));
            string right = isCurrent ? "In use" : (Items[i].Mac.Length > 0 ? Items[i].Mac : "Click to use");
            Theme.Draw(g, right, Theme.Small, isCurrent ? Theme.AccentText : Theme.Muted, new Rectangle(Width / 2, y, Width / 2 - Px(16), h), TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
        }
    }
}

internal sealed class LogList : ListBox
{
    public LogList()
    {
        DoubleBuffered = true;
        DrawMode = DrawMode.OwnerDrawFixed;
        BorderStyle = BorderStyle.None;
        BackColor = Theme.Card;
        ForeColor = Theme.Fg;
        ItemHeight = Theme.Px(28);
        IntegralHeight = false;
        SelectionMode = SelectionMode.None;
        Font = Theme.Mono;
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        try
        {
            Native.SetWindowTheme(Handle, "DarkMode_Explorer", null);
        }
        catch
        {
        }
    }

    protected override void OnDrawItem(DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= Items.Count) return;
        var g = e.Graphics;
        using (var back = new SolidBrush(Theme.Card))
        {
            g.FillRectangle(back, e.Bounds);
        }
        if (Items[e.Index] is not LogEntry entry) return;

        Color tag = entry.Level switch
        {
            LogLevel.Ok => Theme.Good,
            LogLevel.Warn => Theme.Warn,
            LogLevel.Error => Theme.Bad,
            _ => Theme.AccentText
        };
        string label = entry.Level switch
        {
            LogLevel.Ok => "OK",
            LogLevel.Warn => "WARN",
            LogLevel.Error => "FAIL",
            _ => "INFO"
        };

        var b = e.Bounds;
        Theme.Draw(g, entry.Time.ToString("HH:mm:ss"), Theme.Mono, Theme.Dim, new Rectangle(b.X + Theme.Px(16), b.Y, Theme.Px(72), b.Height));
        Theme.Draw(g, label, Theme.Mono, tag, new Rectangle(b.X + Theme.Px(94), b.Y, Theme.Px(50), b.Height));
        Theme.Draw(g, entry.Message, Theme.Mono, Theme.Fg, new Rectangle(b.X + Theme.Px(150), b.Y, b.Width - Theme.Px(166), b.Height));
    }
}
