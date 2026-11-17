using System.Runtime.InteropServices;
using static TouchpadTablet.Native.NativeMethods;

namespace TouchpadTablet.Input;

/// <summary>SendInput ile imleci taşır ve sol tuşa basar/bırakır.</summary>
public static class MouseInjector
{
    const uint MOVE = 0x0001;
    const uint LEFTDOWN = 0x0002;
    const uint LEFTUP = 0x0004;
    const uint ABSOLUTE = 0x8000;

    /// <summary>İmleci ekranın oransal konumuna taşır (0-1, birincil ekran).</summary>
    public static void MoveTo(double fx, double fy)
    {
        int ax = (int)(Math.Clamp(fx, 0, 1) * 65535);
        int ay = (int)(Math.Clamp(fy, 0, 1) * 65535);
        Send(MOVE | ABSOLUTE, ax, ay);
    }

    public static void LeftDown() => Send(LEFTDOWN, 0, 0);
    public static void LeftUp() => Send(LEFTUP, 0, 0);

    static void Send(uint flags, int x, int y)
    {
        var input = new INPUT
        {
            type = 0, // INPUT_MOUSE
            mi = new MOUSEINPUT { dx = x, dy = y, dwFlags = flags }
        };
        SendInput(1, new[] { input }, Marshal.SizeOf<INPUT>());
    }
}
