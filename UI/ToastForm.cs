namespace TouchpadTablet.UI;

/// <summary>Ekranın altında kısa süre görünen bildirim (kaydedildi / hata). Odak almaz.</summary>
internal sealed class ToastForm : Form
{
    static ToastForm? _current;

    readonly System.Windows.Forms.Timer _timer = new();
    readonly string _message;
    readonly Color _accent;

    ToastForm(string message, bool error, int durationMs)
    {
        _message = message;
        _accent = error ? Theme.Danger : Theme.Green;

        AutoScaleMode = AutoScaleMode.None;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        TopMost = true;
        BackColor = Theme.Bar;
        DoubleBuffered = true;

        var flags = TextFormatFlags.WordBreak | TextFormatFlags.NoPadding;
        var text = TextRenderer.MeasureText(message, Theme.UiFont, new Size(720, 0), flags);
        Size = new Size(Math.Min(760, text.Width + 48), text.Height + 32);

        var screen = Screen.PrimaryScreen!.Bounds;
        Location = new Point(screen.Left + (screen.Width - Width) / 2, screen.Bottom - Height - 90);

        using (var path = Theme.RoundRect(new RectangleF(0, 0, Width, Height), 12))
            Region = new Region(path);

        _timer.Interval = durationMs;
        _timer.Tick += (_, _) => Close();
        _timer.Start();
    }

    /// <summary>Bildirimi gösterir ve kendiliğinden kapatır.</summary>
    public static void ShowToast(string message, bool error = false, int durationMs = 3500)
    {
        _current?.Close();
        _current = new ToastForm(message, error, durationMs);
        _current.Show();
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= 0x00000080;  // WS_EX_TOOLWINDOW
            cp.ExStyle |= 0x08000000;  // WS_EX_NOACTIVATE
            return cp;
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;

        using (var path = Theme.RoundRect(new RectangleF(1, 1, Width - 3, Height - 3), 11))
        using (var pen = new Pen(_accent, 2f))
            g.DrawPath(pen, path);

        TextRenderer.DrawText(g, _message, Theme.UiFont, new Rectangle(24, 16, Width - 48, Height - 32),
            Theme.Text, TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            if (_current == this) _current = null;
            _timer.Dispose();
        }
        base.Dispose(disposing);
    }
}
