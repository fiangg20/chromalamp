using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using Microsoft.Win32;

namespace Chromalamp;

internal static class Theme
{
    public static readonly float Scale = ComputeScale();

    public static readonly Color Bg = Color.FromArgb(32, 32, 32);
    public static readonly Color Rail = Color.FromArgb(32, 32, 32);
    public static readonly Color Card = Color.FromArgb(43, 43, 43);
    public static readonly Color Border = Color.FromArgb(39, 39, 39);
    public static readonly Color Field = Color.FromArgb(52, 52, 52);
    public static readonly Color FieldHover = Color.FromArgb(58, 58, 58);
    public static readonly Color FieldFocus = Color.FromArgb(30, 30, 30);
    public static readonly Color FieldBorder = Color.FromArgb(68, 68, 68);
    public static readonly Color Hover = Color.FromArgb(50, 50, 50);
    public static readonly Color Selected = Color.FromArgb(46, 46, 46);
    public static readonly Color Flyout = Color.FromArgb(44, 44, 44);
    public static readonly Color Fg = Color.FromArgb(255, 255, 255);
    public static readonly Color Muted = Color.FromArgb(206, 206, 206);
    public static readonly Color Dim = Color.FromArgb(152, 152, 152);
    public static readonly Color Disabled = Color.FromArgb(104, 104, 104);
    public static readonly Color InfoBg = Color.FromArgb(47, 47, 47);
    public static readonly Color SuccessBg = Color.FromArgb(57, 61, 27);
    public static readonly Color WarnBg = Color.FromArgb(67, 53, 25);
    public static readonly Color ErrorBg = Color.FromArgb(68, 39, 38);
    public static readonly Color Good = Color.FromArgb(108, 203, 95);
    public static readonly Color Warn = Color.FromArgb(252, 225, 0);
    public static readonly Color Bad = Color.FromArgb(255, 153, 164);
    public static readonly Color Accent = ReadAccent();
    public static readonly Color AccentText = Mix(Accent, Color.White, 0.2);
    public static readonly Color OnAccent = Luminance(Accent) > 0.45 ? Color.Black : Color.White;

    public static readonly string BodyFamily = PickFamily();
    public static readonly Font Body = new(BodyFamily, 10.5f);
    public static readonly Font Small = new(BodyFamily, 9f);
    public static readonly Font Semi = new("Segoe UI Semibold", 10.5f);
    public static readonly Font H2 = new("Segoe UI Semibold", 15f);
    public static readonly Font H1 = new("Segoe UI Semibold", 21f);
    public static readonly Font Mono = new("Consolas", 9.5f);
    public static readonly Font? Icons = MakeIconFont();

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

    private static Font? MakeIconFont()
    {
        try
        {
            foreach (var family in FontFamily.Families)
            {
                if (family.Name == "Segoe Fluent Icons") return new Font(family.Name, 12f);
            }
            foreach (var family in FontFamily.Families)
            {
                if (family.Name == "Segoe MDL2 Assets") return new Font(family.Name, 12f);
            }
        }
        catch
        {
        }
        return null;
    }

    private static string PickFamily()
    {
        try
        {
            foreach (var family in FontFamily.Families)
            {
                if (family.Name == "Segoe UI Variable Text") return family.Name;
            }
        }
        catch
        {
        }
        return "Segoe UI";
    }

    private static Color ReadAccent()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\DWM");
            if (key?.GetValue("AccentColor") is int value)
            {
                var raw = Color.FromArgb(value & 0xFF, (value >> 8) & 0xFF, (value >> 16) & 0xFF);
                return Mix(raw, Color.White, 0.3);
            }
        }
        catch
        {
        }
        return Color.FromArgb(96, 205, 255);
    }

    public static double Luminance(Color c)
    {
        return (0.2126 * c.R + 0.7152 * c.G + 0.0722 * c.B) / 255.0;
    }

    public static int Px(double value)
    {
        return (int)Math.Round(value * Scale);
    }

    public static float Pxf(double value)
    {
        return (float)(value * Scale);
    }

    public static Color Mix(Color a, Color b, double t)
    {
        t = Math.Clamp(t, 0.0, 1.0);
        return Color.FromArgb(
            (int)Math.Round(a.R + (b.R - a.R) * t),
            (int)Math.Round(a.G + (b.G - a.G) * t),
            (int)Math.Round(a.B + (b.B - a.B) * t));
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
        menu.BackColor = Flyout;
        menu.ForeColor = Fg;
        menu.Font = Body;
        if (menu is ToolStripDropDownMenu dropDown) dropDown.ShowImageMargin = false;
    }
}

internal sealed class DarkColors : ProfessionalColorTable
{
    public override Color ToolStripDropDownBackground => Theme.Flyout;
    public override Color ImageMarginGradientBegin => Theme.Flyout;
    public override Color ImageMarginGradientMiddle => Theme.Flyout;
    public override Color ImageMarginGradientEnd => Theme.Flyout;
    public override Color MenuBorder => Theme.FieldBorder;
    public override Color MenuItemBorder => Theme.FieldHover;
    public override Color MenuItemSelected => Theme.FieldHover;
    public override Color MenuItemSelectedGradientBegin => Theme.FieldHover;
    public override Color MenuItemSelectedGradientEnd => Theme.FieldHover;
    public override Color MenuItemPressedGradientBegin => Theme.FieldHover;
    public override Color MenuItemPressedGradientEnd => Theme.FieldHover;
    public override Color SeparatorDark => Theme.FieldBorder;
    public override Color SeparatorLight => Theme.FieldBorder;
}

internal sealed class DarkRenderer : ToolStripProfessionalRenderer
{
    public DarkRenderer() : base(new DarkColors())
    {
        RoundedEdges = false;
    }

    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
    {
        e.TextColor = e.Item.Enabled ? Theme.Fg : Theme.Disabled;
        base.OnRenderItemText(e);
    }

    protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
    {
        e.ArrowColor = Theme.Fg;
        base.OnRenderArrow(e);
    }
}
