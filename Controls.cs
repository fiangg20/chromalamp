using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Chromalamp;

internal class BufferedControl : Control
{
    public BufferedControl()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        SetStyle(ControlStyles.Selectable, false);
    }

    protected Color ParentBack => Parent?.BackColor ?? Theme.Bg;

    protected static int Px(double value) => Theme.Px(value);

    protected Graphics Begin(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.Clear(ParentBack);
        return g;
    }

    protected void FillRound(Graphics g, RectangleF rect, float radius, Color fill, Color? border)
    {
        using var path = Theme.Round(rect, radius);
        using var brush = new SolidBrush(fill);
        g.FillPath(brush, path);
        if (border.HasValue)
        {
            using var pen = new Pen(border.Value);
            g.DrawPath(pen, path);
        }
    }
}

internal class AnimControl : BufferedControl
{
    private readonly System.Windows.Forms.Timer timer = new() { Interval = 15 };
    private double target;

    protected double Level { get; private set; }

    public AnimControl()
    {
        timer.Tick += (s, e) =>
        {
            double d = target - Level;
            if (Math.Abs(d) < 0.02)
            {
                Level = target;
                timer.Stop();
            }
            else
            {
                Level += d * 0.3;
            }
            Invalidate();
        };
    }

    protected void AnimateTo(double value)
    {
        target = value;
        if (!timer.Enabled) timer.Start();
    }

    protected void JumpTo(double value)
    {
        timer.Stop();
        target = value;
        Level = value;
        Invalidate();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) timer.Dispose();
        base.Dispose(disposing);
    }
}

internal class Card : BufferedControl
{
    private readonly List<(Control Control, int Design)> rows = new();
    private bool laying;

    public string Title { get; set; } = "";
    public string Subtitle { get; set; } = "";
    public bool AutoHeight { get; set; } = true;
    public bool Grouped { get; set; }

    public Card()
    {
        BackColor = Theme.Card;
    }

    public int Pad => Px(20);

    private int PadX => Grouped ? 0 : Pad;

    public int HeaderHeight
    {
        get
        {
            if (string.IsNullOrEmpty(Title)) return Grouped ? 0 : Pad;
            int h = (Grouped ? 0 : Pad) + Px(24);
            if (!string.IsNullOrEmpty(Subtitle)) h += Px(18);
            return h + (Grouped ? Px(8) : Px(10));
        }
    }

    public T Add<T>(T control, int designHeight) where T : Control
    {
        rows.Add((control, designHeight));
        Controls.Add(control);
        Relayout();
        return control;
    }

    public void SetRowHeight(Control control, int designHeight)
    {
        for (int i = 0; i < rows.Count; i++)
        {
            if (rows[i].Control == control) rows[i] = (control, designHeight);
        }
        Relayout();
    }

    public void Relayout()
    {
        if (laying || !AutoHeight || rows.Count == 0) return;
        laying = true;
        int y = HeaderHeight;
        int gap = Grouped ? Px(3) : Px(6);
        int width = Math.Max(Px(40), Width - PadX * 2);
        int shown = 0;
        foreach (var row in rows)
        {
            if (!row.Control.Visible) continue;
            int h = Px(row.Design);
            row.Control.SetBounds(PadX, y, width, h);
            y += h + gap;
            shown++;
        }
        int bottom = Grouped ? 0 : Pad;
        int total = shown == 0 ? HeaderHeight + bottom : y - gap + bottom;
        if (Height != total) Height = total;
        laying = false;
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        Relayout();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = Begin(e);
        if (!Grouped)
        {
            FillRound(g, new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f), Px(8), BackColor, Theme.Border);
        }

        if (!string.IsNullOrEmpty(Title))
        {
            int top = Grouped ? 0 : Pad;
            Theme.Draw(g, Title, Theme.Semi, Theme.Fg, new Rectangle(PadX, top, Width - PadX * 2, Px(24)));
            if (!string.IsNullOrEmpty(Subtitle))
            {
                Theme.Draw(g, Subtitle, Theme.Small, Theme.Dim, new Rectangle(PadX, top + Px(24), Width - PadX * 2, Px(18)));
            }
        }
    }
}

internal sealed class PageHeader : BufferedControl
{
    public string Title { get; set; } = "";

    public PageHeader()
    {
        BackColor = Theme.Bg;
        Height = Px(52);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = Begin(e);
        Theme.Draw(g, Title, Theme.H1, Theme.Fg, new Rectangle(0, 0, Width, Height));
    }
}

internal sealed class SettingRow : BufferedControl
{
    private Control? inner;

    public string Title { get; set; } = "";
    public string Desc { get; set; } = "";
    public string ValueText { get; set; } = "";
    public bool Stacked { get; set; }

    public SettingRow()
    {
        BackColor = Theme.Card;
    }

    public Control? Inner
    {
        get => inner;
        set
        {
            inner = value;
            if (value != null)
            {
                Controls.Add(value);
                PlaceInner();
            }
        }
    }

    private void PlaceInner()
    {
        if (inner == null) return;
        if (Stacked)
        {
            inner.SetBounds(Px(16), Height - Px(34), Math.Max(Px(20), Width - Px(32)), Px(24));
        }
        else
        {
            inner.Location = new Point(Width - inner.Width - Px(16), (Height - inner.Height) / 2);
        }
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        PlaceInner();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = Begin(e);
        FillRound(g, new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f), Px(8), BackColor, Theme.Border);

        int left = Px(16);
        if (Stacked)
        {
            Theme.Draw(g, Title, Theme.Body, Theme.Fg, new Rectangle(left, Px(10), Math.Max(Px(40), Width - Px(150)), Px(22)));
            Theme.Draw(g, ValueText, Theme.Semi, Theme.AccentText, new Rectangle(Width - Px(136), Px(10), Px(120), Px(22)), TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
            Theme.Draw(g, Desc, Theme.Small, Theme.Muted, new Rectangle(left, Px(32), Width - Px(32), Px(18)));
            return;
        }

        int innerWidth = inner != null ? inner.Width + Px(32) : Px(16);
        int textWidth = Math.Max(Px(40), Width - left - innerWidth);
        if (string.IsNullOrEmpty(Desc))
        {
            Theme.Draw(g, Title, Theme.Body, Theme.Fg, new Rectangle(left, 0, textWidth, Height));
            return;
        }
        int top = (Height - Px(40)) / 2;
        Theme.Draw(g, Title, Theme.Body, Theme.Fg, new Rectangle(left, top, textWidth, Px(22)));
        Theme.Draw(g, Desc, Theme.Small, Theme.Muted, new Rectangle(left, top + Px(21), textWidth, Px(18)));
    }
}

internal sealed class ToggleSwitch : AnimControl
{
    private bool isChecked;

    public event Action? CheckedChanged;

    public ToggleSwitch()
    {
        Size = new Size(Px(88), Px(32));
        Cursor = Cursors.Hand;
    }

    public bool Checked
    {
        get => isChecked;
        set
        {
            if (isChecked == value) return;
            isChecked = value;
            AnimateTo(value ? 1 : 0);
            CheckedChanged?.Invoke();
        }
    }

    public void SetSilently(bool value)
    {
        isChecked = value;
        JumpTo(value ? 1 : 0);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (e.Button == MouseButtons.Left && ClientRectangle.Contains(e.Location)) Checked = !Checked;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = Begin(e);
        int sw = Px(40);
        int sh = Px(20);
        float sx = Width - sw;
        float sy = (Height - sh) / 2f;
        var track = new RectangleF(sx + 0.5f, sy + 0.5f, sw - 1f, sh - 1f);

        using (var path = Theme.Round(track, track.Height / 2f))
        {
            using var fill = new SolidBrush(Theme.Mix(ParentBack, Theme.Accent, Level));
            g.FillPath(fill, path);
            using var pen = new Pen(Color.FromArgb((int)(255 * (1 - Level)), 160, 160, 160));
            g.DrawPath(pen, path);
        }

        float d = Px(12);
        float x = sx + Px(4) + (sw - Px(8) - d) * (float)Level;
        using (var knob = new SolidBrush(Theme.Mix(Color.FromArgb(207, 207, 207), Theme.OnAccent, Level)))
        {
            g.FillEllipse(knob, x, sy + (sh - d) / 2f, d, d);
        }

        Theme.Draw(g, isChecked ? "On" : "Off", Theme.Body, Theme.Fg, new Rectangle(0, 0, Width - sw - Px(12), Height), TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
    }
}

internal sealed class SliderBar : AnimControl
{
    private double current;
    private bool dragging;

    public double Minimum { get; set; }
    public double Maximum { get; set; } = 100;
    public double Step { get; set; } = 1;
    public double Value => current;

    public event Action? ValueChanged;

    public SliderBar()
    {
        Cursor = Cursors.Hand;
        Height = Px(24);
    }

    private float Inset => Px(11);

    public void SetValue(double value, bool raise)
    {
        double clamped = Math.Clamp(value, Minimum, Maximum);
        bool changed = Math.Abs(clamped - current) > 1e-9;
        current = clamped;
        Invalidate();
        if (changed && raise) ValueChanged?.Invoke();
    }

    private float ThumbX()
    {
        double t = Maximum > Minimum ? (current - Minimum) / (Maximum - Minimum) : 0.0;
        return Inset + (float)t * (Width - 2 * Inset);
    }

    private void SetFromX(int x)
    {
        double t = Math.Clamp((x - (double)Inset) / Math.Max(1.0, Width - 2.0 * Inset), 0.0, 1.0);
        double v = Minimum + t * (Maximum - Minimum);
        if (Step > 0) v = Math.Round(v / Step) * Step;
        SetValue(Math.Round(v, 6), true);
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        base.OnMouseEnter(e);
        AnimateTo(1);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        if (!dragging) AnimateTo(0);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left) return;
        dragging = true;
        SetFromX(e.X);
        Invalidate();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (dragging) SetFromX(e.X);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        dragging = false;
        if (!ClientRectangle.Contains(e.Location)) AnimateTo(0);
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = Begin(e);
        float cy = Height / 2f;
        float th = Px(4);
        var track = new RectangleF(Inset, cy - th / 2f, Width - 2 * Inset, th);
        FillRound(g, track, th / 2f, Color.FromArgb(118, 118, 118), null);

        float x = ThumbX();
        var fillRect = new RectangleF(Inset, cy - th / 2f, Math.Max(th, x - Inset), th);
        FillRound(g, fillRect, th / 2f, Theme.Accent, null);

        float outer = Px(10);
        float inner = dragging ? Px(5) : Px(6) + Px(1) * (float)Level;
        using (var thumb = new SolidBrush(Color.FromArgb(69, 69, 69)))
        using (var ring = new Pen(Color.FromArgb(90, 90, 90)))
        {
            g.FillEllipse(thumb, x - outer, cy - outer, outer * 2, outer * 2);
            g.DrawEllipse(ring, x - outer, cy - outer, outer * 2, outer * 2);
        }
        using var dot = new SolidBrush(Theme.Accent);
        g.FillEllipse(dot, x - inner, cy - inner, inner * 2, inner * 2);
    }
}

internal sealed class SegmentedControl : BufferedControl
{
    private string[] items = Array.Empty<string>();
    private int selected;
    private int hover = -1;

    public event Action? SelectedChanged;

    public SegmentedControl()
    {
        Cursor = Cursors.Hand;
        Height = Px(32);
    }

    public string[] Items
    {
        get => items;
        set
        {
            items = value;
            Width = MeasureAll();
            Invalidate();
        }
    }

    public int SelectedIndex
    {
        get => selected;
        set
        {
            if (value == selected) return;
            selected = value;
            Invalidate();
            SelectedChanged?.Invoke();
        }
    }

    public void SetSelectedSilently(int value)
    {
        selected = value;
        Invalidate();
    }

    private int SegmentWidth(int i)
    {
        return TextRenderer.MeasureText(items[i], Theme.Body).Width + Px(28);
    }

    private int MeasureAll()
    {
        int w = Px(8);
        for (int i = 0; i < items.Length; i++) w += SegmentWidth(i);
        return w;
    }

    private int HitTest(int x)
    {
        int pos = Px(4);
        for (int i = 0; i < items.Length; i++)
        {
            int w = SegmentWidth(i);
            if (x >= pos && x < pos + w) return i;
            pos += w;
        }
        return -1;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        int h = HitTest(e.X);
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
        int h = HitTest(e.X);
        if (h >= 0) SelectedIndex = h;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = Begin(e);
        FillRound(g, new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f), Px(4), Theme.Field, Theme.FieldBorder);

        int pos = Px(4);
        for (int i = 0; i < items.Length; i++)
        {
            int w = SegmentWidth(i);
            var seg = new Rectangle(pos, Px(3), w, Height - Px(6));
            if (i == selected)
            {
                FillRound(g, seg, Px(3), Color.FromArgb(74, 74, 74), null);
                var pill = new RectangleF(seg.X + (seg.Width - Px(16)) / 2f, seg.Bottom - Px(4), Px(16), Px(3));
                FillRound(g, pill, Px(1.5), Theme.Accent, null);
            }
            else if (i == hover)
            {
                FillRound(g, seg, Px(3), Theme.FieldHover, null);
            }
            Color text = i == selected || i == hover ? Theme.Fg : Theme.Muted;
            Theme.Draw(g, items[i], Theme.Body, text, new Rectangle(seg.X, seg.Y, seg.Width, seg.Height - Px(2)), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            pos += w;
        }
    }
}

internal sealed class SelectBox : BufferedControl
{
    private string[] items = Array.Empty<string>();
    private int selected;
    private bool hovering;

    public event Action? SelectedChanged;

    public SelectBox()
    {
        Cursor = Cursors.Hand;
        Size = new Size(Px(250), Px(32));
    }

    public string[] Items
    {
        get => items;
        set
        {
            items = value;
            Invalidate();
        }
    }

    public int SelectedIndex
    {
        get => selected;
        set
        {
            if (value == selected) return;
            selected = value;
            Invalidate();
            SelectedChanged?.Invoke();
        }
    }

    public void SetSelectedSilently(int value)
    {
        selected = value;
        Invalidate();
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        base.OnMouseEnter(e);
        hovering = true;
        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        hovering = false;
        Invalidate();
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (e.Button != MouseButtons.Left || items.Length == 0) return;

        var menu = Theme.MakeMenu();
        for (int i = 0; i < items.Length; i++)
        {
            int index = i;
            var item = new ToolStripMenuItem(items[i]);
            if (i == selected) item.Font = new Font(Theme.Semi, FontStyle.Regular);
            item.Click += (s, a) => SelectedIndex = index;
            menu.Items.Add(item);
        }
        menu.MinimumSize = new Size(Width, 0);
        menu.Closed += (s, a) => BeginInvoke(new Action(menu.Dispose));
        menu.Show(this, new Point(0, Height + Px(2)));
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = Begin(e);
        FillRound(g, new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f), Px(4), hovering ? Theme.FieldHover : Theme.Field, Theme.FieldBorder);

        string text = selected >= 0 && selected < items.Length ? items[selected] : "";
        Theme.Draw(g, text, Theme.Body, Theme.Fg, new Rectangle(Px(12), 0, Width - Px(40), Height));

        float cx = Width - Px(18);
        float cy = Height / 2f;
        using var pen = new Pen(Theme.Muted, Math.Max(1.2f, Theme.Pxf(1.3))) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
        g.DrawLines(pen, new[] { new PointF(cx - Px(4), cy - Px(2)), new PointF(cx, cy + Px(2)), new PointF(cx + Px(4), cy - Px(2)) });
    }
}

internal sealed class InputBox : BufferedControl
{
    private readonly TextBox box = new();

    public event Action? Committed;

    public bool DigitsOnly { get; set; }

    public InputBox()
    {
        Size = new Size(Px(200), Px(32));
        box.BorderStyle = BorderStyle.None;
        box.BackColor = Theme.Field;
        box.ForeColor = Theme.Fg;
        box.Font = Theme.Body;
        box.MaxLength = 64;
        box.Enter += (s, e) =>
        {
            box.BackColor = Theme.FieldFocus;
            Invalidate();
        };
        box.Leave += (s, e) =>
        {
            box.BackColor = Theme.Field;
            Invalidate();
            Committed?.Invoke();
        };
        box.KeyDown += (s, e) =>
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                Committed?.Invoke();
            }
        };
        box.KeyPress += (s, e) =>
        {
            if (DigitsOnly && !char.IsControl(e.KeyChar) && !char.IsDigit(e.KeyChar)) e.Handled = true;
        };
        Controls.Add(box);
        LayoutBox();
    }

    public override string Text
    {
        get => box.Text;
        set => box.Text = value;
    }

    private void LayoutBox()
    {
        int h = box.PreferredHeight;
        box.SetBounds(Px(10), (Height - h) / 2, Math.Max(10, Width - Px(20)), h);
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        LayoutBox();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = Begin(e);
        bool focused = box.Focused;
        FillRound(g, new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f), Px(4), focused ? Theme.FieldFocus : Theme.Field, Theme.FieldBorder);
        using var line = new Pen(focused ? Theme.Accent : Color.FromArgb(140, 140, 140), focused ? Px(2) : 1f);
        g.DrawLine(line, Px(4), Height - (focused ? 1.5f : 1f), Width - Px(4), Height - (focused ? 1.5f : 1f));
    }
}

internal sealed class HotkeyBox : BufferedControl
{
    private string current = "";

    public event Action? ValueChanged;

    public HotkeyBox()
    {
        SetStyle(ControlStyles.Selectable, true);
        TabStop = true;
        Cursor = Cursors.Hand;
        Size = new Size(Px(190), Px(32));
    }

    public string Value
    {
        get => current;
        set
        {
            current = value ?? "";
            Invalidate();
        }
    }

    protected override bool IsInputKey(Keys keyData) => true;

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        Focus();
    }

    protected override void OnGotFocus(EventArgs e)
    {
        base.OnGotFocus(e);
        Invalidate();
    }

    protected override void OnLostFocus(EventArgs e)
    {
        base.OnLostFocus(e);
        Invalidate();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        e.SuppressKeyPress = true;
        e.Handled = true;

        Keys key = e.KeyCode;
        if (key == Keys.Escape)
        {
            var form = FindForm();
            if (form != null) form.ActiveControl = null;
            return;
        }
        if (key == Keys.Back || key == Keys.Delete)
        {
            current = "";
            Invalidate();
            ValueChanged?.Invoke();
            return;
        }
        if (HotkeyText.IsModifierKey(key)) return;

        string text = HotkeyText.Format(e.Modifiers, key);
        if (!HotkeyText.TryParse(text, out _, out _)) return;
        current = text;
        Invalidate();
        ValueChanged?.Invoke();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = Begin(e);
        FillRound(g, new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f), Px(4), Focused ? Theme.FieldFocus : Theme.Field, Theme.FieldBorder);
        using (var line = new Pen(Focused ? Theme.Accent : Color.FromArgb(140, 140, 140), Focused ? Px(2) : 1f))
        {
            g.DrawLine(line, Px(4), Height - (Focused ? 1.5f : 1f), Width - Px(4), Height - (Focused ? 1.5f : 1f));
        }

        string text;
        Color color;
        if (Focused)
        {
            text = current.Length > 0 ? current : "Press a shortcut";
            color = current.Length > 0 ? Theme.Fg : Theme.Muted;
        }
        else
        {
            text = current.Length > 0 ? current : "Not set";
            color = current.Length > 0 ? Theme.Fg : Theme.Dim;
        }
        Theme.Draw(g, text, Theme.Body, color, new Rectangle(Px(12), 0, Width - Px(24), Height));
    }
}

internal enum ButtonKind
{
    Primary,
    Secondary,
    Danger
}

internal sealed class PillButton : AnimControl
{
    public string Label { get; set; } = "";
    public ButtonKind Kind { get; set; } = ButtonKind.Secondary;

    public PillButton()
    {
        Cursor = Cursors.Hand;
        Height = Px(32);
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        base.OnMouseEnter(e);
        AnimateTo(1);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        AnimateTo(0);
    }

    protected override void OnEnabledChanged(EventArgs e)
    {
        base.OnEnabledChanged(e);
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = Begin(e);
        Color fill;
        Color? border;
        Color text;
        if (Kind == ButtonKind.Primary)
        {
            fill = Theme.Mix(Theme.Accent, Theme.Bg, 0.12 * Level);
            border = null;
            text = Theme.OnAccent;
        }
        else
        {
            fill = Theme.Mix(Theme.Field, Theme.FieldHover, Level);
            border = Theme.FieldBorder;
            text = Kind == ButtonKind.Danger ? Theme.Bad : Theme.Fg;
        }
        if (!Enabled)
        {
            fill = Theme.Card;
            border = Theme.Border;
            text = Theme.Disabled;
        }

        FillRound(g, new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f), Px(4), fill, border);
        Theme.Draw(g, Label, Theme.Body, text, new Rectangle(0, 0, Width, Height), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
    }
}

internal sealed class ScrollPage : Panel
{
    private readonly List<Control> items = new();
    private bool busy;

    public ScrollPage()
    {
        DoubleBuffered = true;
        AutoScroll = true;
        BackColor = Theme.Bg;
    }

    public T Add<T>(T control) where T : Control
    {
        items.Add(control);
        Controls.Add(control);
        control.SizeChanged += (s, e) => Relayout();
        Relayout();
        return control;
    }

    public void Relayout()
    {
        if (busy) return;
        busy = true;
        int padX = Theme.Px(36);
        int padTop = Theme.Px(20);
        int gap = Theme.Px(20);
        int y = padTop;
        int offset = AutoScrollPosition.Y;
        int width = Math.Clamp(ClientSize.Width - padX * 2, Theme.Px(320), Theme.Px(1100));
        foreach (var c in items)
        {
            if (!c.Visible) continue;
            int gapAfter = c is PageHeader ? Theme.Px(4) : gap;
            c.SetBounds(padX, y + offset, width, c.Height);
            y += c.Height + gapAfter;
        }
        AutoScrollMinSize = new Size(0, y + Theme.Px(12));
        busy = false;
    }

    protected override void OnResize(EventArgs eventargs)
    {
        base.OnResize(eventargs);
        Relayout();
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
}
