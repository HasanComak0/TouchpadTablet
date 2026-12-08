using System.Diagnostics;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using TouchpadTablet.Ink;
using static TouchpadTablet.Native.GdiNative;

namespace TouchpadTablet.UI;

/// <summary>
/// Tüm ekranı kaplayan, piksel başına şeffaf, tıklamaları alttaki pencereye geçiren çizim katmanı.
/// Sadece değişen dikdörtgen yeniden çizilir ve Windows'a yalnızca o bölge bildirilir.
/// </summary>
public sealed class DrawingOverlayForm : Form
{
    const int MinPresentIntervalMs = 8; // en fazla ~120 güncelleme/sn

    readonly DrawingCanvas _canvas;
    readonly System.Windows.Forms.Timer _timer = new() { Interval = 8 };
    readonly Stopwatch _clock = Stopwatch.StartNew();
    long _lastPresentMs = -1000;

    IntPtr _memDc, _hBitmap, _oldObject;
    Bitmap _view = null!;
    Graphics _g = null!;

    // UpdateLayeredWindowIndirect için kalıcı yapılar (her karede yeniden oluşturulmasın)
    IntPtr _pPos, _pSize, _pSrc, _pBlend, _pDirty;

    public DrawingOverlayForm(DrawingCanvas canvas)
    {
        _canvas = canvas;

        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        TopMost = true;
        Bounds = new Rectangle(Screen.PrimaryScreen!.Bounds.Location, canvas.Size);

        CreateSurface();

        _canvas.Changed += OnCanvasChanged;
        _timer.Tick += (_, _) => Present(); // geride kalan değişiklikleri yakalar
        _timer.Start();
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= 0x00000080;  // WS_EX_TOOLWINDOW
            cp.ExStyle |= 0x08000000;  // WS_EX_NOACTIVATE
            cp.ExStyle |= 0x00080000;  // WS_EX_LAYERED
            cp.ExStyle |= 0x00000020;  // WS_EX_TRANSPARENT (tıklamalar alttan geçer)
            return cp;
        }
    }

    public void ShowOverlay()
    {
        if (!Visible) Show();
        Present(full: true);
    }

    void OnCanvasChanged()
    {
        if (!Visible) return;
        // Çok sık değilse hemen göster; değilse zamanlayıcı birazdan gösterir
        if (_clock.ElapsedMilliseconds - _lastPresentMs >= MinPresentIntervalMs)
            Present();
    }

    /// <summary>Bellekte bir DIB oluşturur; Bitmap ve Graphics doğrudan bu belleğe çizer (kopyalama yok).</summary>
    void CreateSurface()
    {
        int w = _canvas.Size.Width, h = _canvas.Size.Height;

        var bmi = new BITMAPINFO
        {
            bmiHeader = new BITMAPINFOHEADER
            {
                biSize = (uint)Marshal.SizeOf<BITMAPINFOHEADER>(),
                biWidth = w,
                biHeight = -h,      // üstten alta
                biPlanes = 1,
                biBitCount = 32,
                biCompression = 0   // BI_RGB
            }
        };

        IntPtr screenDc = GetDC(IntPtr.Zero);
        try
        {
            _memDc = CreateCompatibleDC(screenDc);
            _hBitmap = CreateDIBSection(screenDc, ref bmi, 0, out IntPtr bits, IntPtr.Zero, 0);
            if (_hBitmap == IntPtr.Zero || bits == IntPtr.Zero)
                throw new InvalidOperationException("Çizim yüzeyi oluşturulamadı.");

            _oldObject = SelectObject(_memDc, _hBitmap);
            _view = new Bitmap(w, h, w * 4, PixelFormat.Format32bppPArgb, bits);
            _g = Graphics.FromImage(_view);
        }
        finally
        {
            ReleaseDC(IntPtr.Zero, screenDc);
        }

        // Değişmeyen yapıları bir kez hazırla
        _pPos = Marshal.AllocHGlobal(Marshal.SizeOf<POINT>());
        Marshal.StructureToPtr(new POINT { X = Left, Y = Top }, _pPos, false);

        _pSize = Marshal.AllocHGlobal(Marshal.SizeOf<SIZE>());
        Marshal.StructureToPtr(new SIZE { cx = w, cy = h }, _pSize, false);

        _pSrc = Marshal.AllocHGlobal(Marshal.SizeOf<POINT>());
        Marshal.StructureToPtr(new POINT(), _pSrc, false);

        _pBlend = Marshal.AllocHGlobal(Marshal.SizeOf<BLENDFUNCTION>());
        Marshal.StructureToPtr(new BLENDFUNCTION
        {
            BlendOp = AC_SRC_OVER,
            BlendFlags = 0,
            SourceConstantAlpha = 255,
            AlphaFormat = AC_SRC_ALPHA
        }, _pBlend, false);

        _pDirty = Marshal.AllocHGlobal(Marshal.SizeOf<RECT>());
    }

    /// <summary>Değişen bölgeyi yeniden çizer ve ekrana yansıtır.</summary>
    void Present(bool full = false)
    {
        if (!IsHandleCreated || !Visible) return;

        if (full) _canvas.InvalidateAll();
        var dirty = _canvas.TakeDirty();
        if (dirty.IsEmpty) return;

        _canvas.PaintRegion(_g, _view, dirty);

        Marshal.WriteInt32(_pDirty, 0, dirty.Left);
        Marshal.WriteInt32(_pDirty, 4, dirty.Top);
        Marshal.WriteInt32(_pDirty, 8, dirty.Right);
        Marshal.WriteInt32(_pDirty, 12, dirty.Bottom);

        var info = new UPDATELAYEREDWINDOWINFO
        {
            cbSize = (uint)Marshal.SizeOf<UPDATELAYEREDWINDOWINFO>(),
            hdcDst = IntPtr.Zero,
            pptDst = _pPos,
            psize = _pSize,
            hdcSrc = _memDc,
            pptSrc = _pSrc,
            crKey = 0,
            pblend = _pBlend,
            dwFlags = ULW_ALPHA,
            prcDirty = _pDirty
        };

        if (!UpdateLayeredWindowIndirect(Handle, ref info))
        {
            // Yedek yol: tüm yüzeyi güncelle
            IntPtr screenDc = GetDC(IntPtr.Zero);
            try
            {
                var dst = new POINT { X = Left, Y = Top };
                var size = new SIZE { cx = _canvas.Size.Width, cy = _canvas.Size.Height };
                var src = new POINT();
                var blend = new BLENDFUNCTION { BlendOp = AC_SRC_OVER, SourceConstantAlpha = 255, AlphaFormat = AC_SRC_ALPHA };
                UpdateLayeredWindow(Handle, screenDc, ref dst, ref size, _memDc, ref src, 0, ref blend, ULW_ALPHA);
            }
            finally
            {
                ReleaseDC(IntPtr.Zero, screenDc);
            }
        }

        _lastPresentMs = _clock.ElapsedMilliseconds;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _canvas.Changed -= OnCanvasChanged;
            _timer.Dispose();
            _g?.Dispose();
            _view?.Dispose();
        }
        if (_memDc != IntPtr.Zero)
        {
            SelectObject(_memDc, _oldObject);
            DeleteObject(_hBitmap);
            DeleteDC(_memDc);
            _memDc = IntPtr.Zero;
        }
        foreach (var p in new[] { _pPos, _pSize, _pSrc, _pBlend, _pDirty })
            if (p != IntPtr.Zero) Marshal.FreeHGlobal(p);
        _pPos = _pSize = _pSrc = _pBlend = _pDirty = IntPtr.Zero;

        base.Dispose(disposing);
    }
}