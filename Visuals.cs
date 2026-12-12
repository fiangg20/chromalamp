using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Chromalamp;

internal sealed class NavItem : AnimControl
{
    private bool selected;

    public string Label { get; set; } = "";
    public string Glyph { get; set; } = "";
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
        if (Theme.Icons != null && Glyph.Length > 0)
        {
            Theme.Draw(g, Glyph, Theme.Icons, Theme.Fg, new Rectangle(Px(12), 0, Px(24), Height), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
        else
        {
            DrawIcon(g, IconKind, new RectangleF(Px(14), (Height - size) / 2f, size, size), Theme.Fg);
        }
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

internal sealed class PaletteRow : BufferedControl
{
    public double[] Weights { get; set; } = new double[Analyzer.Buckets];
    public Color[] Colors { get; set; } = new Color[Analyzer.Buckets];
    public int Dominant { get; set; } = -1;
    public bool Empty { get; set; } = true;

    public PaletteRow()
    {
        BackColor = Theme.Card;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = Begin(e);
        FillRound(g, new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f), Px(8), BackColor, Theme.Border);

        int n = Analyzer.Buckets;
        int areaX = (int)(Width * 0.38);
        int areaW = Width - areaX - Px(16);
        int gap = Px(4);
        int size = Math.Clamp((areaW - gap * (n - 1)) / n, Px(10), Px(28));
        int total = size * n + gap * (n - 1);
        int startX = Width - Px(16) - total;
        int top = (Height - Px(40)) / 2;

        string desc = Empty ? "Appears while syncing" : (Dominant >= 0 ? "The outlined hue drives the lamp" : "No dominant hue, using the average");
        Theme.Draw(g, "Palette", Theme.Body, Theme.Fg, new Rectangle(Px(16), top, Math.Max(Px(40), startX - Px(32)), Px(22)));
        Theme.Draw(g, desc, Theme.Small, Theme.Muted, new Rectangle(Px(16), top + Px(21), Math.Max(Px(40), startX - Px(32)), Px(18)));

        double max = 0;
        foreach (double w in Weights) max = Math.Max(max, w);

        for (int i = 0; i < n; i++)
        {
            var rect = new RectangleF(startX + i * (size + gap), (Height - size) / 2f, size, size);
            double frac = max > 0 ? Weights[i] / max : 0.0;
            Color baseColor = i < Colors.Length ? Colors[i] : Theme.Dim;
            int alpha = Empty || frac <= 0 ? 40 : (int)(70 + 185 * frac);
            FillRound(g, rect, Px(4), Color.FromArgb(alpha, baseColor), null);

            if (i == Dominant && !Empty)
            {
                var ring = RectangleF.Inflate(rect, Px(3), Px(3));
                using var path = Theme.Round(ring, Px(6));
                using var pen = new Pen(Theme.Fg, Math.Max(1.5f, Theme.Pxf(1.5)));
                g.DrawPath(pen, path);
            }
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
