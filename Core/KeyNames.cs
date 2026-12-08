namespace TouchpadTablet.Core;

/// <summary>Tek tuşların kullanıcıya gösterilecek Türkçe adları.</summary>
public static class KeyNames
{
    public static string Friendly(Keys key)
    {
        switch (key)
        {
            case Keys.LShiftKey: return "Sol Shift";
            case Keys.RShiftKey: return "Sağ Shift";
            case Keys.ShiftKey: return "Shift";
            case Keys.LControlKey: return "Sol Ctrl";
            case Keys.RControlKey: return "Sağ Ctrl";
            case Keys.ControlKey: return "Ctrl";
            case Keys.LMenu: return "Sol Alt";
            case Keys.RMenu: return "Sağ Alt";
            case Keys.Menu: return "Alt";
            case Keys.Space: return "Boşluk";
            case Keys.CapsLock: return "Caps Lock";
            case Keys.Tab: return "Tab";
        }
        if (key >= Keys.D0 && key <= Keys.D9) return ((int)key - (int)Keys.D0).ToString();
        return key.ToString();
    }
}
