# Touchpad Tablet

Windows 11'deki **Precision Touchpad**'in grafik tablet gibi kullanılmasını sağlar. Touchpad'de yazılan,
ekranın üstüne kendi şeffaf çizim katmanına çizilir (YouTube, PDF gibi sayfalar tıklama almaz).

## Gereksinimler
- **Windows 10 / 11 (64-bit)**
- **Windows Precision Touchpad** (Ayarlar → Bluetooth ve cihazlar → Dokunmatik yüzey üzerinden doğrulanabilir; harici fareler veya eski sürücülü touchpad'lerle çalışmaz)
- [.NET 8 SDK](https://dotnet.microsoft.com/download)
- Tek dosya sürümü (`.exe`) için ayrıca .NET kurulumu gerekmez.

## Güvenlik ve Uyarılar Hakkında
- **SmartScreen Uyarısı:** Uygulama dijital imza sertifikası olmadan derlendiği için ilk çalıştırmada *"Windows bilgisayarınızı korudu"* uyarısı çıkabilir. Devam etmek için **Daha fazla bilgi → Yine de çalıştır** seçeneğini kullanabilirsiniz.
- **Antivirüs Uyarısı (False Positive):** Uygulama, çizim sırasında touchpad'in normal fare imlecini oynatmasını engellemek için düşük seviyeli fare kancası (`WH_MOUSE_LL`) ve dokunma verisini okumak için Windows Raw Input kullanır. Bu davranışlar bazı antivirüs yazılımları tarafından hatalı olarak şüpheli algılanabilir.
- Uygulama tamamen **açık kaynaklıdır**; sistem genelinde klavye dinlemesi (keylogger/hook) yapmaz ve internet bağlantısı kullanmaz. Dilerseniz kaynak kodunu inceleyip kendiniz de derleyebilirsiniz.

## Çalıştırma
```
dotnet run
```

## Kullanım
- Ekranın üstünde bir **bar** görünür. `Ctrl+Alt+D` ile **çizim modunu** aç/kapat.


<img width="1502" height="50" alt="Bar" src="https://github.com/user-attachments/assets/136c85de-60bf-4fa2-b7d0-6171ce115410" />


- `Ctrl+Alt+A` ile yazı yazacağın alanı seç.
- Çizim modundayken tek tuşlar çalışır: `1 2 3` renk, `E` silgi, `L` düz çizgi, `M` marker (yarı saydam fosforlu kalem), `P` ekranı PNG kaydet (klasörü Ayarlar'dan seçilir, varsayılan Resimler/TouchpadTablet), `Z` geri al, `Y` ileri al,
  `T` temizle (geri alınabilir), `G` beyaz tahta, `H` hassas mod, `N` yeni satır, `S` ayarlar. Bu tuşlar çizim modu açıkken diğer uygulamalara gitmez, kapatınca serbest kalır. Atanmamış tuşlar her zaman normal çalışır. Uygulama klavyeyi dinlemez (sistem genelinde klavye kancası yoktur).
- **Hassas mod** (`H` veya bardaki Hassas butonu): parmağın değdiği yerde seçili renkte, kalem boyutunda bir nokta görünür ama çizmez.
  Çizmek için touchpad'in fiziksel tıkına bas (veya tap) ya da **çizme tuşunu** (varsayılan Sol Shift) basılı tut. Böylece nereye çizeceğini görebilirsin.
  Kontrollü yazı da açıksa nokta kayan pencerede hareket eder, kapalıysa alan tam eşlenir.
- **Kontrollü yazı**: Ayarlar'dan aç/kapat, kısayolu `Ctrl+Alt+M`(Geliştirme Aşamasında).
- **Ayarlar** (`S` veya bartaki Ayarlar butonu): bar aşağı doğru açılır. Kısayolların tümü değiştirilebilir,
  kalem/silgi/çizim alanı boyutu gibi tüm ayarlar slider'dan veya değerin üzerine bir kez tıklayarak değiştirilebilir. Ayarlar açıkken touchpad fare gibi çalışır, kapatınca çizime devam edersin.
- Sistem tepsisindeki simgeden çubuğu gizlenebilir, çizim modunu açıp kapatılabilir, uygulamadan çıkılabilir.
- **Dokunma hassasiyeti** (Ayarlar, sağ sütunun en üstü): Serbest ve hassas modda hareket hızı. 0 = varsayılan, artı = hızlı, eksi = yavaş.
  İlk dokunduğun nokta alandaki yerinde kalır, parmağının oradan sonraki hareketi ölçeklenir. Kontrollü yazının kendi hassasiyeti olduğu için
  geçerli değildir.
- **Sayı girme:** Ayarlardaki sürgülerin yanındaki değere tek tıklayarak yeni değerler girilebilir. Enter'a basmak ya da ekranda herhangi bir yere
  (sağ/sol tık fark etmez) tıklamak değeri kaydeder. Aralığın dışındaysa en yakın sınıra çekilir. Esc eski değere döner.
  
Ayarlar `%AppData%\TouchpadTablet\settings.json` dosyasında saklanır.


<img width="1497" height="592" alt="Ayarlar" src="https://github.com/user-attachments/assets/1b8fd421-ea44-46b3-9ad0-bb9d6a94457f" />



## Kullanım Videosu
https://github.com/user-attachments/assets/43c31663-ca31-41d1-9134-158aa1500c1b



## Proje yapısı
```
Program.cs / MainForm.cs   Giriş noktası ve ana pencere (bar + panel, mesaj alıcısı)
Native/                    Windows API tanımları
Input/                     Touchpad okuma, fare enjeksiyonu/engelleme, tuş yakalama
Core/                      Alan, sınırlar, tablet mantığı, kontrollü yazı, kısayollar, ayarlar
Ink/                       Çizim mantığı (çizgiler, silgi, geri/ileri al, beyaz tahta)
UI/                        bar, ayar paneli, özel kontroller, çizim katmanı, alan seçimi
```

## Paylaşma / kurulum

**Tek .exe üretmek:**
1. `publish.bat` dosyasına çift tıkla (veya `dotnet publish -c Release -o publish` çalıştır).
2. `publish\TouchpadTablet.exe` oluşur, `TouchpadTablet-v.**.zip` de hazırlanır.

**Küçük Bilgilendirme:**
- `TouchpadTablet.exe`'yi çalıştırmak yeterli. **Uygulama imzasız** olduğu için "Windows bilgisayarınızı korudu" uyarısı çıkabilir.
  *Daha fazla bilgi → Yine de çalıştır*  yapılarak çalıştırılabilir.
- Kapatmak için ayarlardaki **Çıkış** butonu veya sistem tepsisindeki simge.
- Silmek için exe'yi silmek yeterli. Ayarlar `%AppData%\TouchpadTablet` klasöründedir.

**Küçük boyutlu sürüm (.NET 8 Desktop Runtime kurulu olmalı)**
`dotnet publish -c Release -r win-x64 --self-contained false -o publish-small`

