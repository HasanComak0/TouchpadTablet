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
- Çizim modundayken tek tuşlar çalışır: `1 2 3` renk, `E` silgi, `L` düz çizgi, `Z` geri al, `Y` ileri al,
  `T` temizle (geri alınabilir), `G` beyaz tahta, `H` hassas mod, `N` yeni satır, `S` ayarlar. Çizim modu açıkken klavyenin tamamı bizde kalır (atanmamış tuşlar da diğer uygulamalara gitmez); kapatınca hepsi serbest kalır.
- **Hassas mod** (`H` veya çubuktaki Hassas düğmesi): parmağın değdiği yerde seçili renkte, kalem boyutunda bir nokta görünür ama çizmez.
  Çizmek için touchpad'in fiziksel tıkına bas (veya tap) ya da **çizme tuşunu** (varsayılan Sol Shift) basılı tut. Böylece nereye çizeceğini görerek basarsın.
  Bu modda alan tam eşlenir, kontrollü yazı devre dışı kalır.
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