using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace TouchpadTablet.Ink;

public readonly record struct InkColor(string Name, Color Color);

/// <summary>
/// Çizimlerin tutulduğu yer: çizgiler (stroke) listesi, araç ayarları, geri/ileri alma ve
/// çizimin piksellere dönüştürülmesi. Pencere bilmez, sadece mantık ve çizim yapar.
///
/// Performans: serbest çizgiler ve silgi her yeni nokta geldiğinde sadece o küçük parçayı
/// kalıcı bitmap'e çizer. Ekrana yalnızca değişen dikdörtgen (dirty rect) yansıtılır.
/// </summary>
public sealed class DrawingCanvas : IDisposable
{
    public static readonly InkColor[] Palette =
    {
        new("Siyah", Color.FromArgb(0, 0, 0)),
        new("Mavi", Color.FromArgb(0, 102, 255)),
        new("Kırmızı", Color.FromArgb(230, 30, 30)),
    };

    readonly Bitmap _committed;           // bitmiş (ve süren serbest) çizgilerin hepsi
    readonly Graphics _cg;                // _committed üzerinde kalıcı Graphics
    readonly List<Stroke> _strokes = new();
    readonly Stack<Stroke> _redo = new(); // geri alınmış, ileri alınabilecek çizgiler

    Stroke? _current;                     // şu an çizilen çizgi
    PointF? _hover;                       // hassas moddaki imleç noktası (null: gizli)
    Pen? _currentPen;                     // süren serbest çizgi/silgi için kalem
    Rectangle _dirty;                     // ekrana yansıtılması gereken bölge
    Rectangle _transient;                 // geçici öğelerin (düz çizgi önizlemesi, silgi dairesi) bölgesi

    public DrawingCanvas(Size size)
    {
        Size = size;
        _committed = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppPArgb);
        _cg = Graphics.FromImage(_committed);
        BoardBounds = new Rectangle(Point.Empty, size);
        InvalidateAll();
    }

    public Size Size { get; }

    /// <summary>Beyaz tahtanın kaplayacağı bölge (piksel). Varsayılan: tüm ekran.</summary>
    public Rectangle BoardBounds { get; private set; }

    /// <summary>Beyaz tahtanın kaplayacağı bölgeyi (seçili yazı alanı) ayarlar.</summary>
    public void SetBoardBounds(Rectangle bounds)
    {
        bounds.Intersect(new Rectangle(Point.Empty, Size));
        if (bounds == BoardBounds) return;
        BoardBounds = bounds;
        if (Whiteboard)
        {
            InvalidateAll();
            Changed?.Invoke();
        }
    }

    public int ColorIndex { get; private set; }
    public bool LineMode { get; private set; }
    public bool EraserMode { get; private set; }

    /// <summary>Marker modu: seçili renk yarı saydam ve daha kalın çizilir, altındaki yazı görünür kalır.</summary>
    public bool MarkerMode { get; private set; }

    /// <summary>Marker genişliği (kalem kalınlığına bağlı).</summary>
    public int MarkerWidth => Thickness * 3 + 8;

    /// <summary>Marker'ın sabit fosforlu sarı rengi.</summary>
    static readonly Color MarkerColor = Color.FromArgb(255, 255, 0);

    /// <summary>Marker'ın sabit opaklığı (0-255, yaklaşık %45).</summary>
    const int MarkerAlpha = 115;

    /// <summary>Açıksa çizimin arkasına opak beyaz zemin konur.</summary>
    public bool Whiteboard { get; private set; }

    public InkColor CurrentColor => Palette[ColorIndex];
    /// <summary>Kalem kalınlığı (piksel).</summary>
    public int Thickness { get; private set; } = 4;

    /// <summary>Silgi boyutu (piksel).</summary>
    public int EraserWidth { get; private set; } = 24;
    public int StrokeCount => _strokes.Count;
    public int RedoCount => _redo.Count;

    /// <summary>Görüntü değişti, yeniden çizilmeli.</summary>
    public event Action? Changed;

    /// <summary>Renk, kalınlık, mod veya çizgi sayısı değişti.</summary>
    public event Action? ToolChanged;

    // ---------------- Araçlar ----------------

    public void SelectColor(int index)
    {
        ColorIndex = Math.Clamp(index, 0, Palette.Length - 1);
        EraserMode = false;
        MarkerMode = false;
        RefreshHover();
        ToolChanged?.Invoke();
    }

    public void SetThickness(int px)
    {
        px = Math.Clamp(px, 1, 40);
        if (px == Thickness) return;
        Thickness = px;
        RefreshHover();
        ToolChanged?.Invoke();
    }

    public void SetEraserWidth(int px)
    {
        px = Math.Clamp(px, 4, 120);
        if (px == EraserWidth) return;
        EraserWidth = px;
        RefreshHover();
        ToolChanged?.Invoke();
    }

    public void ToggleLineMode()
    {
        LineMode = !LineMode;
        if (LineMode) EraserMode = false;
        ToolChanged?.Invoke();
    }

    public void ToggleMarker()
    {
        MarkerMode = !MarkerMode;
        if (MarkerMode) EraserMode = false;
        RefreshHover();
        ToolChanged?.Invoke();
    }

    public void ToggleEraser()
    {
        EraserMode = !EraserMode;
        RefreshHover();
        ToolChanged?.Invoke();
    }

    public void ToggleWhiteboard()
    {
        Whiteboard = !Whiteboard;
        InvalidateAll();
        Changed?.Invoke();
        ToolChanged?.Invoke();
    }

    // ---------------- Çizim ----------------

    public void PenDown(PointF p)
    {
        var kind = EraserMode ? StrokeKind.Erase : LineMode ? StrokeKind.Line : StrokeKind.Freehand;
        bool marker = MarkerMode && !EraserMode;
        float width = EraserMode ? EraserWidth : marker ? MarkerWidth : Thickness;

        Color color = marker ? MarkerColor : CurrentColor.Color;

        _current = new Stroke { Kind = kind, Color = color, Width = width, Marker = marker };
        _current.Points.Add(p);

        _currentPen?.Dispose();
        _currentPen = null;

        if (kind != StrokeKind.Line && !marker)
        {
            _currentPen = CreatePen(kind, _current.Color, width);

            // Sadece dokunma (hareketsiz) bile hemen görünsün
            SetModes(_cg, kind == StrokeKind.Erase);
            using var brush = new SolidBrush(kind == StrokeKind.Erase ? Color.FromArgb(0, 0, 0, 0) : _current.Color);
            float r = width / 2f;
            _cg.FillEllipse(brush, p.X - r, p.Y - r, width, width);
            AddDirty(SegBounds(p, p, width));
        }
        else if (marker)
        {
            AddDirty(SegBounds(p, p, width)); // önizleme PaintRegion'da çizilir
        }

        UpdateTransient();
        Changed?.Invoke();
    }

    public void PenMove(PointF p)
    {
        if (_current is null) return;
        var pts = _current.Points;

        if (_current.Kind == StrokeKind.Line)
        {
            // düz çizgi: sadece başlangıç ve şu anki nokta (önizleme geçicidir)
            if (pts.Count == 1) pts.Add(p);
            else pts[1] = p;
        }
        else
        {
            var last = pts[^1];
            float dx = p.X - last.X, dy = p.Y - last.Y;
            if (dx * dx + dy * dy < 0.5f) return; // çok yakın noktaları atla
            pts.Add(p);

            if (_current.Marker)
            {
                // Marker: parçalar üst üste binince koyulaşmasın diye çizgi tek seferde, önizlemede çizilir
                AddDirty(SegBounds(last, p, _current.Width));
            }
            else
            {
                // Sadece yeni parçayı kalıcı bitmap'e çiz
                SetModes(_cg, _current.Kind == StrokeKind.Erase);
                _cg.DrawLine(_currentPen!, last, p);
                AddDirty(SegBounds(last, p, _current.Width));
            }
        }

        UpdateTransient();
        Changed?.Invoke();
    }

    public void PenUp()
    {
        if (_current is null) return;

        if (_current.Kind == StrokeKind.Line || _current.Marker)
        {
            // Düz çizgi ve marker şimdi kalıcı hale gelir
            DrawStroke(_cg, _current);
            AddDirty(StrokeBounds(_current));
        }

        _strokes.Add(_current);
        _redo.Clear(); // yeni çizgi çizilince ileri alınacak bir şey kalmaz
        _currentPen?.Dispose();
        _currentPen = null;
        _current = null;

        UpdateTransient(); // geçici öğeleri temizle
        Changed?.Invoke();
        ToolChanged?.Invoke();
    }

    /// <summary>Çizim sürüyorsa onu iptal eder, değilse son çizgiyi geri alır.</summary>
    public void Undo()
    {
        if (_current is not null)
        {
            bool alreadyOnBitmap = _current.Kind != StrokeKind.Line && !_current.Marker;
            AddDirty(StrokeBounds(_current));
            _current = null;
            _currentPen?.Dispose();
            _currentPen = null;
            if (alreadyOnBitmap) Rebuild();
            UpdateTransient();
        }
        else if (_strokes.Count > 0)
        {
            var last = _strokes[^1];
            _strokes.RemoveAt(_strokes.Count - 1);
            _redo.Push(last);
            Rebuild();
        }
        else
        {
            return;
        }
        Changed?.Invoke();
        ToolChanged?.Invoke();
    }

    /// <summary>Geri alınan son çizgiyi geri getirir.</summary>
    public void Redo()
    {
        if (_current is not null || _redo.Count == 0) return;

        var stroke = _redo.Pop();
        _strokes.Add(stroke);
        DrawStroke(_cg, stroke);
        InvalidateAll();

        Changed?.Invoke();
        ToolChanged?.Invoke();
    }

    /// <summary>
    /// Hassas moddaki imleci gösterir (seçili renkte, kalem boyutunda nokta; silgideyse silgi dairesi).
    /// null verilirse gizler.
    /// </summary>
    public void SetHover(PointF? point)
    {
        if (point is null && _hover is null) return;
        if (point is { } p && _hover is { } h && p == h) return;
        _hover = point;
        UpdateTransient();
        Changed?.Invoke();
    }

    /// <summary>Renk/boyut/araç değişince görünür imleci yeniden çizdir.</summary>
    void RefreshHover()
    {
        if (_hover is null) return;
        UpdateTransient();
        Changed?.Invoke();
    }

    /// <summary>Ekrandaki her şeyi siler. "Geri al" ile geri getirilebilir.</summary>
    public void ClearAll()
    {
        if (_current is not null) return;
        // Zaten boşsa (hiç çizgi yok ya da son işlem temizleme) bir şey yapma
        if (_strokes.Count == 0 || _strokes[^1].Kind == StrokeKind.Clear) return;

        var clear = new Stroke { Kind = StrokeKind.Clear };
        _strokes.Add(clear);
        _redo.Clear();
        DrawStroke(_cg, clear);
        InvalidateAll();

        Changed?.Invoke();
        ToolChanged?.Invoke();
    }

    void Rebuild()
    {
        _cg.CompositingMode = CompositingMode.SourceCopy;
        _cg.Clear(Color.Transparent);

        // Son "temizle"den öncesi zaten silinmiş sayılır, oradan başla
        int start = Math.Max(0, _strokes.FindLastIndex(x => x.Kind == StrokeKind.Clear));
        for (int i = start; i < _strokes.Count; i++)
            DrawStroke(_cg, _strokes[i]);
        InvalidateAll();
    }

    // ---------------- Ekrana yansıtma ----------------

    public void InvalidateAll() => _dirty = new Rectangle(Point.Empty, Size);

    /// <summary>Değişen bölgeyi verir ve sıfırlar. Değişiklik yoksa boş döner.</summary>
    public Rectangle TakeDirty()
    {
        var d = Rectangle.Intersect(_dirty, new Rectangle(Point.Empty, Size));
        _dirty = Rectangle.Empty;
        return d;
    }

    /// <summary>
    /// Verilen bölgeyi yüzeye çizer: (beyaz zemin) + kalıcı çizim + geçici öğeler
    /// (düz çizgi önizlemesi, silgi dairesi). Sadece o bölge yeniden hesaplanır.
    /// </summary>
    public void PaintRegion(Graphics g, Bitmap target, Rectangle region)
    {
        // Zemin + kalıcı çizim, GDI+ yerine doğrudan piksel kopyalamayla yazılır:
        // DrawImage bölgenin kenarlarında yarı saydam 1 piksellik izler bırakıyordu.
        _cg.Flush(FlushIntention.Sync);
        ComposeBase(target, region);

        g.PixelOffsetMode = PixelOffsetMode.Default;
        g.SetClip(region);

        if (_current is { Marker: true } marker)
            DrawStroke(g, marker);
        else if (_current is { Kind: StrokeKind.Line } line)
            DrawStroke(g, line);
        else if (_current is { Kind: StrokeKind.Erase } erasing)
            DrawEraserCursor(g, erasing);

        if (_hover is { } hover && _current is not { Kind: StrokeKind.Erase })
            DrawHoverCursor(g, hover);

        g.ResetClip();
    }

    /// <summary>
    /// Bölgeyi hedefe yazar: kalıcı çizim aynen kopyalanır; beyaz tahta açıksa tahta bölgesindeki
    /// pikseller beyaz zeminin üstüne bindirilir (önceden çarpılmış alfa ile).
    /// </summary>
    void ComposeBase(Bitmap target, Rectangle region)
    {
        var src = _committed.LockBits(region, ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
        var dst = target.LockBits(region, ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
        try
        {
            int w = region.Width;
            var row = new int[w];
            var board = Whiteboard ? Rectangle.Intersect(region, BoardBounds) : Rectangle.Empty;

            for (int y = 0; y < region.Height; y++)
            {
                Marshal.Copy(src.Scan0 + y * src.Stride, row, 0, w);

                int absY = region.Y + y;
                if (!board.IsEmpty && absY >= board.Top && absY < board.Bottom)
                {
                    for (int x = board.Left - region.X; x < board.Right - region.X; x++)
                        row[x] = OverWhite(row[x]);
                }

                Marshal.Copy(row, 0, dst.Scan0 + y * dst.Stride, w);
            }
        }
        finally
        {
            _committed.UnlockBits(src);
            target.UnlockBits(dst);
        }
    }

    /// <summary>Önceden çarpılmış ARGB pikseli opak beyaz zeminin üstüne koyar.</summary>
    static int OverWhite(int pixel)
    {
        uint p = (uint)pixel;
        uint alpha = p >> 24;
        if (alpha == 255) return pixel;

        uint inv = 255 - alpha;
        uint r = Math.Min(255u, ((p >> 16) & 0xFF) + inv);
        uint g = Math.Min(255u, ((p >> 8) & 0xFF) + inv);
        uint b = Math.Min(255u, (p & 0xFF) + inv);
        return unchecked((int)(0xFF000000u | (r << 16) | (g << 8) | b));
    }

    void AddDirty(Rectangle r)
    {
        if (r.IsEmpty) return;
        _dirty = _dirty.IsEmpty ? r : Rectangle.Union(_dirty, r);
    }

    /// <summary>Geçici öğelerin yeni yerini hesaplar; eski ve yeni bölgeyi yeniden çizilecek olarak işaretler.</summary>
    void UpdateTransient()
    {
        var now = ComputeTransient();
        AddDirty(_transient);
        AddDirty(now);
        _transient = now;
    }

    Rectangle ComputeTransient()
    {
        var result = Rectangle.Empty;

        if (_current is not null)
        {
            var pts = _current.Points;
            if (_current.Kind == StrokeKind.Line)
                result = SegBounds(pts[0], pts[^1], _current.Width);
            else if (_current.Kind == StrokeKind.Erase)
                result = SegBounds(pts[^1], pts[^1], _current.Width + 4);
        }

        if (_hover is { } h)
        {
            float d = EraserMode ? EraserWidth : MarkerMode ? MarkerWidth : Math.Max(Thickness, 5);
            var hb = SegBounds(h, h, d + 4);
            result = result.IsEmpty ? hb : Rectangle.Union(result, hb);
        }
        return result;
    }

    /// <summary>Bir çizginin tüm noktalarını kapsayan dikdörtgen.</summary>
    static Rectangle StrokeBounds(Stroke s)
    {
        float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
        foreach (var p in s.Points)
        {
            minX = Math.Min(minX, p.X); maxX = Math.Max(maxX, p.X);
            minY = Math.Min(minY, p.Y); maxY = Math.Max(maxY, p.Y);
        }
        return SegBounds(new PointF(minX, minY), new PointF(maxX, maxY), s.Width);
    }

    static Rectangle SegBounds(PointF a, PointF b, float width)
    {
        float pad = width / 2f + 3f;
        return Rectangle.FromLTRB(
            (int)Math.Floor(Math.Min(a.X, b.X) - pad),
            (int)Math.Floor(Math.Min(a.Y, b.Y) - pad),
            (int)Math.Ceiling(Math.Max(a.X, b.X) + pad),
            (int)Math.Ceiling(Math.Max(a.Y, b.Y) + pad));
    }

    // ---------------- Çizim yardımcıları ----------------

    static void SetModes(Graphics g, bool erase)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        // Silgi: kaynağı olduğu gibi kopyalayıp şeffaf piksel yazar, yani çizimi siler
        g.CompositingMode = erase ? CompositingMode.SourceCopy : CompositingMode.SourceOver;
    }

    static Pen CreatePen(StrokeKind kind, Color color, float width) =>
        new(kind == StrokeKind.Erase ? Color.FromArgb(0, 0, 0, 0) : color, width)
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round,
            LineJoin = LineJoin.Round
        };

    /// <summary>Silginin bulunduğu yerde içi boş bir daire gösterir (boyutu silginin boyutu kadar).</summary>
    static void DrawEraserCursor(Graphics g, Stroke s) => DrawEraserCircle(g, s.Points[^1], s.Width);

    static void DrawEraserCircle(Graphics g, PointF p, float width)
    {
        g.CompositingMode = CompositingMode.SourceOver;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        float r = width / 2f;

        // Hem açık hem koyu zeminde görünsün diye beyaz dış + siyah iç çizgi
        using var outer = new Pen(Color.White, 3f);
        using var inner = new Pen(Color.Black, 1f);
        g.DrawEllipse(outer, p.X - r, p.Y - r, width, width);
        g.DrawEllipse(inner, p.X - r, p.Y - r, width, width);
    }

    /// <summary>Hassas mod imleci: seçili renkte, kalem boyutunda nokta (silgideyse silgi dairesi).</summary>
    void DrawHoverCursor(Graphics g, PointF p)
    {
        if (EraserMode)
        {
            DrawEraserCircle(g, p, EraserWidth);
            return;
        }

        g.CompositingMode = CompositingMode.SourceOver;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        float d = MarkerMode ? MarkerWidth : Math.Max(Thickness, 5); // çok ince kalemde de görünsün
        using var fill = new SolidBrush(MarkerMode ? Color.FromArgb(MarkerAlpha, MarkerColor) : CurrentColor.Color);
        using var halo = new Pen(Color.FromArgb(170, 255, 255, 255), 1.5f);
        g.FillEllipse(fill, p.X - d / 2, p.Y - d / 2, d, d);
        g.DrawEllipse(halo, p.X - d / 2 - 0.75f, p.Y - d / 2 - 0.75f, d + 1.5f, d + 1.5f);
    }

    /// <summary>Bir çizgiyi baştan sona çizer (yeniden oluşturma, ileri alma ve düz çizgi için).</summary>
    static void DrawStroke(Graphics g, Stroke s)
    {
        if (s.Kind == StrokeKind.Clear)
        {
            g.CompositingMode = CompositingMode.SourceCopy;
            g.Clear(Color.Transparent);
            return;
        }

        bool erase = s.Kind == StrokeKind.Erase;
        SetModes(g, erase);
        Color color = erase ? Color.FromArgb(0, 0, 0, 0)
            : s.Marker ? Color.FromArgb(MarkerAlpha, s.Color) : s.Color;

        if (s.Points.Count == 1)
        {
            using var brush = new SolidBrush(color);
            var p = s.Points[0];
            float r = s.Width / 2f;
            g.FillEllipse(brush, p.X - r, p.Y - r, s.Width, s.Width);
            return;
        }

        using var pen = new Pen(color, s.Width)
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round,
            LineJoin = LineJoin.Round
        };

        if (s.Kind == StrokeKind.Line)
            g.DrawLine(pen, s.Points[0], s.Points[^1]);
        else
            g.DrawLines(pen, s.Points.ToArray());
    }

    public void Dispose()
    {
        _currentPen?.Dispose();
        _cg.Dispose();
        _committed.Dispose();
    }
}