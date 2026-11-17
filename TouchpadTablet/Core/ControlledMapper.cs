namespace TouchpadTablet.Core;

/// <param name="AreaPx">Yazı alanı (ekran pikseli).</param>
/// <param name="PadAspect">Touchpad'in en/boy oranı (genişlik / yükseklik).</param>
public readonly record struct WritingContext(RectangleF AreaPx, double PadAspect);

/// <summary>
/// Kontrollü yazı için koordinat eşleyici. Touchpad, alanın tamamına değil küçük bir "pencereye"
/// eşlenir. Pencere, parmak kalkıp biraz beklendikçe sağa kayar (harf/kelime aralığı otomatik),
/// satır sonunda alt satıra geçer. Pencere touchpad oranında olduğu için çizim gerilmez.
/// Ayrıca nokta dizisi yumuşatılır.
/// </summary>
public sealed class ControlledMapper
{
    readonly WritingSettings _s;

    bool _started;
    bool _forceNewGroup;
    bool _pendingNewLine;
    bool _groupOpen;
    bool _smoothValid;
    int _line;
    int _closedGroups;
    long _lastUpMs;

    double _winX, _winY;      // pencerenin sol üst köşesi (ekran pikseli)
    double _anchorNx;         // kullanıcının harfe başladığı alışılmış touchpad x konumu (0-1)
    double _prevRight;        // önceki harfin sağ ucu (ekran x)
    double _groupMaxX;        // mevcut harfin şu ana kadarki en sağ noktası
    double _groupMinNx = 2.0; // mevcut harfin touchpad üzerindeki en sol konumu (2 = henüz çizim yok)
    double _sx, _sy;          // yumuşatılmış nokta
    PointF _lastRaw;          // yumuşatılmamış son nokta

    public ControlledMapper(WritingSettings settings) => _s = settings;

    /// <summary>Her şeyi sıfırlar: bir sonraki dokunuş alanın sol üstünden başlar.</summary>
    public void Reset()
    {
        _started = false;
        _forceNewGroup = false;
        _pendingNewLine = false;
        _groupOpen = false;
        _smoothValid = false;
        _line = 0;
        _closedGroups = 0;
    }

    /// <summary>Bir sonraki dokunuşta pencereyi yeniden konumlandırır (ölçek değişince).</summary>
    public void ForceNewGroup() => _forceNewGroup = true;

    /// <summary>Bir sonraki dokunuş alt satırın başından başlar.</summary>
    public void NewLine() => _pendingNewLine = true;

    /// <summary>Pencere boyutu: ölçeğe göre, touchpad oranında (çizim gerilmesin diye).</summary>
    static (double W, double H) WindowSize(WritingContext c, double scale)
    {
        double aspect = Math.Max(0.2, c.PadAspect);
        double w = c.AreaPx.Width * scale;
        double h = w / aspect;
        if (h > c.AreaPx.Height)
        {
            h = c.AreaPx.Height;
            w = h * aspect;
        }
        return (w, h);
    }

    /// <summary>Parmak değdiği anda çağrılır; yeni harf mi aynı harfin devamı mı karar verir.</summary>
    public void BeginStroke(double nx, WritingContext c)
    {
        long now = Environment.TickCount64;
        var (ww, wh) = WindowSize(c, _s.Scale);
        double left = c.AreaPx.Left, right = c.AreaPx.Right;

        if (!_started)
        {
            _started = true;
            _line = 0;
            _closedGroups = 0;
            _anchorNx = Math.Max(0, nx - 0.15);
            _winX = left - _anchorNx * ww;
            OpenGroup(left);
        }
        else
        {
            long idle = now - _lastUpMs;
            if (_forceNewGroup || _pendingNewLine || idle > _s.LetterDelayMs)
            {
                bool word = !_forceNewGroup && !_pendingNewLine && idle > _s.WordDelayMs;
                CloseGroup();

                double nextLeft = _prevRight + ww * (word ? _s.WordGap : _s.LetterGap);
                if (_pendingNewLine || nextLeft + ww * 0.5 > right)
                {
                    _line++;          // satır sonu: alt satıra geç
                    nextLeft = left;
                }
                _forceNewGroup = false;
                _pendingNewLine = false;

                _winX = nextLeft - _anchorNx * ww;
                OpenGroup(nextLeft);
            }
            // aksi halde aynı harfin devamı (örn. i'nin noktası): pencere yerinde kalır
        }

        int maxLines = Math.Max(1, (int)Math.Floor(c.AreaPx.Height / wh));
        _winY = c.AreaPx.Top + (_line % maxLines) * wh;
        _smoothValid = false;
    }

    /// <summary>Touchpad konumunu (0-1) ekran pikseline çevirir ve yumuşatır.</summary>
    public PointF Map(double nx, double ny, WritingContext c)
    {
        var (ww, wh) = WindowSize(c, _s.Scale);

        double x = Math.Clamp(_winX + nx * ww, c.AreaPx.Left, c.AreaPx.Right);
        double y = Math.Clamp(_winY + ny * wh, c.AreaPx.Top, c.AreaPx.Bottom);

        if (nx < _groupMinNx) _groupMinNx = nx;
        if (x > _groupMaxX) _groupMaxX = x;
        _lastRaw = new PointF((float)x, (float)y);

        if (!_smoothValid)
        {
            _sx = x;
            _sy = y;
            _smoothValid = true;
        }
        else
        {
            double a = Math.Clamp(_s.Smoothing, 0.05, 1.0);
            _sx += a * (x - _sx);
            _sy += a * (y - _sy);
        }
        return new PointF((float)_sx, (float)_sy);
    }

    /// <summary>
    /// Parmak kalkınca çağrılır. Yumuşatmanın bıraktığı gecikme kapansın diye
    /// yumuşatılmamış son noktayı döndürür.
    /// </summary>
    public PointF EndStroke()
    {
        _lastUpMs = Environment.TickCount64;
        return _lastRaw;
    }

    void OpenGroup(double startX)
    {
        _groupOpen = true;
        _groupMinNx = 2.0;
        _groupMaxX = startX;
    }

    void CloseGroup()
    {
        if (!_groupOpen) return;
        _prevRight = _groupMaxX;

        if (_groupMinNx <= 1.0)
        {
            // Kullanıcının harfe touchpad'in neresinden başladığını öğren
            _anchorNx = _closedGroups == 0 ? _groupMinNx : 0.6 * _anchorNx + 0.4 * _groupMinNx;
            _closedGroups++;
        }
        _groupOpen = false;
    }
}
