using System.Text.Json;
using System.Text.Json.Serialization;
using TouchpadTablet.Ink;

namespace TouchpadTablet.Core;

/// <summary>Kalıcı ayarlar: kısayollar, kalem/silgi boyutu, kontrollü yazı değerleri.</summary>
public sealed class AppSettings
{
    public int PenWidth { get; set; } = 4;
    public int EraserWidth { get; set; } = 24;

    public double Scale { get; set; } = 0.50;
    public double Smoothing { get; set; } = 0.45;
    public int LetterDelayMs { get; set; } = 500;
    public int WordDelayMs { get; set; } = 1500;
    public double Spacing { get; set; } = 1.0;
    public bool ControlledWriting { get; set; }

    /// <summary>Çizim alanı, touchpad boyutundan en fazla bu kadar yüzde büyük seçilebilir (0-200).</summary>
    public int AreaExtraPercent { get; set; } = 20;

    /// <summary>Hassas mod (imleç önizlemeli çizim) açık mı.</summary>
    public bool HoverMode { get; set; }

    /// <summary>Hassas modda basılı tutulunca çizdiren tuş (Keys değeri). Varsayılan: Sol Shift.</summary>
    public int PenKeyCode { get; set; } = (int)Keys.ShiftKey;

    /// <summary>Ekran görüntülerinin kaydedileceği klasör. Boşsa varsayılan klasör kullanılır.</summary>
    public string ScreenshotFolder { get; set; } = "";

    /// <summary>Genel dokunma hassasiyeti, yüzde (-90 ile 100): 0 = varsayılan, artı = hızlı, eksi = yavaş.</summary>
    public int TouchSensitivity { get; set; }

    /// <summary>Varsayılan klasör: Resimler/TouchpadTablet.</summary>
    public static string DefaultScreenshotFolder => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "TouchpadTablet");

    [JsonIgnore]
    public string EffectiveScreenshotFolder =>
        string.IsNullOrWhiteSpace(ScreenshotFolder) ? DefaultScreenshotFolder : ScreenshotFolder;

    /// <summary>Eylem adı → kısayol metni (örn. "Undo" → "Z"). Olmayanlar varsayılanı kullanır.</summary>
    public Dictionary<string, string> Shortcuts { get; set; } = new();

    static string FilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "TouchpadTablet", "settings.json");

    // ---------------- Kısayollar ----------------

    public Shortcut Get(ShortcutAction action)
    {
        if (Shortcuts.TryGetValue(action.ToString(), out var text) && Shortcut.TryParse(text, out var sc))
            return sc;
        return ShortcutCatalog.Get(action).Default;
    }

    public void Set(ShortcutAction action, Shortcut sc) => Shortcuts[action.ToString()] = sc.ToString();

    /// <summary>Aynı kısayolu kullanan başka bir eylem varsa onu döndürür.</summary>
    public ShortcutAction? FindConflict(ShortcutAction action, Shortcut sc)
    {
        foreach (var info in ShortcutCatalog.All)
            if (info.Action != action && Get(info.Action).Equals(sc))
                return info.Action;
        return null;
    }

    // ---------------- Çalışan nesnelerle eşleme ----------------

    public void ApplyTo(DrawingCanvas canvas, TabletController controller)
    {
        AreaLimits.MaxAreaScale = 1 + Math.Clamp(AreaExtraPercent, 0, 200) / 100.0;
        canvas.SetThickness(PenWidth);
        canvas.SetEraserWidth(EraserWidth);

        controller.Writing.Smoothing = Math.Clamp(Smoothing, 0.05, 1.0);
        controller.Writing.LetterDelayMs = Math.Clamp(LetterDelayMs, 100, 3000);
        controller.Writing.WordDelayMs = Math.Max(controller.Writing.LetterDelayMs + 100, Math.Clamp(WordDelayMs, 300, 6000));
        controller.Writing.Spacing = Math.Clamp(Spacing, 0.5, 2.0);
        controller.SetWritingScale(Scale);
        controller.SetControlledWriting(ControlledWriting);
        controller.PenKeyCode = PenKeyCode;
        controller.TouchGain = 1 + Math.Clamp(TouchSensitivity, -90, 100) / 100.0;
        controller.SetHoverMode(HoverMode);
    }

    public void CaptureFrom(DrawingCanvas canvas, TabletController controller)
    {
        PenWidth = canvas.Thickness;
        AreaExtraPercent = (int)Math.Round((AreaLimits.MaxAreaScale - 1) * 100);
        EraserWidth = canvas.EraserWidth;
        Scale = controller.Writing.Scale;
        Smoothing = controller.Writing.Smoothing;
        LetterDelayMs = controller.Writing.LetterDelayMs;
        WordDelayMs = controller.Writing.WordDelayMs;
        Spacing = controller.Writing.Spacing;
        ControlledWriting = controller.ControlledWriting;
        HoverMode = controller.HoverMode;
        PenKeyCode = controller.PenKeyCode;
        TouchSensitivity = (int)Math.Round((controller.TouchGain - 1) * 100);
    }

    public void ResetToDefaults()
    {
        var d = new AppSettings();
        PenWidth = d.PenWidth;
        AreaExtraPercent = d.AreaExtraPercent;
        EraserWidth = d.EraserWidth;
        Scale = d.Scale;
        Smoothing = d.Smoothing;
        LetterDelayMs = d.LetterDelayMs;
        WordDelayMs = d.WordDelayMs;
        Spacing = d.Spacing;
        ControlledWriting = d.ControlledWriting;
        HoverMode = d.HoverMode;
        PenKeyCode = d.PenKeyCode;
        ScreenshotFolder = d.ScreenshotFolder;
        TouchSensitivity = d.TouchSensitivity;
        Shortcuts = new Dictionary<string, string>();
    }

    // ---------------- Dosya ----------------

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
                return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath)) ?? new AppSettings();
        }
        catch
        {
            // bozuk dosya: varsayılanlara dön
        }
        return new AppSettings();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch
        {
            // kaydedilemezse sessizce geç
        }
    }
}