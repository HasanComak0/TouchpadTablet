using System.Runtime.InteropServices;

namespace TouchpadTablet;

static class Program
{
    [DllImport("winmm.dll")]
    static extern uint timeBeginPeriod(uint uPeriod);

    [DllImport("winmm.dll")]
    static extern uint timeEndPeriod(uint uPeriod);

    [STAThread]
    static void Main()
    {
        // Zamanlayıcılar ~15 ms yerine ~1 ms çözünürlükle çalışsın (çizim daha akıcı olur)
        timeBeginPeriod(1);
        try
        {
            ApplicationConfiguration.Initialize();
            Application.Run(new MainForm());
        }
        finally
        {
            timeEndPeriod(1);
        }
    }
}