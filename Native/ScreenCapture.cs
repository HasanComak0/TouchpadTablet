using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace TouchpadTablet.Native;

/// <summary>
/// Ekran görüntüsü alır. Şeffaf (layered) çizim katmanımızı da yakalamak için CAPTUREBLT bayrağı gerekir;
/// GDI+ CopyFromScreen bu bayrağı SourceCopy ile birlikte kabul etmediğinden BitBlt doğrudan çağrılır.
/// </summary>
internal static class ScreenCapture
{
    const int SRCCOPY = 0x00CC0020;
    const int CAPTUREBLT = 0x40000000;

    [DllImport("user32.dll")]
    static extern IntPtr GetDC(IntPtr hWnd);

    [DllImport("user32.dll")]
    static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);

    [DllImport("gdi32.dll")]
    static extern IntPtr CreateCompatibleDC(IntPtr hdc);

    [DllImport("gdi32.dll")]
    static extern IntPtr CreateCompatibleBitmap(IntPtr hdc, int cx, int cy);

    [DllImport("gdi32.dll")]
    static extern IntPtr SelectObject(IntPtr hdc, IntPtr h);

    [DllImport("gdi32.dll")]
    static extern bool BitBlt(IntPtr hdcDest, int x, int y, int cx, int cy, IntPtr hdcSrc, int x1, int y1, int rop);

    [DllImport("gdi32.dll")]
    static extern bool DeleteObject(IntPtr ho);

    [DllImport("gdi32.dll")]
    static extern bool DeleteDC(IntPtr hdc);

    /// <summary>Verilen ekran bölgesini (örn. birincil ekran) opak bir bitmap olarak yakalar.</summary>
    public static Bitmap Capture(Rectangle bounds)
    {
        IntPtr screenDc = GetDC(IntPtr.Zero);
        IntPtr memDc = IntPtr.Zero, hBitmap = IntPtr.Zero, oldObject = IntPtr.Zero;
        try
        {
            memDc = CreateCompatibleDC(screenDc);
            hBitmap = CreateCompatibleBitmap(screenDc, bounds.Width, bounds.Height);
            if (memDc == IntPtr.Zero || hBitmap == IntPtr.Zero)
                throw new InvalidOperationException("Ekran yakalama belleği ayrılamadı.");

            oldObject = SelectObject(memDc, hBitmap);
            if (!BitBlt(memDc, 0, 0, bounds.Width, bounds.Height, screenDc, bounds.X, bounds.Y, SRCCOPY | CAPTUREBLT))
                throw new InvalidOperationException("Ekran yakalanamadı (BitBlt başarısız).");

            SelectObject(memDc, oldObject);
            oldObject = IntPtr.Zero;

            using var raw = Bitmap.FromHbitmap(hBitmap);
            // PNG tamamen opak olsun diye 24 bit RGB'ye çevir
            return raw.Clone(new Rectangle(Point.Empty, raw.Size), PixelFormat.Format24bppRgb);
        }
        finally
        {
            if (oldObject != IntPtr.Zero) SelectObject(memDc, oldObject);
            if (hBitmap != IntPtr.Zero) DeleteObject(hBitmap);
            if (memDc != IntPtr.Zero) DeleteDC(memDc);
            ReleaseDC(IntPtr.Zero, screenDc);
        }
    }
}
