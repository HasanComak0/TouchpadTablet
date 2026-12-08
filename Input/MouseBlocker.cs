using System.Runtime.InteropServices;
using static TouchpadTablet.Native.NativeMethods;

namespace TouchpadTablet.Input;

/// <summary>
/// Düşük seviyeli fare hook'u. Etkinken touchpad'in kendi (SendInput ile gelmeyen)
/// fare hareketi ve sol tık olaylarını yutar.
/// </summary>
public sealed class MouseBlocker : IDisposable
{
    readonly LowLevelMouseProc _proc; // GC toplamasın diye alanda tutulur
    IntPtr _hook = IntPtr.Zero;

    public bool Enabled { get; set; }
    public int Swallowed { get; private set; }
    public int Passed { get; private set; }

    /// <summary>Touchpad'in sol tıkı yutuldu: true = basıldı, false = bırakıldı (hassas mod çizdirmek için kullanır).</summary>
    public event Action<bool>? LeftButtonChanged;

    public MouseBlocker()
    {
        _proc = Callback;
    }

    public bool Install()
    {
        _hook = SetWindowsHookEx(WH_MOUSE_LL, _proc, GetModuleHandle(null), 0);
        return _hook != IntPtr.Zero;
    }

    public void ResetCounters()
    {
        Swallowed = Passed = 0;
    }

    IntPtr Callback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0 && Enabled)
        {
            int msg = (int)wParam;
            if (msg == WM_MOUSEMOVE || msg == WM_LBUTTONDOWN || msg == WM_LBUTTONUP)
            {
                // MSLLHOOKSTRUCT: pt(8 byte) + mouseData(4 byte), ardından flags
                uint flags = (uint)Marshal.ReadInt32(lParam, 12);
                if ((flags & LLMHF_INJECTED) == 0)
                {
                    Swallowed++;
                    if (msg == WM_LBUTTONDOWN) LeftButtonChanged?.Invoke(true);
                    else if (msg == WM_LBUTTONUP) LeftButtonChanged?.Invoke(false);
                    return (IntPtr)1; // touchpad'in kendi fare olayını yut
                }
                Passed++;
            }
        }
        return CallNextHookEx(_hook, nCode, wParam, lParam);
    }

    public void Dispose()
    {
        if (_hook != IntPtr.Zero)
        {
            UnhookWindowsHookEx(_hook);
            _hook = IntPtr.Zero;
        }
    }
}