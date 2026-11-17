using TouchpadTablet.Core;

namespace TouchpadTablet.UI;

/// <summary>
/// Seçilen yazı alanının kenarlarını gösteren çerçeve. Tıklamalar çerçevenin içinden ve
/// üzerinden geçer, odak almaz. Tablet modu açıkken yeşil, kapalıyken turuncu görünür.
/// </summary>
public sealed class AreaBorderForm : Form
{
    const int Thickness = 4;
    static readonly Color KeyColor = Color.FromArgb(255, 0, 255);

    Color _color = Color.Orange;

    public AreaBorderForm()
    {
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        TopMost = true;
        BackColor = KeyColor;
        TransparencyKey = KeyColor; // iç kısım şeffaf
        DoubleBuffered = true;
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= 0x00000080;  // WS_EX_TOOLWINDOW (Alt+Tab'da görünmez)
            cp.ExStyle |= 0x08000000;  // WS_EX_NOACTIVATE
            cp.ExStyle |= 0x00080000;  // WS_EX_LAYERED
            cp.ExStyle |= 0x00000020;  // WS_EX_TRANSPARENT (tıklamalar içinden geçer)
            return cp;
        }
    }

    /// <summary>Çerçeveyi alanın hemen dışına yerleştirir, böylece alanın içi kaplanmaz.</summary>
    public void SetArea(DrawingArea area)
    {
        var screen = Screen.PrimaryScreen!.Bounds;
        var r = new Rectangle(
            screen.X + (int)Math.Round(area.X * screen.Width),
            screen.Y + (int)Math.Round(area.Y * screen.Height),
            (int)Math.Round(area.Width * screen.Width),
            (int)Math.Round(area.Height * screen.Height));
        r.Inflate(Thickness, Thickness);
        Bounds = r;
        Invalidate();
    }

    public void SetActive(bool tabletEnabled)
    {
        _color = tabletEnabled ? Color.LimeGreen : Color.Orange;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        using var pen = new Pen(_color, Thickness);
        e.Graphics.DrawRectangle(pen, Thickness / 2, Thickness / 2, Width - Thickness, Height - Thickness);
    }
}
