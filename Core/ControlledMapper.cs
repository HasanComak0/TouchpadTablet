namespace TouchpadTablet.Core;

/// <param name="AreaPx">Yazı alanı (ekran pikseli).</param>
/// <param name="PadAspect">Touchpad'in en/boy oranı (genişlik / yükseklik).</param>
/// <param name="PadWidthMm">Touchpad'in fiziksel genişliği (mm). 0 = bilinmiyor.</param>
/// <param name="PxPerMm">Ekranın piksel/mm oranı. 0 = bilinmiyor.</param>
public readonly record struct WritingContext(RectangleF AreaPx, double PadAspect, double PadWidthMm = 0, double PxPerMm = 0);

/// <summary>
/// Kontrollü yazı için koordinat eşleyici. Touchpad, alanın tamamına değil küçük bir "pencereye"
/// eşlenir. Pencere, parmak kalkıp biraz beklendikçe sağa kayar (harf/kelime aralığı otomatik),
/// satır sonunda alt satıra geçer. Pencere touchpad oranında olduğu için çizim gerilmez.
/// Pencere boyutu fiziksel hassasiyete göre belirlenir (alan büyüklüğünden bağımsız).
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

    double _winX, _winY;          // pencerenin sol üst köşesi (ekran pikseli)
    double _anchorNx;             // kullanıcının harfe başladığı alışılmış touchpad x konumu (0-1)
    double _prevRight;            // önceki harfin sağ ucu (ekran x)
    double _groupMaxX;            // mevcut harfin şu ana kadarki en sağ noktası
    double _groupMinX = double.MaxValue; // mevcut harfin en sol noktası
    double _groupMinNx = 2.0;     // mevcut harfin touchpad üzerindeki en sol konumu (2 = henüz çizim yok)
    double _avgGroupWidth;        // yazılan harf/kelime gruplarının ortalama genişliği (satır sonu tahmini için)
    double _sx, _sy;              // yumuşatılmış nokta
    PointF _lastRaw;              // yumuşatılmamış son nokta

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
        _avgGroupWidth = 0;
    }

    /// <summary>Bir sonraki dokunuşta pencereyi yeniden konumlandırır (ölçek değişince).</summary>
    public void ForceNewGroup() => _forceNewGroup = true;

    /// <summary>Bir sonraki dokunuş alt satırın başından başlar.</summary>
    public void NewLine() => _pendingNewLine = true;

    /// <summary>
    /// Pencere boyutu: fiziksel hassasiyete göre (touchpad genişliği × hassasiyet), touchpad oranında
    /// (çizim gerilmesin diye). Fiziksel boyut bilinmiyorsa alan genişliğinin oranı kullanılır.
    /// </summary>
    static (double W, double H) WindowSize(WritingContext c, double scale)
    {
        double aspect = Math.Max(0.2, c.PadAspect);
        double w = c.PadWidthMm > 0 && c.PxPerMm > 0
            ? c.PadWidthMm * c.PxPerMm * scale
            : c.AreaPx.Width * scale;

        w = Math.Min(w, c.AreaPx.Width);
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
            _avgGroupWidth = 0;
            _anchorNx = Math.Max(0, nx - 0.15);
            _winX = left - _anchorNx * ww;
            OpenGroup(left);
        }
        else
        {
            long idle = now - _lastUpMs;
            bool forced = _forceNewGroup || _pendingNewLine;

            if (forced || idle > _s.LetterDelayMs)
            {
                CloseGroup();

                // Bekleme arttıkça boşluk yavaşça büyür: harf aralığından kelime boşluğuna yumuşak geçiş
                double span = Math.Max(1, _s.WordDelayMs - _s.LetterDelayMs);
                double t = forced ? 0 : Math.Clamp((idle - _s.LetterDelayMs) / span, 0, 1);
                double gap = wh * _s.Spacing * (_s.LetterGap + (_s.WordGap - _s.LetterGap) * t);

                double nextLeft = _prevRight + gap;

                // Satır sonu: bir sonraki yazının tahmini genişliği sığmıyorsa alt satıra geç
                double expected = Math.Max(1.5 * _avgGroupWidth, 0.25 * ww);
                if (_pendingNewLine || nextLeft + expected > right)
                {
                    _line++;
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
        double left = c.AreaPx.Left, right = c.AreaPx.Right;

        double x = _winX + nx * ww;

        // Kenara varınca noktayı sıkıştırmak (kelepçelemek) yerine pencereyi iter: yazının şekli bozulmaz
        if (x < left)
        {
            _winX += left - x;
            x = left;
        }
        else if (x > right)
        {
            _winX -= x - right;
            x = right;
        }

        double y = Math.Clamp(_winY + ny * wh, c.AreaPx.Top, c.AreaPx.Bottom);

        if (nx < _groupMinNx) _groupMinNx = nx;
        if (x > _groupMaxX) _groupMaxX = x;
        if (x < _groupMinX) _groupMinX = x;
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
        _groupMinX = double.MaxValue;
    }

    void CloseGroup()
    {
        if (!_groupOpen) return;
        _prevRight = _groupMaxX;

        if (_groupMinX < _groupMaxX)
        {
            // Yazılan grubun genişliğini öğren (satır sonunda sığıp sığmayacağını tahmin etmek için)
            double width = _groupMaxX - _groupMinX;
            _avgGroupWidth = _avgGroupWidth <= 0 ? width : 0.6 * _avgGroupWidth + 0.4 * width;
        }

        if (_groupMinNx <= 1.0)
        {
            // Kullanıcının harfe touchpad'in neresinden başladığını öğren
            _anchorNx = _closedGroups == 0 ? _groupMinNx : 0.6 * _anchorNx + 0.4 * _groupMinNx;
            _closedGroups++;
        }
        _groupOpen = false;
    }
}