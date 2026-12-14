namespace TouchpadTablet.Ink;

public enum StrokeKind
{
    Freehand, // serbest çizgi
    Line,     // düz çizgi (başlangıç - bitiş)
    Erase,    // silgi
    Clear     // her şeyi temizle (geri alınabilir)
}

/// <summary>Tek bir çizim hareketi (parmak bastığından kaldırdığına kadar).</summary>
public sealed class Stroke
{
    public StrokeKind Kind { get; init; }
    public Color Color { get; init; }
    public float Width { get; init; }

    /// <summary>Marker (yarı saydam fosforlu kalem) mi? Altındaki yazı görünür kalır.</summary>
    public bool Marker { get; init; }
    public List<PointF> Points { get; } = new();
}