using TouchpadTablet.Input;

namespace TouchpadTablet.Core;

/// <summary>
/// Yazı alanının üst sınırı: alan, touchpad'in gerçek boyutunun (MaxAreaScale katı) kadar olabilir.
/// </summary>
public static class AreaLimits
{
    /// <summary>
    /// Touchpad boyutuna uygulanan çarpan. 1.0 = tam touchpad boyutu (birebir ölçek),
    /// 1.2 = touchpad'den %20 daha büyük alan seçilebilir.
    /// </summary>
    public static double MaxAreaScale { get; set; } = 1.2;

    /// <summary>İzin verilen en büyük alan boyutu (mm). Touchpad boyutu bilinmiyorsa null.</summary>
    public static (double W, double H)? GetMaxSizeMm(TouchpadInfo? pad)
    {
        if (pad is null || !pad.HasPhysicalSize) return null;
        return (pad.WidthMm * MaxAreaScale, pad.HeightMm * MaxAreaScale);
    }

    /// <summary>Alanın ekran oranı olarak izin verilen en büyük genişlik ve yüksekliği.</summary>
    public static (double W, double H) GetMaxFractions(TouchpadInfo? pad)
    {
        var maxMm = GetMaxSizeMm(pad);
        if (maxMm is null) return (1, 1);

        var (screenW, screenH) = ScreenInfo.GetPrimaryPhysicalSizeMm();
        if (screenW <= 0 || screenH <= 0) return (1, 1);

        return (Math.Min(1, maxMm.Value.W / screenW), Math.Min(1, maxMm.Value.H / screenH));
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