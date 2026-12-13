using System.Runtime.InteropServices;

namespace TouchpadTablet;

static class Program
{
    static bool _showingError;

    [DllImport("winmm.dll")]
    static extern uint timeBeginPeriod(uint uPeriod);

    [DllImport("winmm.dll")]
    static extern uint timeEndPeriod(uint uPeriod);

    [STAThread]
    static void Main()
    {
        // Aynı anda tek kopya çalışsın: iki kopya klavye/fare hook'larını ve kısayolları çakıştırır
        using var mutex = new Mutex(true, @"Local\TouchpadTablet.SingleInstance", out bool isFirst);
        if (!isFirst)
        {
            MessageBox.Show(
                "Touchpad Tablet zaten çalışıyor. Ekranın üstündeki çubuğa veya sistem tepsisindeki simgeye bak.",
                "Touchpad Tablet", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        // Zamanlayıcılar ~15 ms yerine ~1 ms çözünürlükle çalışsın (çizim daha akıcı olur)
        timeBeginPeriod(1);
        try
        {
            ApplicationConfiguration.Initialize();

            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += (_, e) => ShowError(e.Exception);
            AppDomain.CurrentDomain.UnhandledException += (_, e) => ShowError(e.ExceptionObject as Exception);

            Application.Run(new MainForm());
        }
        finally
        {
            timeEndPeriod(1);
        }
    }

    /// <summary>Beklenmeyen hatayı dosyaya yazar ve kullanıcıya kısa bir mesaj gösterir.</summary>
    static void ShowError(Exception? ex)
    {
        try
        {
            string dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TouchpadTablet");
            Directory.CreateDirectory(dir);
            File.AppendAllText(Path.Combine(dir, "error.log"), $"{DateTime.Now}: {ex}\n\n");
        }
        catch
        {
            // günlük yazılamazsa sessizce geç
        }

        if (_showingError) return; // art arda gelen hatalarda pencere yığılmasın
        _showingError = true;
        try
        {
            MessageBox.Show(
                "Beklenmeyen bir hata oluştu:\n\n" + ex?.Message +
                "\n\nAyrıntı: %AppData%\\TouchpadTablet\\error.log",
                "Touchpad Tablet", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            _showingError = false;
        }
    }
}