using TouchpadTablet.Input;

namespace TouchpadTablet.Core;

/// <summary>
/// Yazı alanının boyutu ve sınırı. Alan boyutu, touchpad'in gerçek boyutuna göre ölçülür:
/// 1.0 = touchpad kadar, 1.4 = touchpad'den %40 büyük. Ayarlardaki "Çizim alanı genişliği"
/// hem seçilebilecek en büyük alanı hem de seçili alanın boyutunu belirler.
/// </summary>
public static class AreaLimits
{
    /// <summary>
    /// Alan ölçeği (1.0 = touchpad boyutu). Seçilebilecek en büyük alanı belirler
    /// ve seçili alanın boyutuyla senkron tutulur.
    /// </summary>
    public static double MaxAreaScale { get; set; } = 1.2;

    /// <summary>İzin verilen en büyük alan boyutu (mm). Touchpad boyutu bilinmiyorsa null.</summary>
    public static (double W, double H)? GetMaxSizeMm(TouchpadInfo? pad)
    {
        if (pad is null || !pad.HasPhysicalSize) return null;
        return (pad.WidthMm * MaxAreaScale, pad.HeightMm * MaxAreaScale);
    }

    /// <summary>Verilen ölçekteki alanın ekran oranı olarak genişlik ve yüksekliği (ekranı geçemez).</summary>
    public static (double W, double H) GetFractions(TouchpadInfo? pad, double scale)
    {
        if (pad is null || !pad.HasPhysicalSize) return (1, 1);

        var (screenW, screenH) = ScreenInfo.GetPrimaryPhysicalSizeMm();
        if (screenW <= 0 || screenH <= 0) return (1, 1);

        return (Math.Min(1, pad.WidthMm * scale / screenW), Math.Min(1, pad.HeightMm * scale / screenH));
    }

    /// <summary>Alanın ekran oranı olarak izin verilen en büyük genişlik ve yüksekliği.</summary>
    public static (double W, double H) GetMaxFractions(TouchpadInfo? pad) => GetFractions(pad, MaxAreaScale);

    /// <summary>
    /// Bir alanın touchpad'e göre ölçeği (1.0 = touchpad kadar). Büyük olan kenar esas alınır.
    /// Touchpad boyutu bilinmiyorsa null.
    /// </summary>
    public static double? GetScaleOf(DrawingArea area, TouchpadInfo? pad)
    {
        if (pad is null || !pad.HasPhysicalSize) return null;
        var one = GetFractions(pad, 1.0);
        if (one.W <= 0 || one.H <= 0) return null;
        return Math.Max(area.Width / one.W, area.Height / one.H);
    }

    /// <summary>Alanı merkezi sabit kalacak şekilde büyütür/küçültür; ekrandan taşarsa içeri kaydırır.</summary>
    public static DrawingArea Rescale(DrawingArea area, double factor)
    {
        double cx = area.X + area.Width / 2, cy = area.Y + area.Height / 2;
        double w = Math.Min(1, area.Width * factor);
        double h = Math.Min(1, area.Height * factor);
        return new DrawingArea(Math.Clamp(cx - w / 2, 0, 1 - w), Math.Clamp(cy - h / 2, 0, 1 - h), w, h);
    }

    public static DrawingArea Clamp(DrawingArea a, (double W, double H) max)
    {
        double w = Math.Min(a.Width, max.W);
        double h = Math.Min(a.Height, max.H);
        double x = Math.Clamp(a.X, 0, 1 - w);
        double y = Math.Clamp(a.Y, 0, 1 - h);
        return new DrawingArea(x, y, w, h);
    }
}