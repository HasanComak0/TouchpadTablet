using static TouchpadTablet.Native.NativeMethods;

namespace TouchpadTablet.Core;

/// <summary>Birincil ekranın fiziksel boyutunu (mm) verir.</summary>
public static class ScreenInfo
{
    public static (double WidthMm, double HeightMm) GetPrimaryPhysicalSizeMm()
    {
        IntPtr dc = GetDC(IntPtr.Zero);
        try
        {
            // Windows, monitörün EDID bilgisinden fiziksel boyutu bildirir
            int wmm = GetDeviceCaps(dc, HORZSIZE);
            int hmm = GetDeviceCaps(dc, VERTSIZE);
            if (wmm > 0 && hmm > 0) return (wmm, hmm);

            // Olmazsa DPI üzerinden tahmin et
            var bounds = Screen.PrimaryScreen!.Bounds;
            int dpiX = GetDeviceCaps(dc, LOGPIXELSX);
            int dpiY = GetDeviceCaps(dc, LOGPIXELSY);
            if (dpiX <= 0) dpiX = 96;
            if (dpiY <= 0) dpiY = 96;
            return (bounds.Width / (double)dpiX * 25.4, bounds.Height / (double)dpiY * 25.4);
        }
        finally
        {
            ReleaseDC(IntPtr.Zero, dc);
        }
    }
}
