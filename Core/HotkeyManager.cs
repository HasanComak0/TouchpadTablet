using static TouchpadTablet.Native.NativeMethods;

namespace TouchpadTablet.Core;

/// <summary>
/// Kısayolları Windows'a <c>RegisterHotKey</c> ile kaydeder (klavyeyi dinleyen bir kanca yoktur).
/// Genel kısayollar (Ctrl+Alt+... gibi) her zaman, çizim tuşları (tek tuşlar) sadece çizim modu açıkken
/// kayıtlıdır. Kayıtlı tuşlar diğer uygulamalara gitmez, atanmamış tuşlar normal çalışır.
/// </summary>
public sealed class HotkeyManager : IDisposable
{
    const int BaseId = 100;
    const uint MOD_NOREPEAT = 0x4000;

    readonly IntPtr _hwnd;
    readonly AppSettings _settings;
    readonly List<int> _registered = new();
    readonly List<ShortcutAction> _failures = new();
    bool _drawActive;
    bool _suspended;

    public HotkeyManager(IntPtr hwnd, AppSettings settings)
    {
        _hwnd = hwnd;
        _settings = settings;
    }

    /// <summary>Son kayıtta Windows'un reddettiği kısayollar (başka program kullanıyor olabilir).</summary>
    public IReadOnlyList<ShortcutAction> Failures => _failures;

    public event Action<ShortcutAction>? Triggered;

    /// <summary>Tek tuşlu çizim kısayollarını açar/kapatır (çizim moduyla birlikte).</summary>
    public void SetDrawKeysActive(bool active)
    {
        _drawActive = active;
        Apply();
    }

    /// <summary>
    /// true iken hiçbir kısayol kayıtlı değildir. Kısayol atarken basılan tuş yutulmasın diye kullanılır.
    /// </summary>
    public bool Suspended
    {
        get => _suspended;
        set
        {
            if (_suspended == value) return;
            _suspended = value;
            Apply();
        }
    }

    /// <summary>Mevcut ayarlara göre kısayolları yeniden kaydeder.</summary>
    public void Apply()
    {
        UnregisterAll();
        _failures.Clear();
        if (_suspended) return;

        foreach (var info in ShortcutCatalog.All)
        {
            if (!info.Global && !_drawActive) continue;

            var sc = _settings.Get(info.Action);
            int id = BaseId + (int)info.Action;
            uint vk = (uint)(sc.Key & Keys.KeyCode);

            if (RegisterHotKey(_hwnd, id, sc.Modifiers | MOD_NOREPEAT, vk)) _registered.Add(id);
            else _failures.Add(info.Action);
        }
    }

    /// <summary>WM_HOTKEY mesajını işler. Bizim kısayolumuzsa true döner.</summary>
    public bool HandleHotkey(int id)
    {
        int value = id - BaseId;
        if (!Enum.IsDefined(typeof(ShortcutAction), value)) return false;
        Triggered?.Invoke((ShortcutAction)value);
        return true;
    }

    void UnregisterAll()
    {
        foreach (var id in _registered) UnregisterHotKey(_hwnd, id);
        _registered.Clear();
    }

    public void Dispose() => UnregisterAll();
}