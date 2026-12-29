using TouchpadTablet.Core;
using Shortcut = TouchpadTablet.Core.Shortcut; // System.Windows.Forms.Shortcut ile karışmasın
using static TouchpadTablet.Native.KeyboardNative;

namespace TouchpadTablet.UI;

/// <summary>
/// Kısayol atarken açılan küçük pencere. Odağı kendisi alır ve tuşu normal pencere mesajlarıyla yakalar,
/// bu yüzden klavyeyi sistem genelinde dinleyen bir kanca (hook) gerekmez.
/// </summary>
internal sealed class KeyCaptureForm : Form
{
    readonly bool _single;
    readonly Font _titleFont = new("Segoe UI", 12f, FontStyle.Bold);
    bool _done;

    public event Action<Shortcut>? ShortcutCaptured;
    public event Action<Keys>? KeyCaptured;
    public event Action? Cancelled;

    /// <param name="single">true ise Shift/Ctrl/Alt dahil tek bir tuşu yakalar (çizme tuşu için).</param>
    public KeyCaptureForm(bool single)
    {
        _single = single;

        AutoScaleMode = AutoScaleMode.None;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        TopMost = true;
        BackColor = Theme.Bar;
        Size = new Size(460, 120);

        var screen = Screen.PrimaryScreen!.Bounds;
        Location = new Point(screen.Left + (screen.Width - Width) / 2, screen.Top + 140);

        Controls.Add(new Label
        {
            AutoSize = false,
            Bounds = new Rectangle(20, 22, 420, 40),
            TextAlign = ContentAlignment.MiddleCenter,
            Font = _titleFont,
            ForeColor = Theme.Text,
            BackColor = Color.Transparent,
            Text = single
                ? "Çizme tuşu olarak kullanacağın tuşa bas"
                : "Yeni kısayol tuşuna bas"
        });
        Controls.Add(new Label
        {
            AutoSize = false,
            Bounds = new Rectangle(20, 66, 420, 36),
            TextAlign = ContentAlignment.MiddleCenter,
            Font = Theme.UiFont,
            ForeColor = Theme.Muted,
            BackColor = Color.Transparent,
            Text = single
                ? "Shift gibi tek başına tuşlar da olur. İptal: Esc"
                : "Ctrl / Alt / Shift ile birlikte olabilir. İptal: Esc"
        });
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        Activate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        using var pen = new Pen(Theme.Accent, 2f);
        e.Graphics.DrawRectangle(pen, 1, 1, Width - 3, Height - 3);
    }

    /// <summary>Başka yere tıklanırsa veya pencere değişirse yakalama iptal olur.</summary>
    protected override void OnDeactivate(EventArgs e)
    {
        base.OnDeactivate(e);
        if (!_done) Finish(() => Cancelled?.Invoke());
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (_done) return true;

        var key = keyData & Keys.KeyCode;

        if (key == Keys.Escape)
        {
            Finish(() => Cancelled?.Invoke());
            return true;
        }

        if (_single)
        {
            Finish(() => KeyCaptured?.Invoke(key));
            return true;
        }

        if (IsModifier(key)) return true; // asıl tuşu bekle

        var shortcut = new Shortcut(key,
            (keyData & Keys.Control) != 0, (keyData & Keys.Alt) != 0, (keyData & Keys.Shift) != 0);
        Finish(() => ShortcutCaptured?.Invoke(shortcut));
        return true;
    }

    /// <summary>Olay üretmeden kapatır.</summary>
    public void Abort()
    {
        _done = true;
        Close();
    }

    void Finish(Action raise)
    {
        _done = true;
        Close();
        raise();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _titleFont.Dispose();
        base.Dispose(disposing);
    }
}