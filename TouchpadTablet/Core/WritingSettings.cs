namespace TouchpadTablet.Core;

/// <summary>Kontrollü yazı modunun ayarları.</summary>
public sealed class WritingSettings
{
    public const double MinScale = 0.15;
    public const double MaxScale = 1.00;
    public const double ScaleStep = 0.05;

    /// <summary>
    /// Hassasiyet: touchpad'in tamamı, yazı alanının genişliğinin bu kadarına karşılık gelir.
    /// Küçük değer = küçük ve hassas yazı, büyük değer = geniş hareket.
    /// </summary>
    public double Scale { get; set; } = 0.40;

    /// <summary>Parmak bu süreden (ms) uzun kalkık kalırsa yeni bir harf başlar, pencere ilerler.</summary>
    public int LetterDelayMs { get; set; } = 500;

    /// <summary>Parmak bu süreden (ms) uzun kalkık kalırsa kelime boşluğu bırakılır.</summary>
    public int WordDelayMs { get; set; } = 1500;

    /// <summary>Harfler arası boşluk (pencere genişliğinin oranı).</summary>
    public double LetterGap { get; set; } = 0.06;

    /// <summary>Kelimeler arası boşluk (pencere genişliğinin oranı).</summary>
    public double WordGap { get; set; } = 0.30;

    /// <summary>Yumuşatma: 1 = yumuşatma yok, küçüldükçe daha fazla yumuşatır (ama gecikir).</summary>
    public double Smoothing { get; set; } = 0.45;
}
