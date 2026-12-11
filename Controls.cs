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

    public Card()
    {
        BackColor = Theme.Card;
    }

    public int Pad => Px(20);

    public int HeaderHeight
    {
        get
        {
            if (string.IsNullOrEmpty(Title)) return Pad;
            int h = Pad + Px(24);
            if (!string.IsNullOrEmpty(Subtitle)) h += Px(20);
            return h + Px(10);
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
        int gap = Px(6);
        int width = Math.Max(Px(40), Width - Pad * 2);
        int shown = 0;
        foreach (var row in rows)
        {
            if (!row.Control.Visible) continue;
            int h = Px(row.Design);
            row.Control.SetBounds(Pad, y, width, h);
            y += h + gap;
            shown++;
        }
        int total = shown == 0 ? HeaderHeight + Pad : y - gap + Pad;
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
        using (var path = Theme.Round(new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f), Px(14)))
        {
            using var fill = new SolidBrush(BackColor);
            using var border = new Pen(Theme.Border);
            g.FillPath(fill, path);
            g.DrawPath(border, path);
        }

        if (!string.IsNullOrEmpty(Title))
        {
            Theme.Draw(g, Title, Theme.H2, Theme.Fg, new Rectangle(Pad, Pad, Width - Pad * 2, Px(24)));
            if (!string.IsNullOrEmpty(Subtitle))
            {
                Theme.Draw(g, Subtitle, Theme.Small, Theme.Muted, new Rectangle(Pad, Pad + Px(24), Width - Pad * 2, Px(20)));
            }
        }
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
            inner.SetBounds(0, Height - Px(26), Width, Px(24));
        }
        else
        {
            inner.Location = new Point(Width - inner.Width, (Height - inner.Height) / 2);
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
        if (Stacked)
        {
            Theme.Draw(g, Title, Theme.Semi, Theme.Fg, new Rectangle(0, 0, Math.Max(Px(40), Width - Px(130)), Px(22)));
            Theme.Draw(g, ValueText, Theme.Semi, Theme.AccentText, new Rectangle(Width - Px(120), 0, Px(120), Px(22)), TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
            Theme.Draw(g, Desc, Theme.Small, Theme.Muted, new Rectangle(0, Px(21), Width, Px(18)));
            return;
        }

        int innerWidth = inner != null ? inner.Width + Px(16) : 0;
        int textWidth = Math.Max(Px(40), Width - innerWidth);
        if (string.IsNullOrEmpty(Desc))
        {
            Theme.Draw(g, Title, Theme.Semi, Theme.Fg, new Rectangle(0, 0, textWidth, Height));
            return;
        }
        int top = (Height - Px(40)) / 2;
        Theme.Draw(g, Title, Theme.Semi, Theme.Fg, new Rectangle(0, top, textWidth, Px(22)));
        Theme.Draw(g, Desc, Theme.Small, Theme.Muted, new Rectangle(0, top + Px(21), textWidth, Px(18)));
    }
}

internal sealed class ToggleSwitch : AnimControl
{
    private bool isChecked;

    public event Action? CheckedChanged;

    public ToggleSwitch()
    {
        Size = new Size(Px(46), Px(26));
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
        var rect = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
        using (var path = Theme.Round(rect, rect.Height / 2f))
        using (var fill = new SolidBrush(Theme.Mix(Color.FromArgb(52, 57, 72), Theme.Accent, Level)))
        {
            g.FillPath(fill, path);
        }
        float d = Height - Px(8);
        float x = Px(4) + (Width - d - Px(8)) * (float)Level;
        using var thumb = new SolidBrush(Theme.Mix(Color.FromArgb(170, 176, 192), Color.White, Level));
        g.FillEllipse(thumb, x, (Height - d) / 2f, d, d);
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

    private float Inset => Px(9);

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
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = Begin(e);
        float cy = Height / 2f;
        float th = Px(6);
        var track = new RectangleF(Inset, cy - th / 2f, Width - 2 * Inset, th);
        using (var path = Theme.Round(track, th / 2f))
        using (var brush = new SolidBrush(Color.FromArgb(46, 51, 66)))
        {
            g.FillPath(brush, path);
        }

        float x = ThumbX();
        var fillRect = new RectangleF(Inset, cy - th / 2f, Math.Max(th, x - Inset), th);
        using (var path = Theme.Round(fillRect, th / 2f))
        using (var brush = new LinearGradientBrush(fillRect, Theme.Accent, Theme.AccentText, LinearGradientMode.Horizontal))
        {
            g.FillPath(brush, path);
        }

        float r = Px(8) + Px(1.5) * (float)Level;
        float halo = r + Px(4);
        using (var haloBrush = new SolidBrush(Color.FromArgb((int)(70 * Level), Theme.Accent)))
        {
            g.FillEllipse(haloBrush, x - halo, cy - halo, halo * 2, halo * 2);
        }
        using var thumb = new SolidBrush(Color.White);
        g.FillEllipse(thumb, x - r, cy - r, r * 2, r * 2);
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
        Height = Px(36);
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
        return TextRenderer.MeasureText(items[i], Theme.Body).Width + Px(26);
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
        using (var path = Theme.Round(new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f), Height / 2f))
        using (var fill = new SolidBrush(Theme.Field))
        using (var border = new Pen(Theme.Border))
        {
            g.FillPath(fill, path);
            g.DrawPath(border, path);
        }

        int pos = Px(4);
        for (int i = 0; i < items.Length; i++)
        {
            int w = SegmentWidth(i);
            var seg = new Rectangle(pos, Px(4), w, Height - Px(8));
            if (i == selected)
            {
                using var path = Theme.Round(seg, seg.Height / 2f);
                using var fill = new SolidBrush(Theme.Accent);
                g.FillPath(fill, path);
            }
            Color text = i == selected ? Color.White : (i == hover ? Theme.Fg : Theme.Muted);
            Theme.Draw(g, items[i], Theme.Body, text, seg, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            pos += w;
        }
    }
}

internal sealed class SelectBox : BufferedControl
{
    private string[] items = Array.Empty<string>();
    private int selected;

    public event Action? SelectedChanged;

    public SelectBox()
    {
        Cursor = Cursors.Hand;
        Size = new Size(Px(250), Px(36));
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

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (e.Button != MouseButtons.Left || items.Length == 0) return;

        var menu = Theme.MakeMenu();
        for (int i = 0; i < items.Length; i++)
        {
            int index = i;
            var item = new ToolStripMenuItem(items[i]);
            if (i == selected) item.Font = new Font(Theme.Body, FontStyle.Bold);
            item.Click += (s, a) => SelectedIndex = index;
            menu.Items.Add(item);
        }
        menu.MinimumSize = new Size(Width, 0);
        menu.Closed += (s, a) => BeginInvoke(new Action(menu.Dispose));
        menu.Show(this, new Point(0, Height + Px(4)));
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = Begin(e);
        using (var path = Theme.Round(new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f), Px(10)))
        using (var fill = new SolidBrush(Theme.Field))
        using (var border = new Pen(Theme.Border))
        {
            g.FillPath(fill, path);
            g.DrawPath(border, path);
        }

        string text = selected >= 0 && selected < items.Length ? items[selected] : "";
        Theme.Draw(g, text, Theme.Body, Theme.Fg, new Rectangle(Px(14), 0, Width - Px(44), Height));

        float cx = Width - Px(20);
        float cy = Height / 2f;
        using var pen = new Pen(Theme.Muted, Px(1.6)) { StartCap = LineCap.Round, EndCap = LineCap.Round };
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
        Size = new Size(Px(200), Px(36));
        box.BorderStyle = BorderStyle.None;
        box.BackColor = Theme.Field;
        box.ForeColor = Theme.Fg;
        box.Font = Theme.Body;
        box.MaxLength = 64;
        box.Enter += (s, e) => Invalidate();
        box.Leave += (s, e) =>
        {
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
        box.SetBounds(Px(12), (Height - h) / 2, Math.Max(10, Width - Px(24)), h);
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        LayoutBox();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = Begin(e);
        using var path = Theme.Round(new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f), Px(10));
        using var fill = new SolidBrush(Theme.Field);
        using var border = new Pen(box.Focused ? Theme.Accent : Theme.Border);
        g.FillPath(fill, path);
        g.DrawPath(border, path);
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
        Size = new Size(Px(190), Px(36));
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
        using (var path = Theme.Round(new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f), Px(10)))
        using (var fill = new SolidBrush(Theme.Field))
        using (var border = new Pen(Focused ? Theme.Accent : Theme.Border))
        {
            g.FillPath(fill, path);
            g.DrawPath(border, path);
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
        Theme.Draw(g, text, Theme.Body, color, new Rectangle(Px(14), 0, Width - Px(28), Height));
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
        Height = Px(38);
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
        Color border;
        Color text;
        switch (Kind)
        {
            case ButtonKind.Primary:
                fill = Theme.Mix(Theme.Accent, Color.White, 0.14 * Level);
                border = fill;
                text = Color.White;
                break;
            case ButtonKind.Danger:
                fill = Theme.Mix(Color.FromArgb(54, 28, 34), Color.FromArgb(82, 34, 44), Level);
                border = Color.FromArgb(96, 44, 54);
                text = Theme.Bad;
                break;
            default:
                fill = Theme.Mix(Color.FromArgb(30, 34, 45), Theme.Hover, Level);
                border = Theme.Border;
                text = Theme.Fg;
                break;
        }
        if (!Enabled)
        {
            fill = Theme.Field;
            border = Theme.Border;
            text = Theme.Dim;
        }

        using (var path = Theme.Round(new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f), Height / 2f))
        using (var brush = new SolidBrush(fill))
        using (var pen = new Pen(border))
        {
            g.FillPath(brush, path);
            g.DrawPath(pen, path);
        }
        Theme.Draw(g, Label, Theme.Semi, text, new Rectangle(0, 0, Width, Height), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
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
        int pad = Theme.Px(28);
        int gap = Theme.Px(16);
        int y = pad;
        int offset = AutoScrollPosition.Y;
        int width = Math.Max(Theme.Px(320), ClientSize.Width - pad * 2);
        foreach (var c in items)
        {
            if (!c.Visible) continue;
            c.SetBounds(pad, y + offset, width, c.Height);
            y += c.Height + gap;
        }
        AutoScrollMinSize = new Size(0, y + pad - gap);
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
