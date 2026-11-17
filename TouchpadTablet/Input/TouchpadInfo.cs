namespace TouchpadTablet.Input;

/// <summary>Bir Precision Touchpad'in cihazdan okunan özellikleri.</summary>
public sealed class TouchpadInfo
{
    /// <summary>HID preparsed verisinin işaretçisi (uygulama boyunca saklanır).</summary>
    internal IntPtr Preparsed;

    /// <summary>1. parmağın link collection numarası.</summary>
    internal ushort LinkCollection;

    public int XMin { get; internal set; }
    public int XMax { get; internal set; }
    public int YMin { get; internal set; }
    public int YMax { get; internal set; }

    /// <summary>Touchpad'in fiziksel genişliği (mm). Okunamadıysa 0.</summary>
    public double WidthMm { get; internal set; }

    /// <summary>Touchpad'in fiziksel yüksekliği (mm). Okunamadıysa 0.</summary>
    public double HeightMm { get; internal set; }

    public bool Valid { get; internal set; }

    public bool HasPhysicalSize => WidthMm > 0 && HeightMm > 0;
}
