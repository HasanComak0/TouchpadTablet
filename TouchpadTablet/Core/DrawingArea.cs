namespace TouchpadTablet.Core;

/// <summary>Ekranda yazı yazılacak alan. Tüm değerler ekranın oranıdır (0-1).</summary>
public readonly record struct DrawingArea(double X, double Y, double Width, double Height)
{
    public static DrawingArea Default => new(0.10, 0.25, 0.40, 0.40);

    public bool IsValid =>
        Width > 0.02 && Height > 0.02 && X >= 0 && Y >= 0 &&
        X + Width <= 1.001 && Y + Height <= 1.001;
}
