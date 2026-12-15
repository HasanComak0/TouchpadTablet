# Touchpad Tablet

Windows 11'deki **Precision Touchpad**'i grafik tablet gibi kullanmanı sağlar. Touchpad'e yazdığın şey,
ekranın üstüne kendi şeffaf çizim katmanımıza çizilir (YouTube, PDF gibi sayfalar tıklama almaz).

## Gereksinimler
- Windows 10/11, **Precision Touchpad** (Ayarlar > Bluetooth ve cihazlar > Dokunmatik yüzey)
- [.NET 8 SDK](https://dotnet.microsoft.com/download)

## Çalıştırma
```
dotnet run
```

## Kullanım
- Ekranın üstünde bir **çubuk** görünür. `Ctrl+Alt+D` ile **çizim modunu** aç/kapat.
- `Ctrl+Alt+A` ile yazı yazacağın alanı seç (en büyük alan touchpad boyutunun 1,2 katıdır).
- Çizim modundayken tek tuşlar çalışır: `1 2 3` renk, `E` silgi, `L` düz çizgi, `M` marker (yarı saydam fosforlu kalem), `P` ekranı PNG kaydet (klasörü Ayarlar'dan seçilir, varsayılan Resimler/TouchpadTablet), `Z` geri al, `Y` ileri al,
  `T` temizle (geri alınabilir), `G` beyaz tahta, `H` hassas mod, `N` yeni satır, `S` ayarlar. Bu tuşlar çizim modu açıkken diğer uygulamalara gitmez, kapatınca serbest kalır. Atanmamış tuşlar her zaman normal çalışır. Uygulama klavyeyi dinlemez (sistem genelinde klavye kancası yoktur).
- **Hassas mod** (`H` veya çubuktaki Hassas düğmesi): parmağın değdiği yerde seçili renkte, kalem boyutunda bir nokta görünür ama çizmez.
  Çizmek için touchpad'in fiziksel tıkına bas (veya tap) ya da **çizme tuşunu** (varsayılan Sol Shift) basılı tut. Böylece nereye çizeceğini görerek basarsın.
  Kontrollü yazı da açıksa nokta kayan pencerede hareket eder, kapalıysa alan tam eşlenir.
- **Kontrollü yazı**: Ayarlar'dan aç/kapat, kısayolu `Ctrl+Alt+M`.
- **Ayarlar** (`S` veya çubuktaki Ayarlar düğmesi): çubuk aşağı doğru uzar. Kısayolları değiştir (tuşa tıkla, yeni tuşa bas),
  kalem/silgi/kontrollü yazı sürgülerini ayarla. Ayarlar açıkken touchpad fare gibi çalışır, kapatınca çizime devam edersin.
- Sistem tepsisindeki simgeden çubuğu gizleyebilir, çizim modunu açıp kapatabilir, uygulamadan çıkabilirsin.

Ayarlar `%AppData%\TouchpadTablet\settings.json` dosyasında saklanır.

## Proje yapısı
```
Program.cs / MainForm.cs   Giriş noktası ve ana pencere (çubuk + panel, mesaj alıcısı)
Native/                    Windows API tanımları
Input/                     Touchpad okuma, fare enjeksiyonu/engelleme, tuş yakalama
Core/                      Alan, sınırlar, tablet mantığı, kontrollü yazı, kısayollar, ayarlar
Ink/                       Çizim mantığı (çizgiler, silgi, geri/ileri al, beyaz tahta)
UI/                        Çubuk, ayar paneli, özel kontroller, çizim katmanı, alan seçimi
```

## Paylaşma / kurulum

**Tek .exe üretmek** (arkadaşların .NET kurmasına gerek kalmaz):
1. `publish.bat` dosyasına çift tıkla (veya `dotnet publish -c Release -o publish` çalıştır).
2. `publish\TouchpadTablet.exe` oluşur, `TouchpadTablet-v1.0.zip` de hazırlanır. Zip'i arkadaşlarına gönder.

**Arkadaşlara not:**
- Windows 10/11 (64 bit) ve **Precision Touchpad** gerekir.
- Zip'i açıp `TouchpadTablet.exe`'yi çalıştırmaları yeterli. "Windows bilgisayarınızı korudu" uyarısı çıkarsa
  *Daha fazla bilgi → Yine de çalıştır* demeleri gerekir (uygulama imzasız).
- Kapatmak için ayarlardaki **Çıkış** düğmesi veya sistem tepsisindeki simge.
- Silmek için exe'yi silmek yeterli. Ayarlar `%AppData%\TouchpadTablet` klasöründedir.

**Küçük boyutlu sürüm** (arkadaşlarda .NET 8 Desktop Runtime kurulu olmalı):
`dotnet publish -c Release -r win-x64 --self-contained false -o publish-small`

**Kurulum sihirbazı** (isteğe bağlı): [Inno Setup](https://jrsoftware.org/isinfo.php) kurup `installer\TouchpadTablet.iss` dosyasını açıp derle.