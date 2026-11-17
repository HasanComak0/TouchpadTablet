using TouchpadTablet.Core;

namespace TouchpadTablet.UI;

/// <summary>Ekranı karartıp fareyle dikdörtgen seçtiren tam ekran pencere.</summary>
public sealed class SelectionForm : Form
{
    readonly double _maxW, _maxH;
    readonly string _hint;
    readonly Font _font = new("Segoe UI", 20, FontStyle.Bold);

    Point _start;
    Rectangle _rect;
    bool _dragging;

    /// <summary>Seçilen alan (ekran oranı olarak). İptal edilirse null.</summary>
    public DrawingArea? Result { get; private set; }

    /// <param name="maxW">İzin verilen en büyük genişlik (ekran oranı).</param>
    /// <param name="maxH">İzin verilen en büyük yükseklik (ekran oranı).</param>
    /// <param name="hint">Ekranda gösterilecek sınır bilgisi.</param>
    public SelectionForm(double maxW, double maxH, string hint)
    {
        _maxW = maxW;
        _maxH = maxH;
        _hint = hint;

        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        Bounds = Screen.PrimaryScreen!.Bounds;
        TopMost = true;
        ShowInTaskbar = false;
        BackColor = Color.Black;
        Opacity = 0.40;
        Cursor = Cursors.Cross;
        DoubleBuffered = true;
        KeyPreview = true;
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        Activate();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Escape) DialogResult = DialogResult.Cancel;
        base.OnKeyDown(e);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left) return;
        _start = e.Location;
        _rect = Rectangle.Empty;
        _dragging = true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (!_dragging) return;

        // Sürükleme, touchpad boyutundan büyük olamaz
        int maxPxW = (int)(_maxW * ClientSize.Width);
        int maxPxH = (int)(_maxH * ClientSize.Height);
        int dx = Math.Clamp(e.X - _start.X, -maxPxW, maxPxW);
        int dy = Math.Clamp(e.Y - _start.Y, -maxPxH, maxPxH);

        int endX = Math.Clamp(_start.X + dx, 0, ClientSize.Width);
        int endY = Math.Clamp(_start.Y + dy, 0, ClientSize.Height);

        _rect = Rectangle.FromLTRB(
            Math.Min(_start.X, endX), Math.Min(_start.Y, endY),
            Math.Max(_start.X, endX), Math.Max(_start.Y, endY));
        Invalidate();
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        if (!_dragging) return;
        _dragging = false;

        if (_rect.Width < 20 || _rect.Height < 20) // çok küçükse yoksay
        {
            Invalidate();
            return;
        }

        Result = new DrawingArea(
            (double)_rect.X / ClientSize.Width, (double)_rect.Y / ClientSize.Height,
            (double)_rect.Width / ClientSize.Width, (double)_rect.Height / ClientSize.Height);
        DialogResult = DialogResult.OK;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.DrawString("Yazı alanını fareyle sürükleyerek seç   |   İptal: Esc",
            _font, Brushes.White, 40, 40);
        e.Graphics.DrawString(_hint, _font, Brushes.Yellow, 40, 90);

        if (_rect.Width > 0 && _rect.Height > 0)
        {
            e.Graphics.FillRectangle(Brushes.White, _rect);
            using var pen = new Pen(Color.Cyan, 4);
            e.Graphics.DrawRectangle(pen, _rect);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _font.Dispose();
        base.Dispose(disposing);
    }
}
