using TouchpadTablet.Core;
using TouchpadTablet.Ink;

namespace TouchpadTablet.UI;

/// <summary>Ekranın üstündeki ana çubuk: durum, renkler, kalem/silgi sürgüleri, araçlar, ayarlar düğmesi.</summary>
internal sealed class TopBar : UserControl
{
    readonly AppSettings _s;
    readonly DrawingCanvas _canvas;
    readonly TabletController _ctl;

    readonly StatusBadge _badge = new();
    readonly SwatchButton[] _swatches = new SwatchButton[DrawingCanvas.Palette.Length];
    readonly Label _penLabel, _eraserLabel, _penValue, _eraserValue;
    readonly Slider _pen, _eraser;
    readonly BarButton _line = new() { Text = "Çizgi" };
    readonly BarButton _marker = new() { Text = "Marker" };
    readonly BarButton _eraserBtn = new() { Text = "Silgi" };
    readonly BarButton _undo = new() { Text = "Geri" };
    readonly BarButton _redo = new() { Text = "İleri" };
    readonly BarButton _clear = new() { Text = "Temizle" };
    readonly BarButton _board = new() { Text = "Tahta" };
    readonly BarButton _hover = new() { Text = "Hassas" };
    readonly BarButton _settings = new() { Text = "Ayarlar ▼" };

    public event Action? DrawToggleRequested;
    public event Action? SettingsToggleRequested;

    /// <summary>Bir ayar kalıcı hale geldi (kaydedilmeli).</summary>
    public event Action? Committed;

    public TopBar(AppSettings settings, DrawingCanvas canvas, TabletController controller, int width)
    {
        _s = settings;
        _canvas = canvas;
        _ctl = controller;

        AutoScaleMode = AutoScaleMode.None;
        DoubleBuffered = true;
        BackColor = Theme.Bar;
        Size = new Size(width, Theme.BarHeight);

        _badge.Click += (_, _) => DrawToggleRequested?.Invoke();

        for (int i = 0; i < _swatches.Length; i++)
        {
            int index = i;
            _swatches[i] = new SwatchButton { Fill = DrawingCanvas.Palette[i].Color };
            _swatches[i].Click += (_, _) => _canvas.SelectColor(index);
        }

        _penLabel = MakeLabel("Kalem");
        _eraserLabel = MakeLabel("Silgi");
        _penValue = MakeValue();
        _eraserValue = MakeValue();

        _pen = new Slider(1, 24, 1, canvas.Thickness, 84);
        _pen.ValueChanged += v => _canvas.SetThickness(v);
        _pen.DragCompleted += () => Committed?.Invoke();

        _eraser = new Slider(8, 80, 1, canvas.EraserWidth, 84);
        _eraser.ValueChanged += v => _canvas.SetEraserWidth(v);
        _eraser.DragCompleted += () => Committed?.Invoke();

        _line.Click += (_, _) => _canvas.ToggleLineMode();
        _marker.Click += (_, _) => _canvas.ToggleMarker();
        _eraserBtn.Click += (_, _) => _canvas.ToggleEraser();
        _undo.Click += (_, _) => _canvas.Undo();
        _redo.Click += (_, _) => _canvas.Redo();
        _clear.Click += (_, _) => _canvas.ClearAll();
        _board.Click += (_, _) => _canvas.ToggleWhiteboard();
        _hover.Click += (_, _) =>
        {
            _ctl.ToggleHoverMode();
            Committed?.Invoke();
        };
        _settings.Click += (_, _) => SettingsToggleRequested?.Invoke();

        Controls.Add(_badge);
        Controls.AddRange(_swatches);
        Controls.AddRange(new Control[]
        {
            _penLabel, _pen, _penValue, _eraserLabel, _eraser, _eraserValue,
            _line, _marker, _eraserBtn, _undo, _redo, _clear, _board, _hover, _settings
        });

        RefreshState(false, false);
    }

    static Label MakeLabel(string text) => new()
    {
        Text = text,
        AutoSize = true,
        ForeColor = Theme.Muted,
        Font = Theme.UiFont,
        BackColor = Color.Transparent
    };

    static Label MakeValue() => new()
    {
        AutoSize = false,
        Size = new Size(46, 18),
        TextAlign = ContentAlignment.MiddleLeft,
        ForeColor = Theme.Text,
        Font = Theme.UiBold,
        BackColor = Color.Transparent
    };

    string Hint(ShortcutAction action) => _s.Get(action).ToString();

    /// <summary>Çubuğun görünümünü güncel duruma göre yeniler.</summary>
    public void RefreshState(bool drawMode, bool panelOpen)
    {
        _badge.On = drawMode;
        _badge.Label = drawMode ? "Çizim açık" : "Çizim kapalı";
        _badge.KeyHint = Hint(ShortcutAction.DrawToggle);

        ShortcutAction[] colorActions = { ShortcutAction.ColorBlack, ShortcutAction.ColorBlue, ShortcutAction.ColorRed };
        for (int i = 0; i < _swatches.Length; i++)
        {
            _swatches[i].Selected = i == _canvas.ColorIndex && !_canvas.EraserMode && !_canvas.MarkerMode;
            string key = Hint(colorActions[i]);
            _swatches[i].Number = key.Length <= 2 ? key : "";
        }

        _pen.SetValueSilently(_canvas.Thickness);
        _penValue.Text = $"{_canvas.Thickness} px";
        _eraser.SetValueSilently(_canvas.EraserWidth);
        _eraserValue.Text = $"{_canvas.EraserWidth} px";

        _line.Active = _canvas.LineMode;
        _line.KeyHint = Hint(ShortcutAction.LineMode);
        _marker.Active = _canvas.MarkerMode;
        _marker.KeyHint = Hint(ShortcutAction.Marker);
        _eraserBtn.Active = _canvas.EraserMode;
        _eraserBtn.KeyHint = Hint(ShortcutAction.Eraser);
        _undo.Dimmed = _canvas.StrokeCount == 0;
        _undo.KeyHint = Hint(ShortcutAction.Undo);
        _redo.Dimmed = _canvas.RedoCount == 0;
        _redo.KeyHint = Hint(ShortcutAction.Redo);
        _clear.Dimmed = _canvas.StrokeCount == 0;
        _clear.KeyHint = Hint(ShortcutAction.Clear);
        _board.Active = _canvas.Whiteboard;
        _board.KeyHint = Hint(ShortcutAction.Whiteboard);
        _hover.Active = _ctl.HoverMode;
        _hover.KeyHint = Hint(ShortcutAction.Hover);

        _settings.Active = panelOpen;
        _settings.Text = panelOpen ? "Ayarlar ▲" : "Ayarlar ▼";
        _settings.KeyHint = Hint(ShortcutAction.Settings);

        LayoutItems();
    }

    void LayoutItems()
    {
        var buttons = new[] { _line, _marker, _eraserBtn, _undo, _redo, _clear, _board, _hover };

        // Sürgüler dışındaki her şeyin kapladığı genişlik
        int FixedWidth(bool labels) =>
            12 + _badge.Width + 12 + _swatches.Sum(sw => sw.Width) + 10
            + (labels ? _penLabel.Width + 6 + _eraserLabel.Width + 6 : 0)
            + 4 + _penValue.Width + 12 + 4 + _eraserValue.Width + 12
            + buttons.Sum(btn => btn.Width) + 4 * (buttons.Length - 1);

        // Sağdaki Ayarlar düğmesiyle çakışmasın
        int reserved = 12 + _settings.Width + 14;

        // Sürgüler çok daralacaksa "Kalem"/"Silgi" yazılarını gizle
        bool showLabels = (Width - reserved - FixedWidth(true)) / 2 >= 56;
        int available = Width - reserved - FixedWidth(showLabels);
        int sliderWidth = Math.Clamp(available / 2, 44, 96);
        _pen.Width = sliderWidth;
        _eraser.Width = sliderWidth;
        _penLabel.Visible = showLabels;
        _eraserLabel.Visible = showLabels;

        int x = 12;
        Place(_badge, ref x, 12);
        foreach (var sw in _swatches) Place(sw, ref x, 0);
        x += 10;
        if (showLabels) Place(_penLabel, ref x, 6);
        Place(_pen, ref x, 4);
        Place(_penValue, ref x, 12);
        if (showLabels) Place(_eraserLabel, ref x, 6);
        Place(_eraser, ref x, 4);
        Place(_eraserValue, ref x, 12);
        foreach (var btn in buttons)
            Place(btn, ref x, 4);

        _settings.Left = Width - 12 - _settings.Width;
        _settings.Top = (Height - _settings.Height) / 2;
    }

    void Place(Control c, ref int x, int gap)
    {
        c.Left = x;
        c.Top = (Height - c.Height) / 2;
        x += c.Width + gap;
    }
}