# VeriKalkan — Hotspot Veri Koruyucu

Bilgisayarın telefonunun hotspot'una bağlıyken arka plandaki programlar (Windows Update, OneDrive, Steam, oyun başlatıcıları…) haberin olmadan mobil verini harcar. VeriKalkan'da **Tasarruf Modu** açıkken yalnızca senin izin verdiğin uygulamalar internete çıkabilir.

## Neler yapar?

- **Tasarruf Modu:** Tek düğmeyle açılır. Açıkken yalnızca izin verdiğin uygulamalar internete çıkar. Açık kalmış eski bağlantılar da hemen kesilir.
- **Hotspot'u tanır:** "Hotspot ağlarım" listesindeki bir ağa bağlanınca mod kendiliğinden açılır, ağdan ayrılınca kapanır. Windows'un ölçülü saydığı yeni bir ağ için "hotspot mu?" diye sorar.
- **Şu an internet kullananlar:** Hangi uygulamanın o anda ne kadar veri harcadığını canlı gösterir. Satırdan uygulamayı **Engelle** ya da **Kapat**.
- **Arka plan uyarısı:** Hotspot'tayken penceresi açık olmayan bir uygulama 10 dakikada 50 MB'tan fazla harcarsa bildirim gelir: "Steam arka planda 120 MB harcadı". Bildirimde Kapat ve Engelle düğmeleri vardır.
- **Her ağ için ayrı sayaç:** Kullanım sayfasında her Wi-Fi ağında bugün, bu hafta ve bu ay ne kadar harcandığı görünür. Bir ağa tıklayınca o ağda en çok harcayan uygulamalar açılır.
- **Aylık kota:** Hotspot ağlarında bu ay harcananı sayar. %80'e gelince uyarır.
- **Chrome ve Edge tasarrufu (isteğe bağlı):** Ayarlar'da açılırsa, Tasarruf Modu açıkken tarayıcılar sayfaları önceden yüklemez, videoları kendiliğinden oynatmaz ve kapanınca arka planda çalışmaz.
- **Tepside çalışır:** Pencereyi kapatınca simge saatin yanında kalır. Simge mod açıkken yeşil, kapalıyken gridir. İstersen Windows ile birlikte başlar.
- **Güvenli geri dönüş:** Mod kapanınca her şey eski haline döner. Uygulama çökse bile bir sonraki açılışta yarım kalan ayarları düzeltir.

## Gereksinimler

- Windows 10 (2004 ve sonrası) ya da Windows 11, 64 bit
- Yönetici hesabı. Uygulama açılırken yönetici izni ister, çünkü Windows Güvenlik Duvarı ayarlarını değiştirir.
- Windows Güvenlik Duvarı açık olmalı. Başka bir güvenlik programı güvenlik duvarını devraldıysa Tasarruf Modu açılamaz.

## Kullanım

1. `VeriKalkan.exe` dosyasını aç. Windows "bilinmeyen yayımcı" uyarısı verirse **Ek bilgi → Yine de çalıştır** de; uygulama imzalı değil.
2. İlk açılıştaki 3 adımlı sihirbazda:
   - şu anki ağın hotspot olup olmadığını söyle,
   - izinli kalacak tarayıcıları seç.
3. **Uygulamalar** sayfasından internete çıkmasını istediğin diğer uygulamalara izin ver. Listede olmayan bir program için **Uygulama ekle** ile `.exe` dosyasını seç.
4. Hotspot'a bağlanınca mod kendiliğinden açılır. Elle açmak için Ana Sayfa'daki büyük anahtarı ya da tepsi simgesinin sağ tık menüsünü kullan.

## Tek dosya olarak yayınlama

Projenin kök klasöründe şunu çalıştır:

```powershell
dotnet publish src/VeriKalkan.App -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -o publish
```

Komut, .NET kurulu olmayan bilgisayarlarda da çalışan tek bir `publish\VeriKalkan.exe` (yaklaşık 80 MB) üretir. Bu dosyayı istediğin yere kopyalaman yeterli.

Bu komutta kırpma (trim) kullanılmaz, çünkü WPF kırpmayı desteklemez.

## Geliştirme

- Gerekenler: .NET 10 SDK.
- `dotnet build` ve `dotnet test --project tests/VeriKalkan.Tests` komutlarıyla derleyip test edebilirsin.
- **Debug** yapılandırması yönetici istemez. Sahte bir güvenlik duvarı ve sahte bir kullanım kaynağıyla çalışır, gerçek ayarlara dokunmaz. Pencere başlığında "(deneme modu)" yazar. Verilerini ayrı bir klasöre yazar: `%AppData%\VeriKalkan-Deneme`.
- **Release** yapılandırması yönetici ister ve gerçek Windows Güvenlik Duvarı'nı kullanır.
- Debug'da doğrudan bir sayfayla açmak için: `VeriKalkan.exe --sayfa uygulamalar|kullanim|ayarlar`.
- Arayüzdeki bütün metinler tek bir dosyada toplu: `src/VeriKalkan.App/Strings.cs`.

```
src/VeriKalkan.Core   Arayüzden bağımsız mantık
  Firewall/           IFirewallService, gerçek (COM) ve sahte uygulamaları
  Protection/         Tasarruf Modu, kural üretimi, açık bağlantıları kesme
  Apps/               Uygulama listesi, izinler, tarayıcı tanıma
  Usage/              Anlık kullanım (ETW), arka plan uyarısı, uygulama kapatma
  Network/            Bağlı Wi-Fi, hotspot otomasyonu, ölçülü bağlantı
  History/            Ağ başına sayaç, uygulama geçmişi, kota
  Startup/            Windows ile başlatma (Görev Zamanlayıcı)
  Storage/            JSON dosyaları ve ayarlar
src/VeriKalkan.App    WPF arayüzü (WPF-UI, MVVM)
tests/VeriKalkan.Tests  xUnit testleri
scripts/Acil-Durum.ps1  Elle geri alma betiği
```

## Nasıl çalışır?

- **Tasarruf Modu açılırken:**
  1. Mevcut ayarlar diske kaydedilir.
  2. Windows Güvenlik Duvarı'nda giden trafik varsayılan olarak engellenir.
  3. Windows'ta zaten açık olan giden izin kuralları geçici olarak kapatılır, yoksa bu kurallar engeli deler. "Temel Ağ" (Core Networking) kuralları bundan hariçtir.
  4. İzinli uygulamalar için izin kuralları eklenir.
- **Her zaman açık sistem izinleri:** Alan adı çözme (DNS), adres alma (DHCP) ve Ağ Konum Farkındalığı hizmeti. Bunlar olmadan Windows "İnternet yok" der.
- **Kapanırken:** Eklenen kurallar silinir, kapatılan kurallar geri açılır, eski ayarlar geri yüklenir.
- **Kuralların grubu:** VeriKalkan'ın eklediği her kural "VeriKalkan" grubundadır.
- **Chrome ve Edge tasarrufu:** Ayar açıksa, mod açılınca Windows kayıt defterine tarayıcı politikaları yazılır (`HKLM\SOFTWARE\Policies\Google\Chrome` ve `...\Microsoft\Edge`): `NetworkPredictionOptions=2`, `AutoplayAllowed=0`, `BackgroundModeEnabled=0`. Önceki değerler `browser-policy.json` dosyasına kaydedilir; mod kapanınca hepsi eski haline döner, VeriKalkan'ın oluşturduğu boş anahtarlar silinir.
- **Ölçümler:**
  - Anlık uygulama kullanımı Windows'un ağ olay kaydından (ETW) okunur ve yalnızca Wi-Fi bağdaştırıcısından internete giden trafik sayılır.
  - Ağ başına sayaç Windows'un kendi veri kullanım ölçümünden gelir.

## Bilmen gerekenler (sınırlar)

- **Chrome ve Edge tasarrufu:**
  - Ayar etkinken tarayıcı menüsünde "kuruluşunuz tarafından yönetiliyor" yazısı görünür. Bu, tarayıcının politika okuduğunu gösterir; mod kapanınca kalkar.
  - Bazı değişiklikler (özellikle arka planda çalışma) tarayıcıyı kapatıp açınca geçerli olur.
  - Veriyi en çok video harcar, ama YouTube gibi sitelerin video kalitesi bu yolla düşürülemez.

- **Ölçüm farkı:** VeriKalkan'ın ve Windows'un ölçtüğü veri, operatörünün saydığından **%3–5 farklı** olabilir. Operatörler paket başlıklarını, yeniden gönderimleri ve yuvarlamayı farklı sayar. Kota için kesin rakam operatörün uygulamasındakidir.
- **Açık bağlantıların kesilmesi:** Mod açılınca izinsiz uygulamaların açık bağlantıları kesilir. Ancak Windows bunu yalnızca **IPv4 TCP** bağlantıları için sağlar. IPv6 ve UDP tabanlı (QUIC, bazı oyun ve görüntülü görüşme) bağlantılar, uygulama yeniden bağlanmaya çalışana kadar kısa bir süre devam edebilir. Yeni bağlantıların hepsi engellenir.
- **Geçmiş süresi:** Windows yalnızca son **59 günün** ağ kullanımını verir. VeriKalkan kurulduktan sonraki veriler 90 gün saklanır.
- **Uygulama geçmişi:** "Bu ağda en çok harcayan uygulamalar" listesi yalnızca VeriKalkan açıkken (tepside de olur) toplanır.
- **Wi-Fi adı:** Windows 11 24H2 ve sonrasında Wi-Fi adını okumak konum izni isteyebilir. Ad okunamazsa uygulama seni Konum ayarlarına yönlendirir.
- **Bildirimler:** Bildirimler VeriKalkan'ın kendi penceresinde görünür. Bu yüzden Windows'un "Rahatsız etme" modu açıkken de görünürler.
- **Kurumsal bilgisayarlar:** Güvenlik duvarını kurum yönetiyorsa (grup ilkesi) VeriKalkan ayar değiştiremez ve bunu söyler.

## VPN kullanıyorsan

- **VPN uygulamasına izin ver:** Tasarruf Modu açıkken VPN uygulaması da izinli olmalı, yoksa VPN bağlanamaz. Uygulamalar sayfasında VPN programını (ör. OpenVPN Connect) izinli yap.
- **Engelleme VPN'de de çalışır:** Windows Güvenlik Duvarı uygulamaları VPN'in içinden geçen trafikte de ayırt eder. İzinsiz uygulama VPN üzerinden de internete çıkamaz.
- **Hotspot tanıma değişmez:** VPN açıkken de altta bağlı olunan Wi-Fi ağı okunur, otomatik açma ve sınırlar o ağa göre çalışır.
- **Ağ sayaçları doğru kalır:** Ağ başına sayaç Wi-Fi bağdaştırıcısından geçen her şeyi sayar; VPN'in şifreleme payı (genelde %5–15) da buna dahildir. VPN veri kullanımını bu kadar artırır.
- **Anlık uygulama listesi:** VPN'den geçen uygulamalar kendi adlarıyla görünür. VPN uygulamasının kendisi de listede görünür; onun harcadığı, içinden geçen uygulamaların toplamı artı şifreleme payıdır. Bu yüzden VPN açıkken uygulamaların toplamı, ağın gerçek kullanımından fazla görünür.
- **Sınırlar:**
  - VPN çekirdekte çalışıyorsa (ör. OpenVPN "Data Channel Offload", WireGuard), şifreli trafik VPN uygulaması yerine "Windows sistemi" altında görünebilir.
  - Windows'un kendi VPN'i (IKEv2, SSTP, L2TP) ve çekirdekte çalışan VPN'ler Tasarruf Modu açıkken bağlanamayabilir; bu durumda modu kapatıp bağlan, sonra yeniden aç.
  - VPN'in "internet kesici" (kill switch) özelliği kendi kurallarını ekler. VeriKalkan'ın kurallarıyla birlikte çalışır ama mod kapanınca internet yine VPN'in kendi ayarına bağlıdır.

## Verilerin nerede?

Her şey `%AppData%\VeriKalkan` klasöründe:

| Dosya | İçinde ne var |
|---|---|
| `settings.json` | Ayarlar, hotspot ağların, kota |
| `apps.json` | İzinli, engelli ve senin eklediğin uygulamalar |
| `protection.json` | Tasarruf Modu'nun durumu ve geri dönmek için gerekenler |
| `usage.json` | Her ağın günlük kullanımı |
| `app-usage.json` | Uygulamaların ağ ve gün bazında kullanımı |
| `browser-policy.json` | Chrome/Edge tasarrufu açıkken: tarayıcı ayarlarının önceki değerleri |
| `icons\` | Uygulama simgeleri önbelleği |
| `hata.log` | Beklenmeyen hatalar |

## Kaldırma

1. **Ayarlar → Her şeyi sıfırla.** Tasarruf Modu'nu kapatır, bütün VeriKalkan kurallarını siler, Windows ayarlarını geri yükler ve başlangıç görevini kaldırır.
2. Tepsi simgesinden **Çıkış**'a tıkla.
3. `VeriKalkan.exe` dosyasını ve `%AppData%\VeriKalkan` klasörünü sil.

## Acil durum: uygulama açılmıyorsa

Uygulama açılmıyorsa internet ayarlarını elle geri alabilirsin:

1. **Başlat**'a sağ tıkla ve **Terminal (Yönetici)** ya da **Windows PowerShell (Yönetici)** seç.
2. Proje klasöründeki `scripts\Acil-Durum.ps1` betiğini kullan. Betik:
   - VeriKalkan'ın kapattığı Windows kurallarını yeniden açar,
   - giden trafik ayarını eski haline döndürür,
   - VeriKalkan kurallarını siler,
   - Chrome ve Edge'e yazılan tasarruf ayarlarını geri alır.

Önce ne yapacağını görmek için (hiçbir şeyi değiştirmez):

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\Acil-Durum.ps1 -SadeceGoster
```

Uygulamak için:

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\Acil-Durum.ps1
```

Betik elinde yoksa aşağıdaki komutlar interneti yeniden açar. Bu komutlar Tasarruf Modu'nun geçici olarak kapattığı Windows kurallarını geri açmaz; onlar için betiği kullan.

VeriKalkan grubundaki bütün kuralları siler:

```powershell
Get-NetFirewallRule -Group "VeriKalkan" -ErrorAction SilentlyContinue | Remove-NetFirewallRule
```

Giden trafiği bütün ağ türlerinde serbest bırakır:

```powershell
$fw = New-Object -ComObject HNetCfg.FwPolicy2; foreach ($p in 1,2,4) { $fw.GetType().InvokeMember('DefaultOutboundAction', 'SetProperty', $null, $fw, @($p, 1)) | Out-Null }
```

Uygulama bir sonraki açılışında eski durumu "açık" sanmasın diye durum dosyasını kenara koyar:

```powershell
Rename-Item "$env:APPDATA\VeriKalkan\protection.json" protection.json.yedek
```

Chrome ve Edge tasarrufu açıksa, tarayıcılara yazılan ayarları siler (önceki değerleri geri getirmez; bunun için betiği kullan):

```powershell
foreach ($k in 'HKLM:\SOFTWARE\Policies\Google\Chrome','HKLM:\SOFTWARE\Policies\Microsoft\Edge') { Remove-ItemProperty $k -Name NetworkPredictionOptions,AutoplayAllowed,BackgroundModeEnabled -ErrorAction SilentlyContinue }
```
