using System.Drawing.Drawing2D;

namespace TouchpadTablet.UI;

/// <summary>Özel çizimli kontrollerin ortak tabanı (titremesiz, şeffaf zeminli).</summary>
internal abstract class FlatControl : Control
{
    protected const TextFormatFlags LeftFlags =
        TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter | TextFormatFlags.Left;

    protected const TextFormatFlags CenterFlags =
        TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter;

    protected bool Hover { get; private set; }

    protected FlatControl()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                 ControlStyles.SupportsTransparentBackColor, true);
        SetStyle(ControlStyles.Selectable, false);
        BackColor = Color.Transparent;
        Cursor = Cursors.Hand;
        TabStop = false;
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        Hover = true;
        Invalidate();
        base.OnMouseEnter(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        Hover = false;
        Invalidate();
        base.OnMouseLeave(e);
    }

    protected static int MeasureWidth(string text, Font font) =>
        string.IsNullOrEmpty(text) ? 0 : TextRenderer.MeasureText(text, font, Size.Empty, LeftFlags).Width;
}

/// <summary>Yazı + isteğe bağlı kısayol rozeti olan yuvarlak köşeli düğme.</summary>
internal sealed class BarButton : FlatControl
{
    string _keyHint = "";
    bool _active, _dimmed;

    public BarButton()
    {
        Height = 34;
    }

    public bool Active
    {
        get => _active;
        set { if (_active == value) return; _active = value; Invalidate(); }
    }

    public bool Dimmed
    {
        get => _dimmed;
        set { if (_dimmed == value) return; _dimmed = value; Invalidate(); }
    }

    public string KeyHint
    {
        get => _keyHint;
        set { if (_keyHint == value) return; _keyHint = value; FitWidth(); Invalidate(); }
    }

    protected override void OnTextChanged(EventArgs e)
    {
        base.OnTextChanged(e);
        FitWidth();
        Invalidate();
    }

    int KeyWidth => MeasureWidth(_keyHint, Theme.UiMono) + 10;

    void FitWidth()
    {
        int tw = MeasureWidth(Text, Theme.UiFont);
        int kw = _keyHint.Length > 0 ? KeyWidth + 6 : 0;
        Width = 22 + tw + kw;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        Color fill = _active ? Theme.Accent : Hover ? Theme.BtnHover : Theme.Btn;
        Color border = _active ? Theme.Accent : Theme.Border;
        using (var path = Theme.RoundRect(new RectangleF(0.5f, 0.5f, Width - 1, Height - 1), 8))
        {
            using var brush = new SolidBrush(fill);
            using var pen = new Pen(border);
            g.FillPath(brush, path);
            g.DrawPath(pen, path);
        }

        Color dark = Color.FromArgb(17, 17, 17);
        Color fg = _active ? dark : _dimmed ? Theme.Muted : Theme.Text;
        int tw = MeasureWidth(Text, Theme.UiFont);
        TextRenderer.DrawText(g, Text, Theme.UiFont, new Rectangle(11, 0, tw + 4, Height), fg, LeftFlags);

        if (_keyHint.Length > 0)
        {
            var chip = new RectangleF(11 + tw + 6, (Height - 18) / 2f, KeyWidth, 18);
            using (var cp = Theme.RoundRect(chip, 4))
            using (var cb = new SolidBrush(Color.FromArgb(_active ? 40 : 120, 0, 0, 0)))
                g.FillPath(cb, cp);
            TextRenderer.DrawText(g, _keyHint, Theme.UiMono, Rectangle.Round(chip), _active ? dark : Theme.Text, CenterFlags);
        }
    }
}

/// <summary>Yuvarlak renk düğmesi (üzerinde kısayol tuşu yazar).</summary>
internal sealed class SwatchButton : FlatControl
{
    bool _selected;
    string _number = "";

    public SwatchButton()
    {
        Size = new Size(38, 38);
    }

    public Color Fill { get; set; } = Color.Black;

    public bool Selected
    {
        get => _selected;
        set { if (_selected == value) return; _selected = value; Invalidate(); }
    }

    public string Number
    {
        get => _number;
        set { if (_number == value) return; _number = value; Invalidate(); }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        var circle = new RectangleF(4, 4, 30, 30);
        using (var brush = new SolidBrush(Fill)) g.FillEllipse(brush, circle);
        using (var white = new Pen(Color.White, 2f)) g.DrawEllipse(white, 5, 5, 28, 28);
        if (_selected)
            using (var ring = new Pen(Theme.Accent, 3f)) g.DrawEllipse(ring, 1.5f, 1.5f, 35, 35);

        if (_number.Length > 0)
            TextRenderer.DrawText(g, _number, Theme.UiBold, Rectangle.Round(circle), Color.White, CenterFlags);
    }
}

/// <summary>"Çizim açık/kapalı" rozeti: durum noktası, yazı ve altında küçük kısayol rozeti.</summary>
internal sealed class StatusBadge : FlatControl
{
    bool _on;
    string _text = "";
    string _hint = "";

    public StatusBadge()
    {
        Height = 40;
    }

    public bool On
    {
        get => _on;
        set { if (_on == value) return; _on = value; Invalidate(); }
    }

    public string Label
    {
        get => _text;
        set { if (_text == value) return; _text = value; Fit(); Invalidate(); }
    }

    public string KeyHint
    {
        get => _hint;
        set { if (_hint == value) return; _hint = value; Fit(); Invalidate(); }
    }

    int HintWidth => MeasureWidth(_hint, Theme.UiMono) + 10;

    void Fit()
    {
        Width = Math.Max(16 + MeasureWidth(_text, Theme.UiBold), 16 + HintWidth) + 6;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        Color c = _on ? Theme.Green : Theme.Muted;
        using (var dot = new SolidBrush(c)) g.FillEllipse(dot, 3, 7, 8, 8);
        TextRenderer.DrawText(g, _text, Theme.UiBold,
            new Rectangle(16, 0, MeasureWidth(_text, Theme.UiBold) + 4, 22), c, LeftFlags);

        if (_hint.Length > 0)
        {
            var chip = new RectangleF(16, 23, HintWidth, 14);
            using (var cp = Theme.RoundRect(chip, 4))
            using (var cb = new SolidBrush(Color.FromArgb(120, 0, 0, 0)))
                g.FillPath(cb, cp);
            TextRenderer.DrawText(g, _hint, Theme.UiMono, Rectangle.Round(chip), Theme.Text, CenterFlags);
        }
    }
}

/// <summary>Sürgü: fareyle sürüklenir. Odak almaz, pencereyi aktif etmez.</summary>
internal sealed class Slider : FlatControl
{
    const float ThumbR = 7f;
    readonly int _min, _max, _step;
    int _value;
    bool _drag;

    public event Action<int>? ValueChanged;
    public event Action? DragCompleted;

    public Slider(int min, int max, int step, int value, int width)
    {
        _min = min;
        _max = max;
        _step = Math.Max(1, step);
        _value = Math.Clamp(value, min, max);
        Size = new Size(width, 24);
    }

    public int Value => _value;

    /// <summary>Olay üretmeden değeri günceller (başka yerden senkronize ederken).</summary>
    public void SetValueSilently(int value)
    {
        value = Math.Clamp(value, _min, _max);
        if (value == _value) return;
        _value = value;
        Invalidate();
    }

    void SetFromX(int x)
    {
        double t = Math.Clamp((x - ThumbR) / (Width - 2 * ThumbR), 0, 1);
        int v = _min + (int)Math.Round(t * (_max - _min) / _step) * _step;
        v = Math.Clamp(v, _min, _max);
        if (v == _value) return;
        _value = v;
        Invalidate();
        ValueChanged?.Invoke(v);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left) return;
        _drag = true;
        Capture = true;
        SetFromX(e.X);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_drag) SetFromX(e.X);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (!_drag) return;
        _drag = false;
        Capture = false;
        DragCompleted?.Invoke();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        float cy = Height / 2f;
        float x0 = ThumbR, x1 = Width - ThumbR;
        float t = _max == _min ? 0f : (float)(_value - _min) / (_max - _min);
        float tx = x0 + t * (x1 - x0);

        using (var track = new Pen(Color.FromArgb(58, 63, 74), 4f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            g.DrawLine(track, x0, cy, x1, cy);
        using (var fill = new Pen(Theme.Accent, 4f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            g.DrawLine(fill, x0, cy, tx, cy);
        using (var thumb = new SolidBrush(Color.White))
            g.FillEllipse(thumb, tx - ThumbR, cy - ThumbR, ThumbR * 2, ThumbR * 2);
    }
}

/// <summary>Ayarlardaki kısayol tuşu düğmesi: tıklanınca yeni tuş beklenir.</summary>
internal sealed class KeyButton : FlatControl
{
    public enum KeyState { Normal, Capturing, Error }

    KeyState _state;
    string _keyText = "";

    /// <summary>Sağ kenarın üst kontroldeki konumu; genişlik değişse de sağa hizalı kalır.</summary>
    public int AnchorRight { get; set; }

    public KeyButton()
    {
        Height = 26;
    }

    public string KeyText
    {
        get => _keyText;
        set { _keyText = value; Fit(); Invalidate(); }
    }

    public KeyState State
    {
        get => _state;
        set { if (_state == value) return; _state = value; Fit(); Invalidate(); }
    }

    string Shown => _state == KeyState.Capturing ? "Tuşa bas…" : _keyText;

    void Fit()
    {
        int w = Math.Max(34, MeasureWidth(Shown, Theme.UiMono) + 20);
        int right = AnchorRight > 0 ? AnchorRight : Left + Width;
        Width = w;
        Left = right - w;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        Color border = _state == KeyState.Capturing ? Theme.Accent : _state == KeyState.Error ? Theme.Danger : Theme.Border;
        Color fg = _state == KeyState.Capturing ? Theme.Accent : _state == KeyState.Error ? Theme.Danger : Theme.Text;

        using (var path = Theme.RoundRect(new RectangleF(0.5f, 0.5f, Width - 1, Height - 1), 7))
        {
            using var brush = new SolidBrush(Hover ? Theme.BtnHover : Theme.Btn);
            using var pen = new Pen(border);
            g.FillPath(brush, path);
            g.DrawPath(pen, path);
        }
        TextRenderer.DrawText(g, Shown, Theme.UiMono, new Rectangle(0, 0, Width, Height), fg, CenterFlags);
    }
}

/// <summary>Açık/kapalı anahtarı.</summary>
internal sealed class ToggleSwitch : FlatControl
{
    bool _checked;

    public event Action<bool>? CheckedChanged;

    public ToggleSwitch()
    {
        Size = new Size(46, 24);
    }

    public bool Checked => _checked;

    /// <summary>Olay üretmeden durumu günceller (başka yerden senkronize ederken).</summary>
    public void SetCheckedSilently(bool value)
    {
        if (_checked == value) return;
        _checked = value;
        Invalidate();
    }

    protected override void OnClick(EventArgs e)
    {
        base.OnClick(e);
        _checked = !_checked;
        Invalidate();
        CheckedChanged?.Invoke(_checked);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        using (var path = Theme.RoundRect(new RectangleF(0.5f, 2.5f, Width - 1, Height - 5), (Height - 5) / 2f))
        {
            using var brush = new SolidBrush(_checked ? Theme.Accent : Theme.Btn);
            using var pen = new Pen(_checked ? Theme.Accent : Theme.Border);
            g.FillPath(brush, path);
            g.DrawPath(pen, path);
        }

        float d = Height - 8;
        float x = _checked ? Width - d - 4 : 4;
        using var thumb = new SolidBrush(_checked ? Color.FromArgb(17, 17, 17) : Color.White);
        g.FillEllipse(thumb, x, 4, d, d);
    }
}