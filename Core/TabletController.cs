using TouchpadTablet.Ink;
using TouchpadTablet.Input;

namespace TouchpadTablet.Core;

/// <summary>
/// Tablet modunun beyni: touchpad konumunu ekrana çevirir.
/// Normal modda imleci taşıyıp sol tuşa basar; çizim modunda noktaları kendi çizim katmanına yollar.
/// İki yazı modu vardır: serbest (alanın tamamı) ve kontrollü (kayan pencere + yumuşatma).
/// </summary>
public sealed class TabletController : IDisposable
{
    readonly ControlledMapper _controlled;
    bool _wasTouching;
    int _activeContact = -1; // çoklu parmak engeli açıkken takip edilen parmak

    // Hassas mod durumu
    bool _clickDown;     // touchpad'in fiziksel (veya tap) tıkı basılı mı
    bool _keyDown;       // "çizme tuşu" basılı mı
    bool _inking;        // şu an hassas modda çiziliyor mu
    PointF _hoverPoint;  // imlecin son konumu (tuval pikseli)
    long _lastLiftMs;    // parmağın en son kalktığı an (tap-to-click için)

    // Genel dokunma hassasiyeti için ilk dokunuş noktası
    bool _touchAnchored;
    double _touchN0X, _touchN0Y;  // ilk dokunuşta touchpad konumu (0-1)
    double _touchP0X, _touchP0Y;  // ilk dokunuşun alandaki mutlak konumu (ekran oranı)

    // Çizme tuşu: klavye kancası yok. Hassas modda parmak değerken sadece bu tek tuşun durumu yoklanır.
    readonly System.Windows.Forms.Timer _penPoll = new() { Interval = 20 };

    public TabletController()
    {
        _controlled = new ControlledMapper(Writing);
        _penPoll.Tick += (_, _) =>
        {
            bool down = IsPenKeyDown();
            if (down == _keyDown) return;
            _keyDown = down;
            ReevaluatePen();
        };
    }

    /// <summary>Hassas modda basılı tutulunca çizdiren tuşun sanal tuş kodu (Keys değeri).</summary>
    public int PenKeyCode { get; set; }

    bool IsPenKeyDown() => PenKeyCode != 0 && TouchpadTablet.Native.KeyboardNative.IsDown(PenKeyCode);

    public bool Enabled { get; private set; }
    public DrawingArea Area { get; private set; } = DrawingArea.Default;
    public TouchpadInfo? Pad { get; private set; }

    /// <summary>Çizim modunda noktaların gideceği tuval.</summary>
    public DrawingCanvas? Canvas { get; set; }

    /// <summary>Açıksa touchpad fareyi değil, kendi çizim katmanımızı sürer.</summary>
    public bool DrawMode { get; private set; }

    /// <summary>
    /// Açıksa sadece ilk dokunan parmak takip edilir, diğer parmaklar yok sayılır.
    /// Kapalıysa tüm parmakların verisi işlenir (iki parmakla düz çizgi çizilebilir).
    /// </summary>
    public bool BlockMultiTouch { get; private set; } = true;

    /// <summary>Kontrollü yazı modu: kapalıyken serbest mod (touchpad = alanın tamamı).</summary>
    public bool ControlledWriting { get; private set; }

    public WritingSettings Writing { get; } = new();

    public event Action<bool>? EnabledChanged;

    /// <summary>Kontrollü yazı modu veya ayarları değişti.</summary>
    public event Action? WritingChanged;

    /// <summary>Touchpad bulunduğunda çağrılır; alan yeni boyut sınırına göre kırpılır.</summary>
    public void SetPad(TouchpadInfo pad)
    {
        Pad = pad;
        _pxPerMm = 0; // ekran/touchpad bilgisi yeniden okunsun
        Area = AreaLimits.Clamp(Area, AreaLimits.GetMaxFractions(pad));
        _controlled.Reset();
    }

    public void SetArea(DrawingArea area)
    {
        Area = AreaLimits.Clamp(area, AreaLimits.GetMaxFractions(Pad));
        _controlled.Reset();
    }

    /// <summary>
    /// "Çizim alanı genişliği" değiştiğinde çağrılır: seçili alanı merkezi sabit tutarak
    /// yeni ölçeğe göre hem büyütür hem küçültür (ekranı geçemez).
    /// </summary>
    public void ApplyAreaLimit()
    {
        if (AreaLimits.GetScaleOf(Area, Pad) is double current && current > 0.01)
            Area = AreaLimits.Rescale(Area, AreaLimits.MaxAreaScale / current);
        Area = AreaLimits.Clamp(Area, AreaLimits.GetMaxFractions(Pad));
        _controlled.Reset();
    }

    public void SetEnabled(bool on)
    {
        if (Enabled == on) return;
        if (!on) Release();
        Enabled = on;
        EnabledChanged?.Invoke(on);
    }

    public void SetDrawMode(bool on)
    {
        if (DrawMode == on) return;
        Release(); // yarım kalan çizgi / basılı tuş olmasın
        DrawMode = on;
    }

    public void SetBlockMultiTouch(bool on)
    {
        if (BlockMultiTouch == on) return;
        Release(); // basılı kalmış tuş olmasın
        BlockMultiTouch = on;
    }

    // ---------------- Yazı modu ----------------

    public void SetControlledWriting(bool on)
    {
        if (ControlledWriting == on) return;
        Release();
        ControlledWriting = on;
        _controlled.Reset(); // yazı alanın başından başlasın
        WritingChanged?.Invoke();
    }

    public void ToggleControlledWriting() => SetControlledWriting(!ControlledWriting);

    /// <summary>Hassasiyeti (pencere ölçeğini) doğrudan ayarlar (0.15 - 1.0).</summary>
    public void SetWritingScale(double value)
    {
        Writing.Scale = Math.Round(Math.Clamp(value, WritingSettings.MinScale, WritingSettings.MaxScale), 2);
        _controlled.ForceNewGroup();
        WritingChanged?.Invoke();
    }

    /// <summary>Hassasiyeti (pencere ölçeğini) bir adım artırır/azaltır.</summary>
    public void ChangeWritingScale(int steps)
    {
        double v = Writing.Scale + steps * WritingSettings.ScaleStep;
        Writing.Scale = Math.Round(Math.Clamp(v, WritingSettings.MinScale, WritingSettings.MaxScale), 2);
        _controlled.ForceNewGroup();
        WritingChanged?.Invoke();
    }

    /// <summary>Bir sonraki dokunuş alt satırın başından başlar.</summary>
    public void NewLine()
    {
        _controlled.NewLine();
        WritingChanged?.Invoke();
    }

    // ---------------- Genel dokunma hassasiyeti ----------------

    /// <summary>
    /// Serbest ve hassas modda hareket çarpanı: 1 = varsayılan (alan tam eşlenir), 2 = iki kat hızlı,
    /// 0.5 = yarı hızlı. Kontrollü yazıda kullanılmaz (kendi hassasiyeti var).
    /// </summary>
    public double TouchGain { get; set; } = 1.0;

    /// <summary>
    /// Serbest/hassas modda konum eşlemesi. İlk dokunulan nokta alandaki mutlak yerinde kalır,
    /// parmağın oradan sonraki hareketi çarpanla ölçeklenir. Çarpan 1 ise eski davranışla aynıdır.
    /// </summary>
    (double X, double Y) MapFree(TouchpadSample s, bool touchdown)
    {
        double absX = Area.X + s.X * Area.Width;
        double absY = Area.Y + s.Y * Area.Height;

        if (touchdown || !_touchAnchored)
        {
            _touchN0X = s.X;
            _touchN0Y = s.Y;
            _touchP0X = absX;
            _touchP0Y = absY;
            _touchAnchored = true;
        }

        double gain = TouchGain;
        double x = _touchP0X + (s.X - _touchN0X) * Area.Width * gain;
        double y = _touchP0Y + (s.Y - _touchN0Y) * Area.Height * gain;
        return (Math.Clamp(x, Area.X, Area.X + Area.Width), Math.Clamp(y, Area.Y, Area.Y + Area.Height));
    }

    // ---------------- Hassas mod (imleç önizlemeli) ----------------

    /// <summary>
    /// Açıkken parmak sadece imleci (renkli nokta) taşır; çizim, touchpad'in fiziksel tıkı ya da
    /// "çizme tuşu" basılıyken yapılır. Kontrollü yazı da açıksa nokta kayan pencerede hareket eder,
    /// değilse alan tam eşlenir.
    /// </summary>
    public bool HoverMode { get; private set; }

    public event Action? HoverChanged;

    bool PenActive => _clickDown || _keyDown;

    public void SetHoverMode(bool on)
    {
        if (HoverMode == on) return;
        Release();
        HoverMode = on;
        HoverChanged?.Invoke();
    }

    public void ToggleHoverMode() => SetHoverMode(!HoverMode);

    /// <summary>Touchpad'in sol tıkı basıldı/bırakıldı (fiziksel tık veya tap-to-click).</summary>
    public void SetClickDown(bool down)
    {
        _clickDown = down;
        ReevaluatePen();
    }

    /// <summary>Çizdirme tetikleyicisi değişince çizimi başlatır/bitirir.</summary>
    void ReevaluatePen()
    {
        if (!Enabled || !DrawMode || !HoverMode || Canvas is null) return;

        // Tap-to-click, parmak kalktıktan hemen sonra tık gönderebilir: kısa süre izin ver
        bool recent = _wasTouching || Environment.TickCount64 - _lastLiftMs < 250;

        if (PenActive && !_inking && recent)
        {
            Canvas.PenDown(_hoverPoint);
            _inking = true;
        }
        else if (!PenActive && _inking)
        {
            Canvas.PenUp();
            _inking = false;
        }
    }

    void HandleHover(TouchpadSample s)
    {
        var canvas = Canvas!;
        bool lifting = !s.Touching && _wasTouching;

        if (s.Touching)
        {
            if (ControlledWriting && Pad is not null)
            {
                // Kontrollü yazı açıksa nokta kayan pencerenin içinde hareket eder
                var ctx = BuildContext(canvas.Size);
                if (!_wasTouching) _controlled.BeginStroke(s.X, ctx);
                _hoverPoint = _controlled.Map(s.X, s.Y, ctx);
            }
            else
            {
                var (fx, fy) = MapFree(s, !_wasTouching);
                _hoverPoint = new PointF((float)(fx * canvas.Size.Width), (float)(fy * canvas.Size.Height));
            }
            canvas.SetHover(_hoverPoint);

            _keyDown = IsPenKeyDown();
            if (!_penPoll.Enabled) _penPoll.Start();

            if (PenActive)
            {
                if (!_inking)
                {
                    canvas.PenDown(_hoverPoint);
                    _inking = true;
                }
                else
                {
                    canvas.PenMove(_hoverPoint);
                }
            }
            else if (_inking)
            {
                canvas.PenUp();
                _inking = false;
            }
        }
        else if (lifting)
        {
            _penPoll.Stop();
            _keyDown = false;
            _lastLiftMs = Environment.TickCount64;
            if (ControlledWriting && Pad is not null) _controlled.EndStroke();
            if (_inking)
            {
                canvas.PenUp();
                _inking = false;
            }
            canvas.SetHover(null);
        }

        _wasTouching = s.Touching;
        if (!s.Touching) _touchAnchored = false;
        if (BlockMultiTouch && !s.Touching)
            _activeContact = -1;
    }

    // ---------------- Çalışma ----------------

    /// <summary>Yarım kalan çizgiyi bitirir / basılı sol tuşu bırakır ve takip edilen parmağı sıfırlar.</summary>
    public void Release()
    {
        if (_inking)
        {
            Canvas?.PenUp();
            _inking = false;
        }
        Canvas?.SetHover(null);
        _clickDown = false;
        _touchAnchored = false;
        _penPoll.Stop();
        _keyDown = false;

        if (_wasTouching)
        {
            if (ControlledWriting) _controlled.EndStroke();
            if (DrawMode && Canvas is not null) Canvas.PenUp();
            else MouseInjector.LeftUp();
            _wasTouching = false;
        }
        _activeContact = -1;
    }

    public void OnSample(TouchpadSample s)
    {
        if (!Enabled) return;

        if (BlockMultiTouch)
        {
            if (_activeContact < 0)
            {
                if (!s.Touching) return;       // henüz takip edilen parmak yok
                _activeContact = s.ContactId;  // ilk dokunan parmak takip edilir
            }
            else if (s.ContactId != _activeContact)
            {
                return;                        // başka parmağın verisi: yok say
            }
        }

        // Hassas mod: alan tam eşlenir, imleç önizlenir, çizim tık/tuşla yapılır
        if (HoverMode && DrawMode && Canvas is not null)
        {
            HandleHover(s);
            return;
        }

        bool lifting = !s.Touching && _wasTouching;
        bool controlled = ControlledWriting && Pad is not null;
        double fx = 0, fy = 0; // hedef nokta, ekranın oranı olarak

        if (s.Touching || lifting)
        {
            if (controlled)
            {
                var screen = Canvas?.Size ?? Screen.PrimaryScreen!.Bounds.Size;
                var ctx = BuildContext(screen);

                if (s.Touching && !_wasTouching) _controlled.BeginStroke(s.X, ctx);
                var p = s.Touching ? _controlled.Map(s.X, s.Y, ctx) : _controlled.EndStroke();

                fx = p.X / screen.Width;
                fy = p.Y / screen.Height;
            }
            else
            {
                (fx, fy) = MapFree(s, s.Touching && !_wasTouching);
            }
        }

        if (DrawMode && Canvas is not null)
        {
            var p = new PointF((float)(fx * Canvas.Size.Width), (float)(fy * Canvas.Size.Height));
            if (s.Touching && !_wasTouching) Canvas.PenDown(p);
            else if (s.Touching) Canvas.PenMove(p);
            else if (lifting)
            {
                if (controlled) Canvas.PenMove(p); // yumuşatmanın bıraktığı gecikmeyi kapat
                Canvas.PenUp();
            }
        }
        else
        {
            if (s.Touching)
            {
                MouseInjector.MoveTo(fx, fy);
                if (!_wasTouching) MouseInjector.LeftDown();
            }
            else if (lifting)
            {
                if (controlled) MouseInjector.MoveTo(fx, fy);
                MouseInjector.LeftUp();
            }
        }
        _wasTouching = s.Touching;
        if (!s.Touching) _touchAnchored = false;

        if (BlockMultiTouch && !s.Touching)
            _activeContact = -1; // takip edilen parmak kalktı
    }

    double _pxPerMm;

    /// <summary>Ekranın piksel/mm oranı (bir kez okunup saklanır). Bilinmiyorsa 0.</summary>
    double PxPerMm(Size screen)
    {
        if (_pxPerMm <= 0)
        {
            var (widthMm, _) = ScreenInfo.GetPrimaryPhysicalSizeMm();
            _pxPerMm = widthMm > 0 ? screen.Width / widthMm : 0;
        }
        return _pxPerMm;
    }

    WritingContext BuildContext(Size screen)
    {
        var pad = Pad!;
        double aspect = pad.HasPhysicalSize
            ? pad.WidthMm / pad.HeightMm
            : (double)(pad.XMax - pad.XMin) / (pad.YMax - pad.YMin);

        var areaPx = new RectangleF(
            (float)(Area.X * screen.Width), (float)(Area.Y * screen.Height),
            (float)(Area.Width * screen.Width), (float)(Area.Height * screen.Height));
        return new WritingContext(areaPx, aspect, pad.HasPhysicalSize ? pad.WidthMm : 0, PxPerMm(screen));
    }

    public void Dispose()
    {
        Release();
        _penPoll.Dispose();
    }
}