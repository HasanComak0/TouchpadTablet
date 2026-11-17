using System.Globalization;

namespace TouchpadTablet.Core;

/// <summary>Seçilen alanı %AppData%\TouchpadTablet\area.txt dosyasına kaydeder/yükler.</summary>
public static class AreaStore
{
    static string FilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "TouchpadTablet", "area.txt");

    public static void Save(DrawingArea area)
    {
        try
        {
            var ci = CultureInfo.InvariantCulture;
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, string.Join(";",
                area.X.ToString(ci), area.Y.ToString(ci),
                area.Width.ToString(ci), area.Height.ToString(ci)));
        }
        catch
        {
            // kaydedilemezse sessizce geç
        }
    }

    public static DrawingArea? Load()
    {
        try
        {
            if (!File.Exists(FilePath)) return null;
            var ci = CultureInfo.InvariantCulture;
            var p = File.ReadAllText(FilePath).Split(';');
            if (p.Length != 4) return null;

            var area = new DrawingArea(
                double.Parse(p[0], ci), double.Parse(p[1], ci),
                double.Parse(p[2], ci), double.Parse(p[3], ci));
            return area.IsValid ? area : null;
        }
        catch
        {
            return null; // bozuk dosya: varsayılanı kullan
        }
    }
}
