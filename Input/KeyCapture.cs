using TouchpadTablet.Core;
using TouchpadTablet.UI;
using Shortcut = TouchpadTablet.Core.Shortcut; // System.Windows.Forms.Shortcut ile karışmasın

namespace TouchpadTablet.Input;

/// <summary>
/// Kısayol atamak için bir sonraki tuş kombinasyonunu yakalar. Küçük bir pencere açar ve tuşu
/// normal pencere mesajlarıyla alır (sistem genelinde klavye dinleme yoktur). Esc veya başka yere
/// tıklamak iptal eder.
/// </summary>
public sealed class KeyCapture : IDisposable
{
    KeyCaptureForm? _form;

    /// <summary>true ise Ctrl/Alt/Shift dahil herhangi bir tek tuşu yakalar (çizme tuşu seçimi için).</summary>
    public bool SingleKey { get; init; }

    public event Action<Shortcut>? Captured;
    public event Action<Keys>? KeyCaptured;
    public event Action? Cancelled;

    public bool Start()
    {
        var form = new KeyCaptureForm(SingleKey);
        form.ShortcutCaptured += sc => Complete(form, () => Captured?.Invoke(sc));
        form.KeyCaptured += key => Complete(form, () => KeyCaptured?.Invoke(key));
        form.Cancelled += () => Complete(form, () => Cancelled?.Invoke());

        _form = form;
        form.Show();
        return true;
    }

    void Complete(KeyCaptureForm form, Action raise)
    {
        if (_form != form) return; // iptal edilmiş/eskimiş
        _form = null;
        raise();
    }

    public void Dispose()
    {
        var form = _form;
        _form = null;
        form?.Abort();
    }
}