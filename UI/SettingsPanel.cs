using TouchpadTablet.Core;
using TouchpadTablet.Ink;

namespace TouchpadTablet.UI;

/// <summary>
/// Çubuğun altında açılan ayar paneli: kısayollar (tıkla + yeni tuşa bas), genel kısayollar,
/// dokunma hassasiyeti, kalem/silgi sürgüleri, kontrollü yazı, çizim alanı ve hassas mod ayarları.
/// Sürgülerin yanındaki değere tek tıklayarak sayı girilebilir.
/// </summary>
internal sealed class SettingsPanel : UserControl
{
    public const int PanelHeight = 536;
    const int Pad = 26, Gap = 32, RowH = 36;
    const string DefaultMessage = "Ayarlar açıkken touchpad fare gibi çalışır. Değerlerin üstüne tıklayıp sayı yazabilirsin.";

    static readonly ShortcutAction[] DrawOrder =
    {
        ShortcutAction.ColorBlack, ShortcutAction.LineMode,
        ShortcutAction.ColorBlue, ShortcutAction.Marker,
        ShortcutAction.ColorRed, ShortcutAction.Eraser,
        ShortcutAction.Undo, ShortcutAction.Redo,
        ShortcutAction.Clear, ShortcutAction.Whiteboard,
        ShortcutAction.Hover, ShortcutAction.NewLine,
        ShortcutAction.SavePng, ShortcutAction.Settings
    };

    static readonly ShortcutAction[] GeneralOrder =
    {
        ShortcutAction.DrawToggle, ShortcutAction.SelectArea,
        ShortcutAction.ToggleBorder, ShortcutAction.ToggleMultiTouch,
        ShortcutAction.ToggleBar, ShortcutAction.Controlled
    };

    sealed class SliderRow
    {
        readonly Slider _slider;
        readonly ValueBox _value;
        readonly Func<int, string> _format;
        readonly Func<int> _read;

        public SliderRow(Slider slider, ValueBox value, Func<int, string> format, Func<int> read)
        {
            _slider = slider;
            _value = value;
            _format = format;
            _read = read;
        }

        public void Sync()
        {
            int v = _read();
            _slider.SetValueSilently(v);
            _value.Display = _format(v);
        }
    }

    readonly AppSettings _s;
    readonly DrawingCanvas _canvas;
    readonly TabletController _ctl;
    readonly Dictionary<ShortcutAction, KeyButton> _keys = new();
    readonly List<SliderRow> _rows = new();
    readonly List<Rectangle> _lines = new();
    readonly Label _status;
    readonly BarButton _exit, _reset, _hide;
    readonly Label _folderPath;
    readonly BarButton _folderChange, _folderReset;
    readonly ToggleSwitch _controlledSwitch = new();
    readonly KeyButton _penKey = new();

    public event Action<ShortcutAction>? ShortcutClicked;
    public event Action? PenKeyClicked;
    public event Action? ResetClicked;
    public event Action? ExitClicked;
    public event Action? HideBarClicked;
    public event Action? ChooseFolderClicked;
    public event Action? ResetFolderClicked;

    /// <summary>Çizim alanı genişliği sınırı değişti (alan yeniden boyutlanmalı).</summary>
    public event Action? AreaLimitChanged;

    /// <summary>Bir ayar kalıcı hale geldi (kaydedilmeli).</summary>
    public event Action? Committed;

    /// <summary>Bir değer yerinde düzenlenmeye başladı (true) / bitti (false). Kısayolları askıya almak için.</summary>
    public event Action<bool>? ValueEditingChanged;

    public SettingsPanel(AppSettings settings, DrawingCanvas canvas, TabletController controller, int width)
    {
        _s = settings;
        _canvas = canvas;
        _ctl = controller;

        AutoScaleMode = AutoScaleMode.None;
        DoubleBuffered = true;
        BackColor = Theme.Bar;
        Size = new Size(width, PanelHeight);

        double unit = (width - 2 * Pad - 2 * Gap) / 3.3;
        int w1 = (int)(unit * 1.3), w2 = (int)unit, w3 = (int)unit;
        int x1 = Pad, x2 = x1 + w1 + Gap, x3 = x2 + w2 + Gap;

        // ---- Sütun 1: çizim kısayolları + ekran görüntüsü klasörü ----
        AddHeader("KISAYOLLAR · TEK TUŞ", x1, 20);
        int sub = (w1 - 22) / 2;
        for (int i = 0; i < DrawOrder.Length; i++)
            AddKeyRow(DrawOrder[i], x1 + (i % 2) * (sub + 22), 46 + (i / 2) * RowH, sub);

        var hint = AddText("Bir tuşa tıkla, sonra yeni tuşa bas. Çizim modu açıkken bu tuşlar diğer uygulamalara gitmez, atanmamış tuşlar normal çalışır.",
            x1, 46 + 7 * RowH + 8, Theme.UiFont, Theme.Muted);
        hint.AutoSize = false;
        hint.Size = new Size(w1, 40);

        int shotY = 100 + 7 * RowH + 8 + 40 + 6;
        AddHeader("EKRAN GÖRÜNTÜSÜ KLASÖRÜ", x1, shotY);
        _folderChange = new BarButton { Text = "Klasör seç…", Top = shotY + 22 };
        _folderChange.Left = x1 + w1 - _folderChange.Width;
        _folderChange.Click += (_, _) => ChooseFolderClicked?.Invoke();
        _folderReset = new BarButton { Text = "Varsayılan", Top = shotY + 22 };
        _folderReset.Left = _folderChange.Left - 6 - _folderReset.Width;
        _folderReset.Click += (_, _) => ResetFolderClicked?.Invoke();
        _folderPath = new Label
        {
            AutoSize = false,
            AutoEllipsis = true,
            Font = Theme.UiFont,
            ForeColor = Theme.Text,
            BackColor = Color.Transparent,
            TextAlign = ContentAlignment.MiddleLeft,
            Location = new Point(x1, shotY + 22),
            Size = new Size(_folderReset.Left - x1 - 10, 34)
        };
        Controls.Add(_folderPath);
        Controls.Add(_folderReset);
        Controls.Add(_folderChange);

        // ---- Sütun 2: kalem/silgi, genel kısayollar, hassas mod ----
        AddHeader("KALEM VE SİLGİ", x2, 20);
        AddSliderRow(x2, 46, w2, "Kalem kalınlığı", 1, 24, 1, v => $"{v} px",
            () => _canvas.Thickness, v => _canvas.SetThickness(v));
        AddSliderRow(x2, 46 + RowH, w2, "Silgi boyutu", 8, 80, 1, v => $"{v} px",
            () => _canvas.EraserWidth, v => _canvas.SetEraserWidth(v));

        int generalY = 46 + 2 * RowH + 16;
        AddHeader("GENEL KISAYOLLAR", x2, generalY);
        for (int i = 0; i < GeneralOrder.Length; i++)
            AddKeyRow(GeneralOrder[i], x2, generalY + 24 + i * RowH, w2);

        int hoverY = generalY + 24 + GeneralOrder.Length * RowH + 16;
        AddHeader("HASSAS MOD", x2, hoverY);
        AddText("Çizme tuşu", x2, hoverY + 24 + 9, Theme.UiFont, Theme.Text);
        _penKey.AnchorRight = x2 + w2;
        _penKey.Top = hoverY + 24 + 5;
        _penKey.KeyText = KeyNames.Friendly((Keys)_s.PenKeyCode);
        _penKey.Click += (_, _) => PenKeyClicked?.Invoke();
        Controls.Add(_penKey);
        _lines.Add(new Rectangle(x2, hoverY + 24, w2, RowH - 1));
        AddText("Bu tuş basılıyken veya fiziksel tıkla çizer.", x2, hoverY + 24 + RowH + 2, Theme.UiFont, Theme.Muted);

        // ---- Sütun 3: dokunma hassasiyeti, kontrollü yazı, çizim alanı ----
        AddHeader("DOKUNMA HASSASİYETİ", x3, 20);
        AddSliderRow(x3, 46, w3, "Hassasiyet", -90, 100, 1,
            v => v > 0 ? $"+{v}" : v.ToString(),
            () => (int)Math.Round((_ctl.TouchGain - 1) * 100),
            v => _ctl.TouchGain = 1 + v / 100.0);

        int ctlY = 46 + RowH + 16;
        AddHeader("KONTROLLÜ YAZI", x3, ctlY);
        AddText("Kontrollü yazı", x3, ctlY + 24 + 9, Theme.UiFont, Theme.Text);
        _controlledSwitch.Location = new Point(x3 + w3 - _controlledSwitch.Width, ctlY + 24 + 6);
        _controlledSwitch.SetCheckedSilently(_ctl.ControlledWriting);
        _controlledSwitch.CheckedChanged += on =>
        {
            _ctl.SetControlledWriting(on);
            Committed?.Invoke();
        };
        Controls.Add(_controlledSwitch);
        _lines.Add(new Rectangle(x3, ctlY + 24, w3, RowH - 1));

        int sy = ctlY + 24 + RowH; // sürgülerin başlangıcı
        AddSliderRow(x3, sy, w3, "Hassasiyet", 15, 100, 1, v => $"%{v}",
            () => (int)Math.Round(_ctl.Writing.Scale * 100), v => _ctl.SetWritingScale(v / 100.0));
        AddSliderRow(x3, sy + RowH, w3, "Yumuşatma", 0, 95, 5, v => $"%{v}",
            () => (int)Math.Round((1 - _ctl.Writing.Smoothing) * 100),
            v => _ctl.Writing.Smoothing = Math.Clamp(1 - v / 100.0, 0.05, 1.0));
        AddSliderRow(x3, sy + 2 * RowH, w3, "Harf bekleme", 200, 1500, 50, v => $"{v} ms",
            () => _ctl.Writing.LetterDelayMs, v =>
            {
                _ctl.Writing.LetterDelayMs = v;
                if (_ctl.Writing.WordDelayMs <= v)
                {
                    _ctl.Writing.WordDelayMs = Math.Min(3000, v + 100);
                    SyncValues();
                }
            });
        AddSliderRow(x3, sy + 3 * RowH, w3, "Kelime bekleme", 800, 3000, 100, v => $"{v} ms",
            () => _ctl.Writing.WordDelayMs, v =>
            {
                _ctl.Writing.WordDelayMs = v;
                if (_ctl.Writing.LetterDelayMs >= v)
                {
                    _ctl.Writing.LetterDelayMs = Math.Max(200, v - 100);
                    SyncValues();
                }
            });
        AddSliderRow(x3, sy + 4 * RowH, w3, "Boşluk", 50, 200, 5, v => $"%{v}",
            () => (int)Math.Round(_ctl.Writing.Spacing * 100), v => _ctl.Writing.Spacing = v / 100.0);

        int areaY = sy + 5 * RowH + 16;
        AddHeader("ÇİZİM ALANI", x3, areaY);
        AddSliderRow(x3, areaY + 24, w3, "Çizim alanı genişliği", 0, 200, 1, v => $"+%{v}",
            () => (int)Math.Round((AreaLimits.MaxAreaScale - 1) * 100),
            v =>
            {
                AreaLimits.MaxAreaScale = 1 + v / 100.0;
                AreaLimitChanged?.Invoke();
            });

        // ---- Alt satır: durum yazısı ve düğmeler ----
        int bottomY = PanelHeight - 54;
        _exit = new BarButton { Text = "Çıkış", Top = bottomY };
        _exit.Click += (_, _) => ExitClicked?.Invoke();
        _reset = new BarButton { Text = "Varsayılanlara dön", Top = bottomY };
        _reset.Click += (_, _) => ResetClicked?.Invoke();
        _hide = new BarButton { Text = "Barı gizle", Top = bottomY };
        _hide.Click += (_, _) => HideBarClicked?.Invoke();

        _status = new Label
        {
            AutoSize = false,
            Left = Pad,
            Top = bottomY,
            Height = 34,
            TextAlign = ContentAlignment.MiddleLeft,
            Font = Theme.UiFont,
            ForeColor = Theme.Muted,
            BackColor = Color.Transparent,
            Text = DefaultMessage
        };

        Controls.Add(_exit);
        Controls.Add(_reset);
        Controls.Add(_hide);
        Controls.Add(_status);
        LayoutBottom();
        RefreshFolder();
    }

    /// <summary>Alt satırdaki düğmeleri sağdan sola dizer (rozet genişliği değişince de çakışmasın).</summary>
    void LayoutBottom()
    {
        _hide.KeyHint = _s.Get(ShortcutAction.ToggleBar).ToString();
        _exit.Left = Width - Pad - _exit.Width;
        _reset.Left = _exit.Left - 10 - _reset.Width;
        _hide.Left = _reset.Left - 10 - _hide.Width;
        _status.Width = Math.Max(100, _hide.Left - Pad - 16);
    }

    // ---------------- Dışarıdan çağrılanlar ----------------

    public void RefreshShortcuts()
    {
        foreach (var (action, button) in _keys)
        {
            button.State = KeyButton.KeyState.Normal;
            button.KeyText = _s.Get(action).ToString();
        }
        _penKey.State = KeyButton.KeyState.Normal;
        _penKey.KeyText = KeyNames.Friendly((Keys)_s.PenKeyCode);
        LayoutBottom();
        RefreshFolder();
    }

    /// <summary>Ekran görüntüsü klasörü yazısını günceller (varsayılansa soluk ve etiketli gösterir).</summary>
    public void RefreshFolder()
    {
        bool isDefault = string.IsNullOrWhiteSpace(_s.ScreenshotFolder);
        _folderPath.Text = _s.EffectiveScreenshotFolder + (isDefault ? "   (varsayılan)" : "");
        _folderPath.ForeColor = isDefault ? Theme.Muted : Theme.Text;
        _folderReset.Dimmed = isDefault;
    }

    public void SyncValues()
    {
        foreach (var row in _rows) row.Sync();
        _controlledSwitch.SetCheckedSilently(_ctl.ControlledWriting);
    }

    /// <summary>Bir kısayol düğmesini "tuşa bas" durumuna alır (null: hepsini normale döndür).</summary>
    public void SetCapturing(ShortcutAction? action)
    {
        foreach (var button in _keys.Values) button.State = KeyButton.KeyState.Normal;
        _penKey.State = KeyButton.KeyState.Normal;
        if (action is { } a && _keys.TryGetValue(a, out var kb)) kb.State = KeyButton.KeyState.Capturing;
    }

    /// <summary>"Çizme tuşu" düğmesini "tuşa bas" durumuna alır / normale döndürür.</summary>
    public void SetPenKeyCapturing(bool capturing)
    {
        foreach (var button in _keys.Values) button.State = KeyButton.KeyState.Normal;
        _penKey.State = capturing ? KeyButton.KeyState.Capturing : KeyButton.KeyState.Normal;
    }

    public void FlashError(ShortcutAction action, string message)
    {
        SetCapturing(null);
        if (_keys.TryGetValue(action, out var kb)) kb.State = KeyButton.KeyState.Error;
        ShowMessage(message, true);
    }

    public void ShowMessage(string text, bool error)
    {
        _status.Text = text;
        _status.ForeColor = error ? Theme.Danger : Theme.Muted;
    }

    public void ShowDefaultMessage() => ShowMessage(DefaultMessage, false);

    // ---------------- Yerleşim yardımcıları ----------------

    Label AddText(string text, int x, int y, Font font, Color color)
    {
        var label = new Label
        {
            Text = text,
            AutoSize = true,
            Font = font,
            ForeColor = color,
            BackColor = Color.Transparent,
            Location = new Point(x, y)
        };
        Controls.Add(label);
        return label;
    }

    void AddHeader(string text, int x, int y) => AddText(text, x, y, Theme.UiSmall, Theme.Muted);

    void AddKeyRow(ShortcutAction action, int x, int y, int w)
    {
        AddText(ShortcutCatalog.Get(action).Label, x, y + 9, Theme.UiFont, Theme.Text);

        var button = new KeyButton { AnchorRight = x + w, Top = y + 5 };
        button.KeyText = _s.Get(action).ToString();
        button.Click += (_, _) => ShortcutClicked?.Invoke(action);
        Controls.Add(button);

        _keys[action] = button;
        _lines.Add(new Rectangle(x, y, w, RowH - 1));
    }

    void AddSliderRow(int x, int y, int w, string label, int min, int max, int step,
        Func<int, string> format, Func<int> read, Action<int> apply)
    {
        AddText(label, x, y + 9, Theme.UiFont, Theme.Text);

        // Değer kutusu: tek tıkla yerinde düzenlenir, aralık dışı sayı en yakın sınıra çekilir
        var value = new ValueBox
        {
            Size = new Size(64, 24),
            Location = new Point(x + w - 64, y + 6),
            Min = min,
            Max = max,
            GetValue = read
        };

        var slider = new Slider(min, max, step, read(), 120)
        {
            Location = new Point(x + w - 64 - 8 - 120, y + 6)
        };
        value.Display = format(slider.Value);

        slider.ValueChanged += v =>
        {
            value.Display = format(v);
            apply(v);
        };
        slider.DragCompleted += () => Committed?.Invoke();

        value.ValueCommitted += v =>
        {
            slider.SetValueSilently(v);
            value.Display = format(v);
            apply(v);
            Committed?.Invoke();
        };
        value.EditingChanged += editing => ValueEditingChanged?.Invoke(editing);

        Controls.Add(value);
        Controls.Add(slider);

        _rows.Add(new SliderRow(slider, value, format, read));
        _lines.Add(new Rectangle(x, y, w, RowH - 1));
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        using var pen = new Pen(Theme.Line);
        foreach (var r in _lines)
            e.Graphics.DrawLine(pen, r.Left, r.Bottom, r.Right, r.Bottom);
    }
}