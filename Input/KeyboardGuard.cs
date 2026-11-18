using System.Runtime.InteropServices;
using TouchpadTablet.Core;
using Shortcut = TouchpadTablet.Core.Shortcut; // System.Windows.Forms.Shortcut ile karışmasın
using static TouchpadTablet.Native.KeyboardNative;
using static TouchpadTablet.Native.NativeMethods;

namespace TouchpadTablet.Input;

/// <summary>
/// Çizim modundayken klavyeyi diğer uygulamalardan korur: atanmış kısayollar bizim işlemimizi
/// tetikler, atanmamış tuşlar yutulur (hiçbir uygulamaya gitmez). Ctrl/Alt/Shift/Win, ses-medya
/// tuşları ve PrintScreen geçirilir. Çizim modu kapanınca Stop() ile her şey serbest kalır.
/// </summary>
public sealed class KeyboardGuard : IDisposable
{
    readonly LowLevelMouseProc _proc; // aynı imza: (nCode, wParam, lParam)
    readonly AppSettings _settings;
    readonly SynchronizationContext? _ui = SynchronizationContext.Current;
    readonly HashSet<int> _down = new(); // basılı tutulan tuşlar (otomatik tekrarı saymamak için)
    IntPtr _hook = IntPtr.Zero;

    public KeyboardGuard(AppSettings settings)
    {
        _settings = settings;
        _proc = Callback;
    }

    public bool Active => _hook != IntPtr.Zero;

    /// <summary>Bir kısayol tetiklendi (arayüz iş parçacığında, hook dışında çağrılır).</summary>
    public event Action<ShortcutAction>? Triggered;

    public bool Start()
    {
        if (Active) return true;
        _down.Clear();
        _hook = SetWindowsHookEx(WH_KEYBOARD_LL, _proc, GetModuleHandle(null), 0);
        return _hook != IntPtr.Zero;
    }

    public void Stop()
    {
        if (_hook == IntPtr.Zero) return;
        UnhookWindowsHookEx(_hook);
        _hook = IntPtr.Zero;
        _down.Clear();
    }

    IntPtr Callback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0)
        {
            int vk = Marshal.ReadInt32(lParam, 0);
            uint flags = (uint)Marshal.ReadInt32(lParam, 8);
            bool injected = (flags & LLKHF_INJECTED) != 0; // başka yazılımın gönderdiği tuşlara dokunma

            if (!injected && !ShouldPass((Keys)vk))
            {
                int msg = (int)wParam;
                if (msg == WM_KEYDOWN || msg == WM_SYSKEYDOWN)
                {
                    if (_down.Add(vk)) // yeni basış (tutulunca gelen tekrarlar sayılmaz)
                    {
                        var sc = new Shortcut((Keys)vk, IsDown(VK_CONTROL), IsDown(VK_MENU), IsDown(VK_SHIFT));
                        if (Find(sc) is { } action) Post(action);
                    }
                }
                else
                {
                    _down.Remove(vk);
                }
                return (IntPtr)1; // tuşu yut: başka uygulamaya gitmesin
            }
        }
        return CallNextHookEx(_hook, nCode, wParam, lParam);
    }

    static bool ShouldPass(Keys k) =>
        IsModifier(k) ||
        ((int)k is >= 0xAD and <= 0xB3) || // ses ve medya tuşları
        k == Keys.PrintScreen ||
        ((int)k is 0 or 0xFF);

    ShortcutAction? Find(Shortcut sc)
    {
        foreach (var info in ShortcutCatalog.All)
            if (_settings.Get(info.Action).Equals(sc))
                return info.Action;
        return null;
    }

    /// <summary>İşlemi hook'un dışında çalıştır (hook içinde ağır iş yapmamak için).</summary>
    void Post(ShortcutAction action)
    {
        if (_ui is not null) _ui.Post(_ => Triggered?.Invoke(action), null);
        else Triggered?.Invoke(action);
    }

    public void Dispose() => Stop();
}
