using System.Drawing.Imaging;
using TouchpadTablet.Core;
using Shortcut = TouchpadTablet.Core.Shortcut; // System.Windows.Forms.Shortcut ile karışmasın
using TouchpadTablet.Ink;
using TouchpadTablet.Input;
using TouchpadTablet.Native;
using TouchpadTablet.UI;
using static TouchpadTablet.Native.NativeMethods;

namespace TouchpadTablet;

/// <summary>
/// Ana pencere: ekranın üstündeki çubuk ve altına açılan ayar paneli.
/// Aynı zamanda touchpad (WM_INPUT) ve kısayol (WM_HOTKEY) mesajlarının alıcısıdır.
/// </summary>
public sealed class MainForm : Form
{
    const int PanelTop = Theme.BarHeight + 6;

    readonly AppSettings _settings;
    readonly TouchpadReader _reader = new();
    readonly TabletController _controller = new();
    readonly MouseBlocker _blocker = new();
    readonly AreaBorderForm _border = new();
    readonly DrawingCanvas _canvas;
    readonly DrawingOverlayForm _overlay;
    readonly TopBar _bar;
    readonly SettingsPanel _panel;
    readonly NotifyIcon _tray;
    readonly Icon _appIcon;
    readonly Icon _trayIcon;

    HotkeyManager? _hotkeys;
    KeyCapture? _capture;
    bool _panelOpen;
    bool _showBorder = true;
    bool _barVisible = true;
    bool _selectingArea; // alan seçimi sürerken ikinci bir seçim açılmasın
    bool _savingShot;    // ekran görüntüsü alınırken ikincisi başlamasın
    bool _shown;

    public MainForm()
    {
        _settings = AppSettings.Load();

        var screen = Screen.PrimaryScreen!.Bounds;
        int width = Math.Min(1500, screen.Width - 24);

        Text = "Touchpad Tablet";
        AutoScaleMode = AutoScaleMode.None;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        TopMost = true;
        DoubleBuffered = true;
        BackColor = Theme.Bar;
        Size = new Size(width, Theme.BarHeight);
        Location = new Point(screen.Left + (screen.Width - width) / 2, screen.Top + 8);

        _canvas = new DrawingCanvas(screen.Size);
        _overlay = new DrawingOverlayForm(_canvas);
        _controller.Canvas = _canvas;
        _settings.ApplyTo(_canvas, _controller);
        if (AreaStore.Load() is DrawingArea saved)
            _controller.SetArea(saved);

        _bar = new TopBar(_settings, _canvas, _controller, width) { Location = Point.Empty };
        _panel = new SettingsPanel(_settings, _canvas, _controller, width)
        {
            Location = new Point(0, PanelTop),
            Visible = false
        };
        Controls.Add(_bar);
        Controls.Add(_panel);

        // ---- Olaylar ----
        _reader.PadDetected += pad =>
        {
            _controller.SetPad(pad);
            SyncAreaScaleFromArea();
            UpdateBorder();
            RefreshUi();
        };
        _reader.SampleReceived += (sample, _) => _controller.OnSample(sample);

        _controller.EnabledChanged += on =>
        {
            _blocker.Enabled = on;
            UpdateBorder();
            RefreshUi();
        };
        _canvas.ToolChanged += RefreshUi;
        _controller.WritingChanged += RefreshUi;
        _controller.HoverChanged += RefreshUi;
        _blocker.LeftButtonChanged += down => _controller.SetClickDown(down); // fiziksel/tap tık: hassas modda çizdirir

        _bar.DrawToggleRequested += () => SetDrawMode(!_controller.DrawMode);
        _bar.SettingsToggleRequested += () => SetPanelOpen(!_panelOpen);
        _bar.Committed += SaveSettings;
        _panel.Committed += SaveSettings;
        _panel.ShortcutClicked += BeginCapture;
        _panel.PenKeyClicked += BeginPenKeyCapture;
        _panel.ResetClicked += ResetAll;
        _panel.ExitClicked += Close;
        _panel.HideBarClicked += ToggleBarVisible;
        _panel.ChooseFolderClicked += ChooseScreenshotFolder;
        _panel.ValueEditingChanged += editing =>
        {
            // Değer yazılırken 1, 2, 3 gibi tuşlar kısayol olarak yutulmasın
            if (editing) SuspendHotkeys();
            else ResumeHotkeys();
        };
        _panel.ResetFolderClicked += () =>
        {
            _settings.ScreenshotFolder = "";
            _settings.Save();
            _panel.RefreshFolder();
        };
        _panel.AreaLimitChanged += OnAreaLimitChanged;

        // ---- Uygulama ve sistem tepsisi simgesi ----
        _appIcon = LoadAppIcon(SystemInformation.IconSize);
        _trayIcon = LoadAppIcon(SystemInformation.SmallIconSize);
        Icon = _appIcon;

        // ---- Sistem tepsisi ----
        var menu = new ContextMenuStrip();
        menu.Items.Add("Çubuğu göster/gizle", null, (_, _) => ToggleBarVisible());
        menu.Items.Add("Çizim modunu aç/kapat", null, (_, _) => SetDrawMode(!_controller.DrawMode));
        menu.Items.Add("Ekranı PNG olarak kaydet", null, (_, _) => SaveScreenshot());
        menu.Items.Add("Çıkış", null, (_, _) => Close());
        _tray = new NotifyIcon
        {
            Icon = _trayIcon,
            Text = "Touchpad Tablet",
            ContextMenuStrip = menu,
            Visible = true
        };
        _tray.DoubleClick += (_, _) => ToggleBarVisible();

        UpdateRegion();
        RefreshUi();
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= 0x00000080;  // WS_EX_TOOLWINDOW
            cp.ExStyle |= 0x08000000;  // WS_EX_NOACTIVATE (tıklayınca diğer pencereden odağı almaz)
            return cp;
        }
    }

    // ---------------- Yaşam döngüsü ----------------

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);

        if (!_reader.Register(Handle))
            MessageBox.Show("Raw Input kaydı başarısız.");
        _reader.DetectDevices(); // touchpad boyutunu parmak değmeden öğren

        if (_reader.PrimaryPad is null)
            _tray.ShowBalloonTip(8000, "Touchpad Tablet",
                "Precision Touchpad bulunamadı. Bu uygulama sadece Windows Precision Touchpad ile çalışır " +
                "(Ayarlar > Bluetooth ve cihazlar > Dokunmatik yüzey).", ToolTipIcon.Warning);

        _hotkeys = new HotkeyManager(Handle, _settings);
        _hotkeys.Triggered += OnAction;
        _hotkeys.Apply();
        if (_hotkeys.Failures.Count > 0)
        {
            var names = string.Join(", ", _hotkeys.Failures.Select(a => $"{ShortcutCatalog.Get(a).Label} ({_settings.Get(a)})"));
            MessageBox.Show("Bazı kısayollar kaydedilemedi (başka bir program kullanıyor olabilir):\n" + names +
                "\n\nAyarlardan değiştirebilirsin.", "Touchpad Tablet", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        if (!_blocker.Install())
            MessageBox.Show("Fare engelleyici (hook) kurulamadı; dokunmatik yüzey hareketleri normal fareyi de oynatabilir.",
                "Touchpad Tablet", MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        _shown = true;
        UpdateBorder();
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        CancelCapture();
        SaveSettings();
        _controller.Dispose();
        _reader.Dispose();
        _hotkeys?.Dispose();
        _blocker.Dispose();
        _tray.Visible = false;
        _tray.Dispose();
        _trayIcon.Dispose();
        _appIcon.Dispose();
        _border.Close();
        _overlay.Close();
        _canvas.Dispose();
        base.OnFormClosed(e);
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WM_INPUT)
            _reader.HandleRawInput(m.LParam);
        else if (m.Msg == WM_HOTKEY)
            _hotkeys?.HandleHotkey((int)m.WParam);

        base.WndProc(ref m);
    }

    // ---------------- Kısayol eylemleri ----------------

    void OnAction(ShortcutAction action)
    {
        if (_selectingArea) return; // alan seçerken başka işlem yapma

        switch (action)
        {
            case ShortcutAction.DrawToggle: SetDrawMode(!_controller.DrawMode); break;
            case ShortcutAction.SelectArea: BeginInvoke(new Action(SelectArea)); break;
            case ShortcutAction.ToggleBar: ToggleBarVisible(); break;
            case ShortcutAction.ToggleBorder:
                _showBorder = !_showBorder;
                UpdateBorder();
                break;
            case ShortcutAction.ToggleMultiTouch:
                _controller.SetBlockMultiTouch(!_controller.BlockMultiTouch);
                if (_panelOpen)
                    _panel.ShowMessage($"2. parmak engeli: {(_controller.BlockMultiTouch ? "açık" : "kapalı")}", false);
                break;

            case ShortcutAction.ColorBlack: _canvas.SelectColor(0); break;
            case ShortcutAction.ColorBlue: _canvas.SelectColor(1); break;
            case ShortcutAction.ColorRed: _canvas.SelectColor(2); break;
            case ShortcutAction.Eraser: _canvas.ToggleEraser(); break;
            case ShortcutAction.LineMode: _canvas.ToggleLineMode(); break;
            case ShortcutAction.Marker: _canvas.ToggleMarker(); break;
            case ShortcutAction.SavePng: SaveScreenshot(); break;
            case ShortcutAction.Undo: _canvas.Undo(); break;
            case ShortcutAction.Redo: _canvas.Redo(); break;
            case ShortcutAction.Clear: _canvas.ClearAll(); break;
            case ShortcutAction.Whiteboard: _canvas.ToggleWhiteboard(); break;
            case ShortcutAction.Controlled:
                _controller.ToggleControlledWriting();
                SaveSettings();
                break;
            case ShortcutAction.Hover:
                _controller.ToggleHoverMode();
                SaveSettings();
                break;
            case ShortcutAction.NewLine: _controller.NewLine(); break;
            case ShortcutAction.Settings: SetPanelOpen(!_panelOpen); break;
        }
    }

    // ---------------- Çizim modu, panel, çubuk ----------------

    /// <summary>Touchpad sadece çizim modu açıkken ve ayar paneli kapalıyken yakalanır.</summary>
    void ApplyCapture() => _controller.SetEnabled(_controller.DrawMode && !_panelOpen);

    void SetDrawMode(bool on)
    {
        if (on == _controller.DrawMode) return;

        if (on)
        {
            _controller.SetDrawMode(true);
            _overlay.ShowOverlay();
            _hotkeys?.SetDrawKeysActive(true); // tek tuşlu kısayollar sadece çizim modunda kayıtlı
            ApplyCapture();
            UpdateBarVisibility();
            if (Visible) BringToFront();
        }
        else
        {
            CancelCapture();
            _controller.SetEnabled(false);      // önce yarım kalan çizgiyi bitir
            _controller.SetDrawMode(false);
            _hotkeys?.SetDrawKeysActive(false); // tuşlar tekrar tamamen serbest
            _overlay.Hide();                    // çizimler silinmez, sadece gizlenir
            UpdateBarVisibility();
        }

        UpdateBorder();
        RefreshUi();
        ShowHotkeyFailures();
    }

    void SetPanelOpen(bool open)
    {
        if (_panelOpen == open) return;

        if (!open)
        {
            CancelCapture();
            SaveSettings();
        }

        if (open && !_barVisible)
        {
            _barVisible = true; // gizli çubukta ayar açılırsa çubuğu göster
            UpdateBarVisibility();
        }

        _panelOpen = open;

        // İçeriği pencere büyümeden önce hazırla
        if (open)
        {
            _panel.RefreshShortcuts();
            _panel.SyncValues();
        }

        // Çubuk bir an titremesin diye: önce son şekil (bölge), sonra boyut, en son panelin görünürlüğü
        SuspendLayout();
        if (open)
        {
            UpdateRegion();
            Height = PanelTop + SettingsPanel.PanelHeight;
            _panel.Visible = true;
        }
        else
        {
            _panel.Visible = false;
            Height = Theme.BarHeight;
            UpdateRegion();
        }
        ResumeLayout(true);

        if (open) ShowHotkeyFailures();

        ApplyCapture(); // panel açıkken touchpad fare gibi çalışır
        UpdateBorder();
        RefreshUi();
    }

    /// <summary>Çubuğu (ve açıksa ayar panelini) gizler / gösterir. Çizim modunda da çalışır.</summary>
    void ToggleBarVisible()
    {
        if (_barVisible)
        {
            if (_panelOpen) SetPanelOpen(false); // panel açıkken fare serbest kalmasın
            _barVisible = false;
        }
        else
        {
            _barVisible = true;
        }
        UpdateBarVisibility();
    }

    void UpdateBarVisibility()
    {
        if (_barVisible && !Visible)
        {
            Show();
            BringToFront();
        }
        else if (!_barVisible && Visible)
        {
            Hide();
        }
    }

    void RefreshUi()
    {
        _bar.RefreshState(_controller.DrawMode, _panelOpen);
        if (_panelOpen) _panel.SyncValues();
    }

    /// <summary>Pencereyi yuvarlak köşeli yapar: çubuk, panel açıksa ikisi arasında boşluk bırakır.</summary>
    void UpdateRegion()
    {
        using var barPath = Theme.RoundRect(new RectangleF(0, 0, Width, Theme.BarHeight), 14);
        var region = new Region(barPath);
        if (_panelOpen)
        {
            using var panelPath = Theme.RoundRect(new RectangleF(0, PanelTop, Width, SettingsPanel.PanelHeight), 14);
            region.Union(panelPath);
        }
        Region?.Dispose();
        Region = region;
    }

    // ---------------- Ayarlar ----------------

    void SaveSettings()
    {
        _settings.CaptureFrom(_canvas, _controller);
        _settings.Save();
        AreaStore.Save(_controller.Area);
    }

    void ResetAll()
    {
        CancelCapture();
        _settings.ResetToDefaults();
        _settings.ApplyTo(_canvas, _controller);
        _controller.SetArea(DrawingArea.Default);
        _settings.Save();
        AreaStore.Save(_controller.Area);
        _hotkeys?.Apply();
        _panel.RefreshShortcuts();
        _panel.SyncValues();
        UpdateBorder();
        RefreshUi();
        ShowHotkeyFailures();
    }

    // ---------------- Kısayol atama ----------------

    void BeginCapture(ShortcutAction action)
    {
        CancelCapture();
        _panel.SetCapturing(action);
        _panel.ShowMessage("Yeni tuşa bas (iptal: Esc).", false);

        var capture = new KeyCapture();
        capture.Captured += sc =>
        {
            _capture = null;
            ResumeHotkeys();
            TryAssign(action, sc);
        };
        capture.Cancelled += () =>
        {
            _capture = null;
            ResumeHotkeys();
            _panel.SetCapturing(null);
            _panel.ShowDefaultMessage();
        };

        SuspendHotkeys(); // yakalanacak tuş kısayol olarak yutulmasın
        if (!capture.Start())
        {
            ResumeHotkeys();
            _panel.FlashError(action, "Tuş yakalama başlatılamadı.");
            return;
        }
        _capture = capture;
    }

    void SuspendHotkeys()
    {
        if (_hotkeys is not null) _hotkeys.Suspended = true;
    }

    void ResumeHotkeys()
    {
        if (_hotkeys is not null) _hotkeys.Suspended = false;
    }

    void CancelCapture()
    {
        _capture?.Dispose();
        _capture = null;
        ResumeHotkeys();
        _panel.SetCapturing(null);
    }

    void TryAssign(ShortcutAction action, Shortcut sc)
    {
        var info = ShortcutCatalog.Get(action);

        if (info.Global && !sc.HasModifier && !sc.IsFunctionKey)
        {
            _panel.FlashError(action, "Genel kısayollar için Ctrl, Alt veya Shift ile birlikte bir tuş seç (ya da bir F tuşu).");
            return;
        }

        if (_settings.FindConflict(action, sc) is { } other)
        {
            _panel.FlashError(action, $"{sc} zaten \"{ShortcutCatalog.Get(other).Label}\" için kullanılıyor.");
            return;
        }

        if (!sc.HasModifier && KeysMatch(sc.Key, (Keys)_settings.PenKeyCode))
        {
            _panel.FlashError(action, $"{sc} zaten \"Çizme tuşu\" olarak kullanılıyor.");
            return;
        }

        _settings.Set(action, sc);
        _settings.Save();
        _hotkeys?.Apply();
        _panel.RefreshShortcuts();
        RefreshUi();
        ShowHotkeyFailures();
    }

    // ---------------- Çizme tuşu atama (hassas mod) ----------------

    void BeginPenKeyCapture()
    {
        CancelCapture();
        _panel.SetPenKeyCapturing(true);
        _panel.ShowMessage("Çizme tuşu olarak kullanacağın tuşa bas, Shift gibi tek başına da olur (iptal: Esc).", false);

        var capture = new KeyCapture { SingleKey = true };
        capture.KeyCaptured += key =>
        {
            _capture = null;
            ResumeHotkeys();
            ApplyPenKey(key);
        };
        capture.Cancelled += () =>
        {
            _capture = null;
            ResumeHotkeys();
            _panel.SetPenKeyCapturing(false);
            _panel.ShowDefaultMessage();
        };

        SuspendHotkeys();
        if (!capture.Start())
        {
            ResumeHotkeys();
            _panel.SetPenKeyCapturing(false);
            _panel.ShowMessage("Tuş yakalama başlatılamadı.", true);
            return;
        }
        _capture = capture;
    }

    void ApplyPenKey(Keys key)
    {
        // Çizme tuşu, tek başına atanmış bir kısayolla çakışmasın
        foreach (var info in ShortcutCatalog.All)
        {
            var sc = _settings.Get(info.Action);
            if (!sc.HasModifier && KeysMatch(sc.Key, key))
            {
                _panel.SetPenKeyCapturing(false);
                _panel.ShowMessage($"{KeyNames.Friendly(key)} zaten \"{info.Label}\" için kullanılıyor.", true);
                return;
            }
        }

        _settings.PenKeyCode = (int)key;
        _settings.Save();
        _controller.PenKeyCode = (int)key;
        _panel.SetPenKeyCapturing(false);
        _panel.RefreshShortcuts();
        ShowHotkeyFailures(); // varsayılan mesajı geri getirir
    }

    void ShowHotkeyFailures()
    {
        if (_hotkeys is null) return;
        var failures = _hotkeys.Failures;
        if (failures.Count == 0)
        {
            _panel.ShowDefaultMessage();
            return;
        }
        var names = string.Join(", ", failures.Select(a => $"{ShortcutCatalog.Get(a).Label} ({_settings.Get(a)})"));
        _panel.ShowMessage("Kaydedilemeyen kısayol (başka program kullanıyor olabilir): " + names, true);
    }

    // ---------------- Ekran görüntüsü ----------------

    /// <summary>
    /// Ekranı (çizimler dahil) PNG olarak ayarlardaki klasöre kaydeder (varsayılan: Resimler/TouchpadTablet).
    /// Çubuk ve çerçeve görüntüde görünmesin diye kısa süre gizlenir. Sonuç ekranın altında bildirimle gösterilir.
    /// </summary>
    async void SaveScreenshot()
    {
        if (_savingShot) return;
        _savingShot = true;

        bool barWasVisible = Visible;
        bool borderWasVisible = _border.Visible;
        string message;
        bool failed = false;
        try
        {
            if (barWasVisible) Hide();
            if (borderWasVisible) _border.Hide();
            await Task.Delay(150); // Windows'un ekranı yenilemesi için kısa bekleme

            string dir = _settings.EffectiveScreenshotFolder;
            Directory.CreateDirectory(dir);
            string path = Path.Combine(dir, $"TouchpadTablet-{DateTime.Now:yyyyMMdd-HHmmss}.png");

            using (var bmp = ScreenCapture.Capture(Screen.PrimaryScreen!.Bounds))
                bmp.Save(path, ImageFormat.Png);

            message = "Ekran kaydedildi:\n" + path;
        }
        catch (Exception ex)
        {
            failed = true;
            message = "Ekran kaydedilemedi:\n" + ex.Message;
        }
        finally
        {
            if (borderWasVisible) _border.Show();
            if (barWasVisible)
            {
                Show();
                BringToFront();
            }
            _savingShot = false;
        }

        ToastForm.ShowToast(message, failed);
    }

    /// <summary>Ekran görüntüsü klasörünü seçtirir ve ayarlara kaydeder.</summary>
    void ChooseScreenshotFolder()
    {
        SuspendHotkeys(); // klasör penceresinde yazarken tuşlar yutulmasın
        try
        {
            string current = _settings.EffectiveScreenshotFolder;
            using var dialog = new FolderBrowserDialog
            {
                Description = "Ekran görüntülerinin kaydedileceği klasörü seç",
                UseDescriptionForTitle = true,
                ShowNewFolderButton = true,
                InitialDirectory = Directory.Exists(current)
                    ? current
                    : Environment.GetFolderPath(Environment.SpecialFolder.MyPictures)
            };

            // Sahip pencere en üstte olduğundan seçim penceresi de çizim katmanının üstünde açılır
            if (dialog.ShowDialog(this) == DialogResult.OK)
            {
                _settings.ScreenshotFolder = dialog.SelectedPath;
                _settings.Save();
            }
        }
        finally
        {
            ResumeHotkeys();
        }
        _panel.RefreshFolder();
    }

    // ---------------- Alan ----------------

    void SelectArea()
    {
        if (_selectingArea) return; // zaten seçim ekranı açık
        _selectingArea = true;

        try
        {
            CancelCapture();
            bool wasEnabled = _controller.Enabled;
            _controller.SetEnabled(false); // seçim sırasında normal fare çalışsın
            _border.Hide();                // eski çerçeve seçimi karıştırmasın

            var max = AreaLimits.GetMaxFractions(_controller.Pad);
            using (var selection = new SelectionForm(max.W, max.H, BuildLimitHint()))
            {
                if (selection.ShowDialog() == DialogResult.OK && selection.Result is DrawingArea area)
                {
                    _controller.SetArea(area);
                    AreaStore.Save(_controller.Area);
                    SyncAreaScaleFromArea(); // sürgü, seçilen alanın boyutunu göstersin
                }
            }

            _controller.SetEnabled(wasEnabled);
        }
        finally
        {
            _selectingArea = false;
        }

        UpdateBorder();
        RefreshUi();
    }

    /// <summary>"Çizim alanı genişliği" sürgüsü değişti: seçili alanı büyüt/küçült.</summary>
    void OnAreaLimitChanged()
    {
        _controller.ApplyAreaLimit();
        SyncAreaScaleFromArea(); // ekrana sığmıyorsa değeri gerçek boyuta çek
        UpdateBorder();
        RefreshUi();
    }

    /// <summary>
    /// "Çizim alanı genişliği" değerini seçili alanın gerçek boyutuna eşitler
    /// (touchpad'e göre yüzde, yukarı yuvarlanır). Böylece sürgü her zaman alanın boyutunu gösterir
    /// ve sonraki seçimde en fazla bu kadar büyük alan seçilebilir.
    /// </summary>
    void SyncAreaScaleFromArea()
    {
        if (AreaLimits.GetScaleOf(_controller.Area, _controller.Pad) is not double scale) return;
        int percent = Math.Clamp((int)Math.Ceiling((scale - 1) * 100 - 0.001), 0, 200);
        AreaLimits.MaxAreaScale = 1 + percent / 100.0;
    }

    /// <summary>Çerçeveyi ve beyaz tahta bölgesini güncel alana ayarlar. Çerçeve çizim modunda veya ayarlar açıkken görünür.</summary>
    void UpdateBorder()
    {
        _border.SetArea(_controller.Area);
        _border.SetActive(_controller.Enabled);

        var a = _controller.Area;
        var size = _canvas.Size;
        _canvas.SetBoardBounds(new Rectangle(
            (int)Math.Round(a.X * size.Width), (int)Math.Round(a.Y * size.Height),
            (int)Math.Round(a.Width * size.Width), (int)Math.Round(a.Height * size.Height)));

        bool want = _shown && _showBorder && (_controller.DrawMode || _panelOpen);
        if (want)
        {
            if (!_border.Visible)
            {
                _border.Show();
                if (Visible) BringToFront(); // çubuk her zaman çerçevenin üstünde kalsın (çizim kapalıyken de)
            }
        }
        else if (_border.Visible)
        {
            _border.Hide();
        }
    }

    static bool KeysMatch(Keys a, Keys b)
    {
        if (a == b) return true;
        static Keys Normalize(Keys k) => k switch
        {
            Keys.LShiftKey or Keys.RShiftKey => Keys.ShiftKey,
            Keys.LControlKey or Keys.RControlKey => Keys.ControlKey,
            Keys.LMenu or Keys.RMenu => Keys.Menu,
            _ => k
        };
        return Normalize(a) == Normalize(b);
    }

    static Icon LoadAppIcon(Size targetSize)
    {
        try
        {
            using var stream = typeof(MainForm).Assembly.GetManifestResourceStream("TouchpadTablet.logo.ico");
            if (stream is not null)
                return new Icon(stream, targetSize);
        }
        catch
        {
            // Gömülü simge yüklenemezse varsayılan sistem simgesine dön
        }
        return (Icon)SystemIcons.Application.Clone();
    }

    string BuildLimitHint()
    {
        var max = AreaLimits.GetMaxSizeMm(_controller.Pad);
        if (max is null)
            return "Touchpad boyutu okunamadı, alan boyutu sınırsız.";
        return $"Maksimum alan: {max.Value.W:F0} x {max.Value.H:F0} mm";
    }
}