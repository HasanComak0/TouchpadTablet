using System.Drawing.Drawing2D;

namespace TouchpadTablet.UI;

/// <summary>Arayüzün renkleri, yazı tipleri ve ortak çizim yardımcıları.</summary>
internal static class Theme
{
    public const int BarHeight = 52;

    public static readonly Color Bar = Color.FromArgb(22, 24, 29);
    public static readonly Color Btn = Color.FromArgb(36, 41, 51);
    public static readonly Color BtnHover = Color.FromArgb(46, 52, 65);
    public static readonly Color Border = Color.FromArgb(58, 65, 80);
    public static readonly Color Text = Color.FromArgb(238, 241, 245);
    public static readonly Color Muted = Color.FromArgb(163, 172, 187);
    public static readonly Color Accent = Color.FromArgb(245, 197, 66);
    public static readonly Color Green = Color.FromArgb(125, 220, 138);
    public static readonly Color Danger = Color.FromArgb(255, 125, 125);
    public static readonly Color Line = Color.FromArgb(42, 47, 58);

    public static readonly Font UiFont = new("Segoe UI", 9f);
    public static readonly Font UiBold = new("Segoe UI", 9f, FontStyle.Bold);
    public static readonly Font UiSmall = new("Segoe UI", 8f, FontStyle.Bold);
    public static readonly Font UiMono = new("Consolas", 8.5f, FontStyle.Bold);

    public static GraphicsPath RoundRect(RectangleF r, float radius)
    {
        float d = radius * 2;
        var p = new GraphicsPath();
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }
}
