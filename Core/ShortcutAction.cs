namespace TouchpadTablet.Core;

/// <summary>Kısayolla tetiklenebilen işlemler.</summary>
public enum ShortcutAction
{
    // Genel (her zaman kayıtlı)
    DrawToggle,
    SelectArea,
    ToggleBorder,
    ToggleMultiTouch,
    ToggleBar,

    // Çizim modundayken kayıtlı (tek tuş)
    ColorBlack,
    ColorBlue,
    ColorRed,
    Eraser,
    LineMode,
    Marker,
    Undo,
    Redo,
    Clear,
    Whiteboard,
    Hover,
    Controlled,
    NewLine,
    SavePng,
    Settings
}

public sealed record ShortcutInfo(ShortcutAction Action, string Label, bool Global, Shortcut Default);

public static class ShortcutCatalog
{
    static Shortcut CtrlAlt(Keys k) => new(k, Ctrl: true, Alt: true);

    public static readonly ShortcutInfo[] All =
    {
        new(ShortcutAction.DrawToggle, "Çizim modu aç/kapat", true, CtrlAlt(Keys.D)),
        new(ShortcutAction.SelectArea, "Alan seç", true, CtrlAlt(Keys.A)),
        new(ShortcutAction.ToggleBorder, "Alan çerçevesi", true, CtrlAlt(Keys.B)),
        new(ShortcutAction.ToggleMultiTouch, "2. parmak engeli", true, CtrlAlt(Keys.F)),
        new(ShortcutAction.ToggleBar, "Barı göster/gizle", true, CtrlAlt(Keys.H)),

        new(ShortcutAction.ColorBlack, "Siyah", false, new Shortcut(Keys.D1)),
        new(ShortcutAction.ColorBlue, "Mavi", false, new Shortcut(Keys.D2)),
        new(ShortcutAction.ColorRed, "Kırmızı", false, new Shortcut(Keys.D3)),
        new(ShortcutAction.Eraser, "Silgi", false, new Shortcut(Keys.E)),
        new(ShortcutAction.LineMode, "Düz çizgi", false, new Shortcut(Keys.L)),
        new(ShortcutAction.Marker, "Marker", false, new Shortcut(Keys.M)),
        new(ShortcutAction.Undo, "Geri al", false, new Shortcut(Keys.Z)),
        new(ShortcutAction.Redo, "İleri al", false, new Shortcut(Keys.Y)),
        new(ShortcutAction.Clear, "Temizle", false, new Shortcut(Keys.T)),
        new(ShortcutAction.Whiteboard, "Beyaz tahta", false, new Shortcut(Keys.G)),
        new(ShortcutAction.Hover, "Hassas mod", false, new Shortcut(Keys.H)),
        new(ShortcutAction.Controlled, "Kontrollü yazı", true, CtrlAlt(Keys.M)),
        new(ShortcutAction.NewLine, "Yeni satır", false, new Shortcut(Keys.N)),
        new(ShortcutAction.SavePng, "Ekranı PNG kaydet", false, new Shortcut(Keys.P)),
        new(ShortcutAction.Settings, "Ayarlar", false, new Shortcut(Keys.S)),
    };

    public static ShortcutInfo Get(ShortcutAction action) => All.First(i => i.Action == action);
}