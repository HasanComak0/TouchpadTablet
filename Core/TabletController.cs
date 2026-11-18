using TouchpadTablet.Ink;
using TouchpadTablet.Input;

namespace TouchpadTablet.Core;

/// <summary>
/// Tablet modunun beyni: touchpad konumunu ekrana çevirir.
/// Normal modda imleci taşıyıp sol tuşa basar; çizim modunda noktaları kendi çizim katmanına yollar.
/// İki yazı modu vardır: serbest (alanın tamamı) ve kontrollü (kayan pencere + yumuşatma).
/// </summary>
public sealed class TabletController
{
    readonly ControlledMapper _controlled;
    bool _wasTouching;
    int _activeContact = -1; // çoklu parmak engeli açıkken takip edilen parmak

    public TabletController()
    {
        _controlled = new ControlledMapper(Writing);
    }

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

    public void Toggle() => SetEnabled(!Enabled);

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

    // ---------------- Çalışma ----------------

    /// <summary>Yarım kalan çizgiyi bitirir / basılı sol tuşu bırakır ve takip edilen parmağı sıfırlar.</summary>
    public void Release()
    {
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
                fx = Area.X + s.X * Area.Width;
                fy = Area.Y + s.Y * Area.Height;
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

        if (BlockMultiTouch && !s.Touching)
            _activeContact = -1; // takip edilen parmak kalktı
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
        return new WritingContext(areaPx, aspect);
    }
}