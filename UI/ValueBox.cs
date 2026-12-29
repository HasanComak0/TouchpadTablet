using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace TouchpadTablet.UI;

/// <summary>
/// Sürgünün yanındaki değer kutusu. Tek tıklayınca yerinde düzenlenir: sayı seçilir (uygulamanın sarı rengiyle),
/// yazılan sayı aralığın dışındaysa en yakın sınıra çekilir. Enter'a basmak ya da ekranın herhangi bir yerine
/// tıklamak (sağ/sol fark etmez) girilen değeri kaydeder. Esc eski değere döner.
/// </summary>
internal sealed class ValueBox : FlatControl
{
    const TextFormatFlags RightFlags =
        TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter | TextFormatFlags.Right;

    string _display = "";   // normalde gösterilen biçimli değer ("%40")
    string _edit = "";      // düzenleme sırasındaki metin ("40")
    bool _editing;
    bool _selectAll;
    int _caret;

    Form? _form;
    OutsideClickFilter? _filter;
    IntPtr _previousForeground;

    public int Min { get; set; }
    public int Max { get; set; }

    /// <summary>Düzenleme başlarken gösterilecek güncel değer.</summary>
    public Func<int>? GetValue { get; set; }

    /// <summary>Düzenleme sonunda (sınırlara çekilmiş) yeni değerle çağrılır. Değer değişmediyse çağrılmaz.</summary>
    public event Action<int>? ValueCommitted;

    /// <summary>Düzenleme başladı (true) / bitti (false). Kısayolları askıya almak için kullanılır.</summary>
    public event Action<bool>? EditingChanged;

    public ValueBox()
    {
        SetStyle(ControlStyles.Selectable, true); // klavye odağı alabilsin
        Cursor = Cursors.IBeam;
    }

    public string Display
    {
        get => _display;
        set
        {
            if (_display == value) return;
            _display = value;
            Invalidate();
        }
    }

    // ---------------- Düzenleme ----------------

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button == MouseButtons.Left && !_editing) BeginEdit();
    }

    void BeginEdit()
    {
        int current = GetValue?.Invoke() ?? 0;
        _edit = current.ToString(CultureInfo.InvariantCulture);
        _caret = _edit.Length;
        _selectAll = true;
        _editing = true;
        Invalidate();

        EditingChanged?.Invoke(true);

        // Çubuk normalde odak almaz (diğer uygulamayı bozmasın diye). Yazabilmek için geçici olarak odak verilir.
        _form = FindForm();
        if (_form is not null)
        {
            _previousForeground = Win.GetForegroundWindow();
            Win.AllowActivation(_form.Handle, true);
            Win.SetForegroundWindow(_form.Handle);
            _form.Deactivate += OnFormDeactivate;

            // Ekranda başka bir yere tıklanırsa değer kaydedilir
            _filter = new OutsideClickFilter(this);
            Application.AddMessageFilter(_filter);
        }
        Focus();
    }

    /// <summary>Düzenlemeyi bitirir. commit true ise yazılan değer (sınırlara çekilerek) kaydedilir.</summary>
    internal void EndEdit(bool commit)
    {
        if (!_editing) return;
        _editing = false;

        if (_filter is not null)
        {
            Application.RemoveMessageFilter(_filter);
            _filter = null;
        }

        int? result = commit ? ParseClamped() : null;

        if (_form is not null)
        {
            _form.Deactivate -= OnFormDeactivate;
            Win.AllowActivation(_form.Handle, false); // çubuk yine odak almayan haline döner

            // Odağı daha önce çalışılan uygulamaya geri ver
            if (Win.GetForegroundWindow() == _form.Handle &&
                _previousForeground != IntPtr.Zero && _previousForeground != _form.Handle)
                Win.SetForegroundWindow(_previousForeground);
            _form = null;
        }

        Invalidate();
        EditingChanged?.Invoke(false);

        if (result is int value && value != (GetValue?.Invoke() ?? int.MinValue))
            ValueCommitted?.Invoke(value);
    }

    void OnFormDeactivate(object? sender, EventArgs e) => EndEdit(true);

    /// <summary>Yazılan sayıyı okur ve aralığa çeker. Geçersizse null (eski değer kalır).</summary>
    int? ParseClamped()
    {
        var match = Regex.Match(_edit, @"-?\d+(?:[.,]\d+)?");
        if (!match.Success ||
            !double.TryParse(match.Value.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out double v))
            return null;

        // Aralığın dışındaysa en yakın sınıra çek, içindeyse aynen kullan
        return Math.Clamp((int)Math.Round(v), Min, Max);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (!_editing) return base.ProcessCmdKey(ref msg, keyData);

        var key = keyData & Keys.KeyCode;
        if (keyData == (Keys.Control | Keys.A))
        {
            _selectAll = true;
            Invalidate();
            return true;
        }

        switch (key)
        {
            case Keys.Enter:
                EndEdit(true);
                return true;

            case Keys.Escape:
                EndEdit(false);
                return true;

            case Keys.Back:
                if (_selectAll) { _edit = ""; _caret = 0; _selectAll = false; }
                else if (_caret > 0) { _edit = _edit.Remove(_caret - 1, 1); _caret--; }
                Invalidate();
                return true;

            case Keys.Delete:
                if (_selectAll) { _edit = ""; _caret = 0; _selectAll = false; }
                else if (_caret < _edit.Length) _edit = _edit.Remove(_caret, 1);
                Invalidate();
                return true;

            case Keys.Left:
                _caret = _selectAll ? 0 : Math.Max(0, _caret - 1);
                _selectAll = false;
                Invalidate();
                return true;

            case Keys.Right:
                _caret = _selectAll ? _edit.Length : Math.Min(_edit.Length, _caret + 1);
                _selectAll = false;
                Invalidate();
                return true;

            case Keys.Home:
                _caret = 0;
                _selectAll = false;
                Invalidate();
                return true;

            case Keys.End:
                _caret = _edit.Length;
                _selectAll = false;
                Invalidate();
                return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    protected override void OnKeyPress(KeyPressEventArgs e)
    {
        base.OnKeyPress(e);
        if (!_editing) return;

        char ch = e.KeyChar;
        bool isSign = ch is '-' or '+';
        bool isSep = ch is ',' or '.';
        if (char.IsDigit(ch) || isSign || isSep)
        {
            if (_selectAll) // seçiliyken yazmaya başlamak eski değerin yerine geçer
            {
                _edit = "";
                _caret = 0;
                _selectAll = false;
            }

            if (isSign && (_caret != 0 || _edit.Contains('-') || _edit.Contains('+')))
            {
                e.Handled = true;
                return;
            }
            if (isSep && (_edit.Contains(',') || _edit.Contains('.')))
            {
                e.Handled = true;
                return;
            }

            if (_edit.Length < 9)
            {
                _edit = _edit.Insert(_caret, ch.ToString());
                _caret++;
            }
            Invalidate();
        }
        e.Handled = true;
    }

    // ---------------- Çizim ----------------

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;

        if (!_editing)
        {
            TextRenderer.DrawText(g, _display, Theme.UiBold, new Rectangle(0, 0, Width, Height), Theme.Text, RightFlags);
            return;
        }

        // Düzenleme kutusu: koyu zemin, sarı çerçeve
        using (var path = Theme.RoundRect(new RectangleF(0.5f, 0.5f, Width - 1, Height - 1), 5))
        {
            using var fill = new SolidBrush(Theme.Btn);
            using var pen = new Pen(Theme.Accent);
            g.FillPath(fill, path);
            g.DrawPath(pen, path);
        }

        var font = Theme.UiBold;
        int textWidth = MeasureWidth(_edit, font);
        int x = Math.Max(6, Width - 7 - textWidth);
        g.SetClip(new Rectangle(4, 2, Width - 8, Height - 4));

        if (_selectAll && _edit.Length > 0)
        {
            // Seçili metin: mavi yerine uygulamanın sarısı
            using var highlight = new SolidBrush(Theme.Accent);
            g.FillRectangle(highlight, x - 2, 3, textWidth + 4, Height - 6);
            TextRenderer.DrawText(g, _edit, font, new Rectangle(x, 0, textWidth + 4, Height),
                Color.FromArgb(17, 17, 17), LeftFlags);
        }
        else
        {
            TextRenderer.DrawText(g, _edit, font, new Rectangle(x, 0, textWidth + 4, Height), Theme.Text, LeftFlags);
            int caretX = x + MeasureWidth(_edit.Substring(0, _caret), font);
            using var caretPen = new Pen(Theme.Accent, 1.5f);
            g.DrawLine(caretPen, caretX, 4, caretX, Height - 4);
        }
        g.ResetClip();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && _editing) EndEdit(false);
        base.Dispose(disposing);
    }

    // ---------------- Yardımcılar ----------------

    /// <summary>Düzenleme sürerken, bu kutunun dışına yapılan her fare tıklamasında değeri kaydeder.</summary>
    sealed class OutsideClickFilter : IMessageFilter
    {
        const int WM_LBUTTONDOWN = 0x0201, WM_RBUTTONDOWN = 0x0204, WM_MBUTTONDOWN = 0x0207;
        const int WM_NCLBUTTONDOWN = 0x00A1, WM_NCRBUTTONDOWN = 0x00A4;

        readonly ValueBox _owner;

        public OutsideClickFilter(ValueBox owner) => _owner = owner;

        public bool PreFilterMessage(ref Message m)
        {
            if (m.Msg is WM_LBUTTONDOWN or WM_RBUTTONDOWN or WM_MBUTTONDOWN or WM_NCLBUTTONDOWN or WM_NCRBUTTONDOWN)
            {
                if (Control.FromHandle(m.HWnd) != _owner)
                    _owner.EndEdit(true);
            }
            return false; // tıklamanın normal işlemesine izin ver
        }
    }

    static class Win
    {
        const int GWL_EXSTYLE = -20;
        const long WS_EX_NOACTIVATE = 0x08000000L;

        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
        static extern IntPtr GetWindowLongPtr(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
        static extern IntPtr SetWindowLongPtr(IntPtr hWnd, int nIndex, IntPtr value);

        [DllImport("user32.dll")]
        public static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        public static extern bool SetForegroundWindow(IntPtr hWnd);

        /// <summary>Pencerenin "tıklayınca odak alma" yasağını geçici olarak kaldırır / geri koyar.</summary>
        public static void AllowActivation(IntPtr hwnd, bool allow)
        {
            long style = GetWindowLongPtr(hwnd, GWL_EXSTYLE).ToInt64();
            style = allow ? style & ~WS_EX_NOACTIVATE : style | WS_EX_NOACTIVATE;
            SetWindowLongPtr(hwnd, GWL_EXSTYLE, new IntPtr(style));
        }
    }
}
