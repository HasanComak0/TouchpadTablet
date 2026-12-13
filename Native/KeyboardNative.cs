using System.Runtime.InteropServices;

namespace TouchpadTablet.Native;

internal static class KeyboardNative
{
    [DllImport("user32.dll")]
    public static extern short GetAsyncKeyState(int vKey);

    /// <summary>Belirli bir tuşun şu an basılı olup olmadığı (sadece hassas moddaki çizme tuşu için kullanılır).</summary>
    public static bool IsDown(int vk) => (GetAsyncKeyState(vk) & 0x8000) != 0;

    public static bool IsModifier(Keys k) => k is
        Keys.ControlKey or Keys.LControlKey or Keys.RControlKey or
        Keys.Menu or Keys.LMenu or Keys.RMenu or
        Keys.ShiftKey or Keys.LShiftKey or Keys.RShiftKey or
        Keys.LWin or Keys.RWin;
}