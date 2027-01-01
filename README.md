# VeriKalkan — Hotspot Veri Koruyucu

Telefonunun hotspot'una bağlıyken yalnızca senin seçtiğin uygulamaların internete çıkmasını sağlayan, sade ve tamamen Türkçe bir Windows uygulaması.

![VeriKalkan ana sayfası: Tasarruf Modu açık, hotspot'a bağlı](docs/ana-sayfa.png)

## Amaç

Bilgisayar telefonun hotspot'una bağlandığında arka plandaki programlar haberin olmadan mobil verini harcar: Windows Update, OneDrive, Steam, oyun başlatıcıları, bulut eşitleme… Birkaç dakikada gigabaytlar gidebilir.

VeriKalkan bunu önler. **Tasarruf Modu** açıkken yalnızca izin verdiğin uygulamalar (örneğin tarayıcın) internete çıkabilir, geri kalan her şey bekler. Hotspot'a bağlanınca mod kendiliğinden açılır, ayrılınca kapanır. Teknik bilgi gerekmez.

## Neler yapar?

- **Tasarruf Modu:** Tek düğmeyle açılır. Açıkken yalnızca izin verdiğin uygulamalar internete çıkar. Açık kalmış eski bağlantılar da hemen kesilir.
- **Hotspot'u tanır:** "Hotspot ağlarım" listesindeki bir ağa bağlanınca mod kendiliğinden açılır, ağdan ayrılınca kapanır. Windows'un ölçülü saydığı yeni bir ağ için "hotspot mu?" diye sorar.
- **Şu an internet kullananlar:** Hangi uygulamanın o anda ne kadar veri harcadığını canlı gösterir. Satırdan uygulamayı **Engelle** ya da **Kapat**.
- **Arka plan uyarısı:** Hotspot'tayken penceresi açık olmayan bir uygulama 10 dakikada 50 MB'tan fazla harcarsa bildirim gelir: "Steam arka planda 120 MB harcadı". Bildirimde Kapat ve Engelle düğmeleri vardır.
- **Her ağ için ayrı sayaç:** Her Wi-Fi ağında bugün, bu hafta ve bu ay ne kadar harcandığını gösterir. Bir ağa tıklayınca o ağda en çok harcayan uygulamalar açılır.
- **Her hotspot için ayrı aylık sınır:** Her hotspot ağına ayrı bir aylık sınır koyabilirsin. Sınırın %80'ine gelince ve sınıra ulaşınca uyarır.
- **Ölçülü bağlantı:** Hotspot olarak işaretlediğin ağlar Windows'ta kendiliğinden ölçülü yapılır; diğer ağlar yalnızca Tasarruf Modu açıkken. Böylece Windows Update ve Store hata vermek yerine kendiliğinden bekler. Ağı hotspot listesinden çıkarınca eski haline döner.
- **Hafif çalışır:** Tepside beklerken işlemciyi neredeyse hiç kullanmaz.
- **Tepside çalışır:** Pencereyi kapatınca simge saatin yanında kalır. Simge mod açıkken yeşil, kapalıyken gridir. İstersen Windows ile birlikte başlar.
- **Güvenli geri dönüş:** Mod kapanınca her şey eski haline döner. Uygulama çökse bile bir sonraki açılışta yarım kalan ayarları düzeltir.

## Ekran görüntüleri

Görüntülerdeki ağlar ve miktarlar örnektir.

| Uygulamalar | Kullanım |
|---|---|
| ![Uygulamalar sayfası: şu an internet kullanan uygulamalar ve izin anahtarları](docs/uygulamalar.png) | ![Kullanım sayfası: ağlara ve uygulamalara göre harcanan veri](docs/kullanim.png) |

| Ayarlar |
|---|
| ![Ayarlar sayfası: hotspot ağları, aylık sınırlar ve ölçülü bağlantı](docs/ayarlar.png) |

## Kurulum

### Gereksinimler

- Windows 10 (2004 ve sonrası) ya da Windows 11, 64 bit
- Yönetici hesabı. Uygulama açılırken yönetici izni ister, çünkü Windows Güvenlik Duvarı ayarlarını değiştirir.
- Windows Güvenlik Duvarı açık olmalı. Başka bir güvenlik programı güvenlik duvarını devraldıysa Tasarruf Modu açılamaz.

### Hazır dosyayla (önerilen)

1. [Releases sayfasından](https://github.com/takgun0/VeriKalkan/releases/latest) `VeriKalkan.exe` dosyasını indir. Tek dosyadır, kurulum gerektirmez, .NET kurulu olması gerekmez.
2. Dosyayı kalıcı bir klasöre koy, örneğin `C:\Programlar\VeriKalkan`. Windows ile başlatmayı açtıktan sonra dosyayı taşırsan bu ayarı kapatıp yeniden açman gerekir.
3. Dosyayı çift tıklayarak aç ve yönetici iznini onayla.
4. Windows "Bilgisayarınız korundu" ya da "bilinmeyen yayımcı" uyarısı verirse **Ek bilgi → Yine de çalıştır** de. Uygulama dijital olarak imzalı olmadığı için bu uyarı çıkar.

### Kaynaktan derleme

1. [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)'yı kur.
2. Depoyu indir:

   ```powershell
   git clone https://github.com/takgun0/VeriKalkan.git
   cd VeriKalkan
   ```

3. Tek dosyalık uygulamayı üret:

   ```powershell
   dotnet publish src/VeriKalkan.App -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o publish
   ```

   Komut `publish\VeriKalkan.exe` dosyasını (yaklaşık 185 MB) üretir. Bu dosya .NET kurulu olmayan bilgisayarlarda da çalışır. `EnableCompressionInSingleFile` dosyayı küçültür ama uygulamanın RAM kullanımını yaklaşık 130 MB artırır; bu yüzden kullanılmaz.

4. Bu dosyayı yukarıdaki "Hazır dosyayla" adımlarındaki gibi kalıcı bir klasöre koyup çalıştır.

## Güncelleme

### Tek tıkla (önerilen)

1. [`VeriKalkan-Guncelle.cmd`](https://github.com/takgun0/VeriKalkan/blob/main/scripts/VeriKalkan-Guncelle.cmd) dosyasını indir (sayfadaki indirme düğmesiyle) ve `VeriKalkan.exe` ile aynı klasöre koy. Bunu bir kez yapman yeter.
2. Güncellemek istediğinde dosyaya çift tıkla ve yönetici iznini onayla. Windows "bilinmeyen yayımcı" uyarısı verirse **Çalıştır** de.

Dosya yeni sürüm varsa indirir, dosyanın bozulmadığını doğrular, VeriKalkan'ı kapatıp değiştirir ve yeniden açar. Ayarların ve kullanım kayıtların korunur. Yeni sürüm açılmazsa eskisini geri koyar.

- **Tasarruf Modu açıksa** indirme yapılamaz. Modu kapatmanı ister, kapatınca kendiliğinden devam eder.
- **Hotspot'a bağlıysan** indirmeden önce sorar, çünkü güncelleme yaklaşık 190 MB harcar.

### Elle

Tepsi simgesinden **Çıkış** de, [Releases sayfasından](https://github.com/takgun0/VeriKalkan/releases/latest) yeni `VeriKalkan.exe` dosyasını indirip eskisinin üzerine koy ve aç.

## Kullanım kılavuzu

### İlk açılış

İlk açılışta 3 adımlı bir sihirbaz seni karşılar:

1. **Hoş geldin:** **Başlayalım**'a tıkla.
2. **Şu anki ağ hotspot mu?** Şu an telefonunun hotspot'una bağlıysan **Evet, bu benim hotspot'um** de. Değilsen **Hayır** de; hotspot'u daha sonra Ayarlar'dan eklersin.
3. **Hangi uygulamalar internete çıkabilsin?** Bilgisayarındaki tarayıcılar izinli olarak seçili gelir. İstemediğinin anahtarını kapat ve **Bitir**'e tıkla.

### Ana Sayfa

- Büyük **Tasarruf Modu** anahtarı modu elle açıp kapatır. Altında kaç uygulamanın internete çıkabildiği yazar.
- **Bağlı ağ** kartı şu an bağlı olduğun Wi-Fi'ı gösterir. Ağ hotspot listendeyse yanında "Hotspot" etiketi olur.
- **Bu ağda harcanan** kartı bugün ve bu ay ne kadar veri harcandığını, sınır koyduysan sınırın ne kadarının dolduğunu gösterir.

### Uygulamalar

- **Şu an internet kullananlar:** O anda veri harcayan uygulamalar saniyelik hız ve günlük toplamla listelenir.
  - **Engelle:** Uygulamanın Tasarruf Modu'ndaki iznini kaldırır.
  - **Kapat:** Uygulamayı hemen kapatır. Kaydedilmemiş işlerin kaybolabileceği için önce sorar.
  - Mod açıkken izinsiz bir uygulama internete çıkmaya çalışırsa "Engellendi · internete çıkmaya çalışıyor" yazar.
- **Tüm uygulamalar:** Bilgisayarındaki uygulamalar listelenir. Her satırdaki anahtarla uygulamayı **İzinli** ya da **Engelli** yap. Üstteki arama kutusuyla uygulama bulabilirsin.
- **Uygulama ekle:** Listede olmayan bir program için `.exe` dosyasını seç.

### Kullanım

- Üstten dönemi seç: **Bugün**, **Bu hafta** ya da **Bu ay**.
- **Ağlar** listesinde her Wi-Fi ağında ne kadar veri harcandığı görünür. Bu ay görünümünde sınırı olan ağlarda harcanan ve sınır birlikte yazar, örneğin "12 GB / 60 GB".
- Bir ağa tıklayınca **Bu ağda en çok harcayan uygulamalar** açılır. Bu bilgi yalnızca VeriKalkan açıkken (tepside de olur) toplanır.

### Ayarlar

- **Hotspot ağlarım:** Bu ağlara bağlanınca Tasarruf Modu kendiliğinden açılır.
  - **Şu anki ağı ekle:** Bağlı olduğun ağı listeye ekler.
  - **Başka ağ ekle:** Bilgisayarın daha önce bağlandığı ağlardan birini seç ya da ağın adını yaz. Hotspot'a bağlı olmadan da ekleyebilirsin.
  - **Aylık sınır:** Her ağın yanındaki kutuya GB olarak yaz. 0 sınır yok demektir.
  - **Kaldır:** Ağı listeden çıkarır.
- **Bu ağı ölçülü bağlantı yap:** Hotspot ağların için bu kendiliğinden açılır. Hotspot olmayan bir ağın da hep ölçülü kalmasını istersen buradan aç. Elle verdiğin karar geçerli kalır: hotspot'ta kapatırsan uygulama yeniden açmaz.
- **Windows ile başlat:** Bilgisayar açılınca VeriKalkan tepside hazır bekler.
- **Tema:** Sistem, Açık ya da Koyu.
- **Her şeyi sıfırla:** Tasarruf Modu'nu kapatır, bütün izinleri ve ayarları siler, bilgisayarı VeriKalkan'dan önceki haline döndürür.

### Tepsi simgesi ve bildirimler

- Pencereyi kapatınca VeriKalkan saatin yanındaki simgede çalışmaya devam eder. Simgeye tıklayınca pencere açılır.
- Simgeye sağ tıklayınca şu seçenekler çıkar: **Tasarruf Modu** (aç/kapat), **Pencereyi aç**, **Çıkış**.
- Mod açıkken **Çıkış** dersen uygulama sorar:
  - **Açık kalsın:** VeriKalkan kapalıyken de koruma sürer.
  - **Kapat ve çık:** Her şey eski haline döner.
- Bildirimler ekranın sağ altında şu durumlarda çıkar:
  - hotspot'a bağlanınca ya da ayrılınca,
  - yeni bir ağ hotspot'a benziyorsa ("listeye ekleyeyim mi?"),
  - bir uygulama arka planda çok veri harcayınca (**Kapat** / **Engelle** düğmeleriyle),
  - aylık sınırın %80'ine gelince ve sınıra ulaşınca.

### VPN kullanıyorsan

- **VPN uygulamasına izin ver:** Tasarruf Modu açıkken VPN uygulaması da izinli olmalı, yoksa VPN bağlanamaz. Uygulamalar sayfasında VPN programını (ör. OpenVPN Connect) izinli yap.
- **Engelleme VPN'de de çalışır:** İzinsiz uygulama VPN üzerinden de internete çıkamaz.
- **Hotspot tanıma değişmez:** VPN açıkken de altta bağlı olunan Wi-Fi ağı okunur; otomatik açma ve sınırlar o ağa göre çalışır.
- **Ağ sayaçları doğru kalır:** Ağ başına sayaç Wi-Fi'dan geçen her şeyi sayar; VPN'in şifreleme payı (genelde %5–15) da buna dahildir.
- **Anlık uygulama listesi:** VPN'den geçen uygulamalar kendi adlarıyla görünür. VPN uygulaması da listede görünür; onun harcadığı, içinden geçen uygulamaların toplamı artı şifreleme payıdır. Bu yüzden VPN açıkken uygulamaların toplamı ağın gerçek kullanımından fazla görünür.
- **Sınırlar:**
  - VPN çekirdekte çalışıyorsa (ör. OpenVPN "Data Channel Offload", WireGuard), şifreli trafik VPN uygulaması yerine "Windows sistemi" altında görünebilir.
  - Windows'un kendi VPN'i (IKEv2, SSTP, L2TP) ve çekirdekte çalışan VPN'ler Tasarruf Modu açıkken bağlanamayabilir. Bu durumda modu kapatıp bağlan, sonra yeniden aç.
  - VPN'in "internet kesici" (kill switch) özelliği kendi kurallarını ekler. VeriKalkan'ın kurallarıyla birlikte çalışır, ama mod kapanınca internet yine VPN'in kendi ayarına bağlıdır.

## Bilmen gerekenler (sınırlar)

- **Ölçüm farkı:** VeriKalkan'ın ve Windows'un ölçtüğü veri, operatörünün saydığından **%3–5 farklı** olabilir. Kesin rakam operatörün uygulamasındakidir.
- **Açık bağlantıların kesilmesi:** Mod açılınca izinsiz uygulamaların açık bağlantıları kesilir. Ancak Windows bunu yalnızca **IPv4 TCP** bağlantıları için sağlar. IPv6 ve UDP tabanlı (QUIC, bazı oyun ve görüntülü görüşme) bağlantılar, uygulama yeniden bağlanmaya çalışana kadar kısa bir süre devam edebilir. Yeni bağlantıların hepsi engellenir.
- **Geçmiş süresi:** Windows yalnızca son **59 günün** ağ kullanımını verir. VeriKalkan kurulduktan sonraki veriler 90 gün saklanır.
- **Wi-Fi adı:** Windows 11 24H2 ve sonrasında Wi-Fi adını okumak konum izni isteyebilir. Ad okunamazsa uygulama seni Konum ayarlarına yönlendirir.
- **Bildirimler:** Bildirimler VeriKalkan'ın kendi penceresinde görünür. Bu yüzden Windows'un "Rahatsız etme" modu açıkken de görünürler.
- **Kurumsal bilgisayarlar:** Güvenlik duvarını kurum yönetiyorsa (grup ilkesi) VeriKalkan ayar değiştiremez ve bunu söyler.

## Verilerin nerede?

Her şey `%AppData%\VeriKalkan` klasöründe:

| Dosya | İçinde ne var |
|---|---|
| `settings.json` | Ayarlar, hotspot ağların ve sınırları |
| `apps.json` | İzinli, engelli ve senin eklediğin uygulamalar |
| `protection.json` | Tasarruf Modu'nun durumu ve geri dönmek için gerekenler |
| `usage.json` | Her ağın günlük kullanımı |
| `app-usage.json` | Uygulamaların ağ ve gün bazında kullanımı |
| `metered.json` | VeriKalkan'ın ölçülü yaptığı Wi-Fi ağları ve elle verdiğin kararlar |
| `icons\` | Uygulama simgeleri önbelleği |
| `hata.log` | Beklenmeyen hatalar |

## Kaldırma

1. **Ayarlar → Her şeyi sıfırla.** Tasarruf Modu'nu kapatır, bütün VeriKalkan kurallarını siler, Windows ayarlarını geri yükler ve başlangıç görevini kaldırır.
2. Tepsi simgesine sağ tıkla ve **Çıkış**'a tıkla.
3. `VeriKalkan.exe` dosyasını ve `%AppData%\VeriKalkan` klasörünü sil.

## Acil durum: uygulama açılmıyorsa

Uygulama açılmıyorsa internet ayarlarını elle geri alabilirsin:

1. **Başlat**'a sağ tıkla ve **Terminal (Yönetici)** ya da **Windows PowerShell (Yönetici)** seç.
2. Depodaki `scripts\Acil-Durum.ps1` betiğini kullan. Betik:
   - VeriKalkan'ın kapattığı Windows kurallarını yeniden açar,
   - giden trafik ayarını eski haline döndürür,
   - VeriKalkan kurallarını siler,
   - VeriKalkan'ın ölçülü yaptığı Wi-Fi ağlarını eski haline döndürür.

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

## Nasıl çalışır?

- **Tasarruf Modu açılırken:**
  1. Mevcut ayarlar diske kaydedilir.
  2. Windows Güvenlik Duvarı'nda giden trafik varsayılan olarak engellenir.
  3. Windows'ta zaten açık olan giden izin kuralları geçici olarak kapatılır, yoksa bu kurallar engeli deler. "Temel Ağ" (Core Networking) kuralları bundan hariçtir.
  4. İzinli uygulamalar için izin kuralları eklenir.
- **Her zaman açık sistem izinleri:** Alan adı çözme (DNS), adres alma (DHCP) ve Ağ Konum Farkındalığı hizmeti. Bunlar olmadan Windows "İnternet yok" der.
- **Kapanırken:** Eklenen kurallar silinir, kapatılan kurallar geri açılır, eski ayarlar geri yüklenir.
- **Kuralların grubu:** VeriKalkan'ın eklediği her kural "VeriKalkan" grubundadır.
- **Ölçülü bağlantı:** Hotspot ağları (mod açıksa bağlı ağ da) zaten ölçülü değilse `netsh wlan set profileparameter cost=Fixed` ile ölçülü yapılır ve adı `metered.json` dosyasına yazılır. Hotspot listesinden çıkınca (diğer ağlarda mod kapanınca) yalnızca bu ağlar `cost=Unrestricted` ile geri alınır. Ayarlar'dan elle değiştirdiğin ağlara dokunulmaz.
- **Ölçümler:**
  - Anlık uygulama kullanımı Windows'un ağ olay kaydından (ETW) okunur ve yalnızca Wi-Fi bağdaştırıcısından internete giden trafik sayılır.
  - Ağ başına sayaç Windows'un kendi veri kullanım ölçümünden gelir.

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
  History/            Ağ başına sayaç, uygulama geçmişi, aylık sınırlar
  Startup/            Windows ile başlatma (Görev Zamanlayıcı)
  Storage/            JSON dosyaları ve ayarlar
src/VeriKalkan.App    WPF arayüzü (WPF-UI, MVVM)
tests/VeriKalkan.Tests  xUnit testleri
scripts/Acil-Durum.ps1  Elle geri alma betiği
scripts/VeriKalkan-Guncelle.cmd  Tek tıkla güncelleme
docs/                 README görüntüleri
```
