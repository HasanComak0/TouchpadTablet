using System.Runtime.InteropServices;
using TouchpadTablet.Core;
using Shortcut = TouchpadTablet.Core.Shortcut; // System.Windows.Forms.Shortcut ile karışmasın
using static TouchpadTablet.Native.KeyboardNative;
using static TouchpadTablet.Native.NativeMethods;

namespace TouchpadTablet.Input;

/// <summary>
/// Tek seferlik tuş yakalama: bir sonraki tuş kombinasyonunu (Ctrl/Alt/Shift dahil) yakalar.
/// Pencere odağı gerekmez (düşük seviyeli klavye hook'u). Esc iptal eder.
/// </summary>
public sealed class KeyCapture : IDisposable
{
    readonly LowLevelMouseProc _proc; // aynı imza: (nCode, wParam, lParam)
    readonly SynchronizationContext? _ui = SynchronizationContext.Current;
    IntPtr _hook = IntPtr.Zero;
    bool _done;

    public event Action<Shortcut>? Captured;
    public event Action? Cancelled;

    /// <summary>true ise Ctrl/Alt/Shift dahil herhangi bir tek tuşu yakalar (çizme tuşu seçimi için).</summary>
    public bool SingleKey { get; init; }

    public event Action<Keys>? KeyCaptured;

    public KeyCapture()
    {
        _proc = Callback;
    }

    public bool Start()
    {
        _hook = SetWindowsHookEx(WH_KEYBOARD_LL, _proc, GetModuleHandle(null), 0);
        return _hook != IntPtr.Zero;
    }

    IntPtr Callback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0 && !_done)
        {
            int msg = (int)wParam;
            if (msg == WM_KEYDOWN || msg == WM_SYSKEYDOWN)
            {
                var vk = (Keys)Marshal.ReadInt32(lParam, 0);

                if (SingleKey)
                {
                    _done = true;
                    if (vk == Keys.Escape) Post(() => Cancelled?.Invoke());
                    else Post(() => KeyCaptured?.Invoke(vk));
                    return (IntPtr)1;
                }

                if (!IsModifier(vk))
                {
                    _done = true;
                    if (vk == Keys.Escape)
                    {
                        Post(() => Cancelled?.Invoke());
                    }
                    else
                    {
                        var sc = new Shortcut(vk, IsDown(VK_CONTROL), IsDown(VK_MENU), IsDown(VK_SHIFT));
                        Post(() => Captured?.Invoke(sc));
                    }
                    return (IntPtr)1; // tuşu yut: başka uygulamaya gitmesin
                }
            }
        }
        return CallNextHookEx(_hook, nCode, wParam, lParam);
    }

    void Post(Action action)
    {
        if (_ui is not null)
        {
            _ui.Post(_ => { Unhook(); action(); }, null);
        }
        else
        {
            Unhook();
            action();
        }
    }

    void Unhook()
    {
        if (_hook == IntPtr.Zero) return;
        UnhookWindowsHookEx(_hook);
        _hook = IntPtr.Zero;
    }

    public void Dispose()
    {
        _done = true; // artık olay üretme
        Unhook();
    }
}