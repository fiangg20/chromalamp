using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Chromalamp;

internal static class Theme
{
    public static readonly float Scale = ComputeScale();

    public static readonly Color Bg = Color.FromArgb(13, 14, 19);
    public static readonly Color Rail = Color.FromArgb(17, 19, 25);
    public static readonly Color Card = Color.FromArgb(23, 26, 34);
    public static readonly Color Field = Color.FromArgb(15, 17, 23);
    public static readonly Color Border = Color.FromArgb(38, 42, 54);
    public static readonly Color Hover = Color.FromArgb(34, 38, 50);
    public static readonly Color Fg = Color.FromArgb(236, 238, 244);
    public static readonly Color Muted = Color.FromArgb(140, 146, 164);
    public static readonly Color Dim = Color.FromArgb(92, 98, 116);
    public static readonly Color Accent = Color.FromArgb(124, 92, 255);
    public static readonly Color AccentText = Color.FromArgb(176, 158, 255);
    public static readonly Color Good = Color.FromArgb(74, 222, 128);
    public static readonly Color Warn = Color.FromArgb(250, 204, 21);
    public static readonly Color Bad = Color.FromArgb(248, 113, 113);

    public static readonly Font Body = new("Segoe UI", 9.5f);
    public static readonly Font Small = new("Segoe UI", 8.5f);
    public static readonly Font Semi = new("Segoe UI Semibold", 10f);
    public static readonly Font H2 = new("Segoe UI Semibold", 11.5f);
    public static readonly Font H1 = new("Segoe UI Semibold", 19f);
    public static readonly Font Huge = new("Segoe UI Semibold", 24f);
    public static readonly Font Mono = new("Consolas", 9f);

    private static float ComputeScale()
    {
        try
        {
            uint dpi = Native.GetDpiForSystem();
            if (dpi >= 96) return dpi / 96f;
        }
        catch
        {
        }
        return 1f;
    }

    public static int Px(double value)
    {
        return (int)Math.Round(value * Scale);
    }

    public static Color Mix(Color a, Color b, double t)
    {
        t = Math.Clamp(t, 0.0, 1.0);
        return Color.FromArgb(
            (int)Math.Round(a.R + (b.R - a.R) * t),
            (int)Math.Round(a.G + (b.G - a.G) * t),
            (int)Math.Round(a.B + (b.B - a.B) * t));
    }

    public static Color Lerp(Color a, Color b, double t)
    {
        return Mix(a, b, t);
    }

    public static GraphicsPath Round(RectangleF rect, float radius)
    {
        var path = new GraphicsPath();
        float d = Math.Min(radius * 2f, Math.Min(rect.Width, rect.Height));
        if (d <= 0.5f)
        {
            path.AddRectangle(rect);
            return path;
        }
        path.AddArc(rect.X, rect.Y, d, d, 180, 90);
        path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
        path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
        path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    public static void Draw(Graphics g, string text, Font font, Color color, Rectangle bounds, TextFormatFlags flags = TextFormatFlags.Left | TextFormatFlags.VerticalCenter)
    {
        if (string.IsNullOrEmpty(text) || bounds.Width <= 0 || bounds.Height <= 0) return;
        TextRenderer.DrawText(g, text, font, bounds, color, flags | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
    }

    public static ContextMenuStrip MakeMenu()
    {
        var menu = new ContextMenuStrip();
        StyleMenu(menu);
        return menu;
    }

    public static void StyleMenu(ToolStripDropDown menu)
    {
        menu.Renderer = new DarkRenderer();
        menu.BackColor = Card;
        menu.ForeColor = Fg;
        menu.Font = Body;
        if (menu is ToolStripDropDownMenu dropDown) dropDown.ShowImageMargin = false;
    }
}

internal sealed class DarkColors : ProfessionalColorTable
{
    public override Color ToolStripDropDownBackground => Theme.Card;
    public override Color ImageMarginGradientBegin => Theme.Card;
    public override Color ImageMarginGradientMiddle => Theme.Card;
    public override Color ImageMarginGradientEnd => Theme.Card;
    public override Color MenuBorder => Theme.Border;
    public override Color MenuItemBorder => Theme.Hover;
    public override Color MenuItemSelected => Theme.Hover;
    public override Color MenuItemSelectedGradientBegin => Theme.Hover;
    public override Color MenuItemSelectedGradientEnd => Theme.Hover;
    public override Color MenuItemPressedGradientBegin => Theme.Hover;
    public override Color MenuItemPressedGradientEnd => Theme.Hover;
    public override Color SeparatorDark => Theme.Border;
    public override Color SeparatorLight => Theme.Border;
}

internal sealed class DarkRenderer : ToolStripProfessionalRenderer
{
    public DarkRenderer() : base(new DarkColors())
    {
        RoundedEdges = false;
    }

    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
    {
        e.TextColor = e.Item.Enabled ? Theme.Fg : Theme.Dim;
        base.OnRenderItemText(e);
    }

    protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
    {
        e.ArrowColor = Theme.Fg;
        base.OnRenderArrow(e);
    }
}
