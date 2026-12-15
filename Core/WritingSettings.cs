namespace TouchpadTablet.Core;

/// <summary>Kontrollü yazı modunun ayarları.</summary>
public sealed class WritingSettings
{
    public const double MinScale = 0.15;
    public const double MaxScale = 1.00;
    public const double ScaleStep = 0.05;

    /// <summary>
    /// Hassasiyet: parmak hareketine karşı ekranda çizilen hareket oranı (fiziksel). 0.50 = parmağın 1 cm'lik
    /// hareketi ekranda 0.5 cm'lik çizgi olur. Alan boyutundan bağımsızdır. Küçük değer = daha hassas/küçük yazı.
    /// </summary>
    public double Scale { get; set; } = 0.50;

    /// <summary>Parmak bu süreden (ms) uzun kalkık kalırsa yeni bir harf başlar, pencere ilerler.</summary>
    public int LetterDelayMs { get; set; } = 500;

    /// <summary>Bu süreden (ms) uzun beklemede boşluk tam kelime boşluğu olur (aradaki süreler arasında yumuşak geçiş).</summary>
    public int WordDelayMs { get; set; } = 1500;

    /// <summary>Harfler arası boşluk (satır yüksekliği, yani pencere yüksekliğinin oranı).</summary>
    public double LetterGap { get; set; } = 0.04;

    /// <summary>Kelimeler arası boşluk (pencere yüksekliğinin oranı).</summary>
    public double WordGap { get; set; } = 0.20;

    /// <summary>Boşluk çarpanı: tüm boşlukları birlikte büyütüp küçültür (0.5 - 2.0).</summary>
    public double Spacing { get; set; } = 1.0;

    /// <summary>Yumuşatma: 1 = yumuşatma yok, küçüldükçe daha fazla yumuşatır (ama gecikir).</summary>
    public double Smoothing { get; set; } = 0.45;
}