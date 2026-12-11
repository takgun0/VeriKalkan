namespace VeriKalkan.App;

/// <summary>
/// Arayüzdeki tüm metinler. Bir ifadeyi değiştirmek için yalnızca bu dosyayı düzenlemen yeterli.
/// Kural: teknik terim yok, kısa ve sade cümleler.
/// </summary>
public static class Strings
{
    public const string AppName = "VeriKalkan";
    public const string UnexpectedError = "Beklenmeyen bir sorun oldu. Uygulamayı kapatıp tekrar açmayı dene.";
    public const string FakeModeSuffix = " (deneme modu)";

    // Hatalar ve kurtarma
    public const string ErrorTitle = "Bir sorun oldu";
    public const string ErrorManagedByPolicy = "Bu bilgisayarın ağ ayarları kurumun tarafından yönetiliyor. VeriKalkan burada değişiklik yapamıyor.";
    public const string ErrorAccessDenied = "VeriKalkan'ın yönetici olarak çalışması gerekiyor. Uygulamayı kapatıp sağ tıklayarak \"Yönetici olarak çalıştır\" ile aç.";
    public const string ErrorFirewallUnavailable = "Bilgisayarındaki başka bir güvenlik programı ağ korumasını yönetiyor. Bu durumda Tasarruf Modu açılamıyor.";
    public const string ErrorUnknown = "Ayarlar değiştirilemedi. Uygulamayı kapatıp tekrar aç.";
    public const string RecoveredTitle = "Düzeltildi";
    public const string RecoveredOff = "VeriKalkan geçen sefer beklenmedik şekilde kapanmıştı. İnternet ayarların eski haline döndürüldü.";
    public const string RecoveredOn = "Tasarruf Modu açıktı ama bazı ayarlar bozulmuştu. Düzeltildi.";

    // Menü
    public const string NavHome = "Ana Sayfa";
    public const string NavApps = "Uygulamalar";
    public const string NavUsage = "Kullanım";
    public const string NavSettings = "Ayarlar";

    // Ana Sayfa
    public const string HomeTitle = "Ana Sayfa";
    public const string SaverMode = "Tasarruf Modu";
    public const string SaverOnStatusFormat = "Sadece izin verdiğin {0} uygulama internete çıkabiliyor.";
    public const string SaverOnNoApps = "Hiçbir uygulama internete çıkamıyor. Uygulamalar sayfasından izin verebilirsin.";
    public const string SaverOffStatus = "Kapalı. Tüm uygulamalar internete çıkabiliyor.";
    public const string SaverTurningOn = "Açılıyor…";
    public const string SaverTurningOff = "Kapatılıyor…";
    public const string ConnectedNetwork = "Bağlı ağ";
    public const string NotConnected = "Bağlı değil";
    public const string HotspotBadge = "Hotspot";
    public const string UsageOnThisNetwork = "Bu ağda harcanan";
    public const string Today = "Bugün";
    public const string ThisMonth = "Bu ay";
    public const string QuotaFormat = "{0}: bu ay {1} / {2} · %{3}";
    public const string QuotaNoHotspots = "Sınır, hotspot ağlarında harcananı sayar. Ayarlar'dan hotspot ağını ekle.";
    public const string NoQuota = "Hotspot'ların için aylık sınır koymadın. Ayarlar'dan ekleyebilirsin.";
    public const string NoQuotaForThis = "Bu hotspot için aylık sınır koymadın. Ayarlar'dan ekleyebilirsin.";

    // Uygulamalar
    public const string AppsTitle = "Uygulamalar";
    public const string AppsSubtitle = "Tasarruf Modu açıkken sadece izin verdiğin uygulamalar internete çıkabilir.";
    public const string SearchPlaceholder = "Uygulama ara";
    public const string AddApp = "Uygulama ekle";
    public const string AddAppDialogTitle = "İzin vermek istediğin uygulamayı seç";
    public const string AddAppFilter = "Uygulamalar (*.exe)|*.exe";
    public const string ActiveNow = "Şu an internet kullananlar";
    public const string ActiveNowEmpty = "Şu an internet kullanan bir uygulama yok.";
    public const string LiveDetailFormat = "{0}/sn · Bugün {1}";
    public const string LiveBlockedAttempt = "Engellendi · internete çıkmaya çalışıyor";
    public const string Block = "Engelle";
    public const string Close = "Kapat";
    public const string CloseConfirmTitleFormat = "{0} kapatılsın mı?";
    public const string CloseConfirmText = "Uygulama hemen kapanır. Kaydedilmemiş işlerin varsa kaybolabilir.";
    public const string CloseFailedFormat = "{0} kapatılamadı. Uygulamayı kendin kapatmayı dene.";
    public const string AlwaysBlocked = "Her zaman engelli";
    public const string WindowsServiceApp = "Windows hizmeti";
    public const string AllApps = "Tüm uygulamalar";
    public const string NoAppsFound = "Aramana uyan bir uygulama bulunamadı.";
    public const string Allowed = "İzinli";
    public const string Blocked = "Engelli";
    public const string StoreApp = "Microsoft Store uygulaması";
    public const string DesktopApp = "Masaüstü uygulaması";
    public const string CustomApp = "Senin eklediğin uygulama";
    public const string AppsLoading = "Uygulamalar aranıyor…";

    // Kullanım
    public const string UsageTitle = "Kullanım";
    public const string UsageSubtitle = "Hangi ağda ne kadar veri harcadığını gör. Bir ağa tıklayınca en çok harcayan uygulamalar açılır.";
    public const string PeriodDay = "Bugün";
    public const string PeriodWeek = "Bu hafta";
    public const string PeriodMonth = "Bu ay";
    public const string SectionNetworks = "Ağlar";
    public const string NoNetworkUsage = "Bu dönemde hiçbir Wi-Fi ağında veri harcanmadı.";
    public const string TopAppsOnNetwork = "Bu ağda en çok harcayan uygulamalar";
    public const string NoAppHistory = "Uygulama bilgisi VeriKalkan açıkken toplanır. Bu dönem için henüz yok.";
    public const string UsageLoading = "Ağlar okunuyor…";

    // Kota
    public const string QuotaWarningTitleFormat = "{0}: sınırın %80'ine geldin";
    public const string QuotaWarningTextFormat = "Bu ay bu ağda {0} harcadın. Aylık sınırın {1}.";
    public const string QuotaReachedTitleFormat = "{0}: aylık sınıra ulaştın";
    public const string QuotaReachedTextFormat = "Bu ay bu ağda {0} harcadın, sınırın {1}. Gerekmeyen uygulamaları kapatmanı öneririm.";

    // Ayarlar
    public const string SettingsTitle = "Ayarlar";
    public const string SectionHotspot = "Hotspot";
    public const string SectionData = "Veri";
    public const string SectionGeneral = "Genel";
    public const string MyHotspots = "Hotspot ağlarım";
    public const string MyHotspotsHint = "Bu ağlara bağlanınca Tasarruf Modu kendiliğinden açılır. Her birine ayrı aylık sınır koyabilirsin.";
    public const string AddCurrentNetwork = "Şu anki ağı ekle";
    public const string AddOtherNetwork = "Başka ağ ekle";
    public const string AddOtherNetworkTitle = "Hotspot ağı ekle";
    public const string AddOtherNetworkText = "Bu bilgisayarın daha önce bağlandığı ağlardan birini seç ya da ağın adını yaz.";
    public const string AddOtherNetworkName = "Ağın adı";
    public const string Add = "Ekle";
    public const string NetworkQuota = "Aylık sınır";
    public const string NetworkQuotaHint = "0 = sınır yok";
    public const string NoHotspots = "Henüz hotspot ağı eklemedin.";
    public const string Remove = "Kaldır";
    public const string Gigabyte = "GB";
    public const string MeteredConnection = "Bu ağı ölçülü bağlantı yap";
    public const string MeteredConnectionHint = "Windows da bu ağda güncelleme gibi işleri erteler.";
    public const string BrowserSaver = "Chrome ve Edge'i de tasarrufa al";
    public const string BrowserSaverHint = "Tasarruf Modu açıkken sayfalar önceden yüklenmez, videolar kendiliğinden oynamaz, tarayıcı kapanınca arka planda çalışmaz. Bu sırada tarayıcı menüsünde \"kuruluşunuz tarafından yönetiliyor\" yazısı görünür; mod kapanınca kalkar. Bazı değişiklikler tarayıcıyı yeniden açınca geçerli olur.";
    public const string StartWithWindows = "Windows ile başlat";
    public const string StartWithWindowsHint = "Bilgisayar açılınca VeriKalkan arka planda hazır bekler.";
    public const string Theme = "Tema";
    public const string ThemeHint = "Uygulamanın görünümü.";
    public const string ThemeSystem = "Sistem";
    public const string ThemeLight = "Açık";
    public const string ThemeDark = "Koyu";
    public const string ResetAll = "Her şeyi sıfırla";
    public const string ResetAllHint = "Tüm izinleri ve ayarları siler, bilgisayarını VeriKalkan'dan önceki haline döndürür.";
    public const string ResetConfirmTitle = "Her şey sıfırlansın mı?";
    public const string ResetConfirmText = "Tasarruf Modu kapanır, izin verdiğin uygulamalar ve tüm ayarların silinir. Bu işlem geri alınamaz.";
    public const string ResetConfirmYes = "Evet, sıfırla";
    public const string Cancel = "Vazgeç";
    public const string ResetDoneTitle = "Sıfırlandı";
    public const string ResetDoneText = "VeriKalkan ilk kurulduğu haline döndü.";
    public const string Ok = "Tamam";
    public const string NotOnWifi = "Şu an bir Wi-Fi ağına bağlı değilsin.";
    public const string NetworkNameHiddenTitle = "Wi-Fi adı okunamıyor";
    public const string NetworkNameHiddenText = "Hotspot ağını tanıyabilmem için Windows'ta konum iznini açman gerekiyor.";
    public const string OpenLocationSettings = "Konum ayarlarını aç";
    public const string NetworkNameHidden = "Adı okunamıyor";
    public const string MeteredFailed = "Bu ağın ayarı değiştirilemedi. Uygulamayı kapatıp tekrar aç.";
    public const string StartupFailed = "Windows ile başlatma ayarlanamadı. Uygulamayı kapatıp tekrar aç.";

    // İlk açılış sihirbazı
    public const string WizardStepFormat = "Adım {0} / 3";
    public const string WizardWelcomeTitle = "VeriKalkan'a hoş geldin";
    public const string WizardWelcomeText = "Bilgisayarın telefonunun hotspot'una bağlıyken arka plandaki programlar (güncellemeler, oyun indirmeleri, bulut eşitleme) haberin olmadan veri harcar. VeriKalkan, Tasarruf Modu açıkken sadece izin verdiğin uygulamaların internete çıkmasına izin verir.";
    public const string WizardStart = "Başlayalım";
    public const string WizardHotspotTitle = "Şu anki ağ hotspot mu?";
    public const string WizardHotspotTextFormat = "Şu an \"{0}\" ağına bağlısın. Bu, telefonunun hotspot'u mu? Öyleyse bu ağa her bağlandığında Tasarruf Modu kendiliğinden açılır.";
    public const string WizardHotspotNoNetwork = "Şu an bir Wi-Fi ağına bağlı değilsin. Telefonunun hotspot'una bağlanınca Ayarlar'daki \"Şu anki ağı ekle\" düğmesiyle ekleyebilirsin.";
    public const string WizardHotspotHidden = "Wi-Fi ağının adı okunamıyor. Konum iznini açtıktan sonra Ayarlar'daki \"Şu anki ağı ekle\" düğmesiyle ekleyebilirsin.";
    public const string WizardHotspotYes = "Evet, bu benim hotspot'um";
    public const string WizardHotspotNo = "Hayır";
    public const string WizardContinue = "Devam";
    public const string WizardBrowsersTitle = "Hangi uygulamalar internete çıkabilsin?";
    public const string WizardBrowsersText = "Tarayıcıların izinli olarak seçildi. Diğer uygulamalara daha sonra Uygulamalar sayfasından izin verebilirsin.";
    public const string WizardNoBrowsers = "Bilgisayarında tarayıcı bulunamadı. Uygulamalar sayfasından istediğin uygulamaya izin verebilirsin.";
    public const string WizardFinish = "Bitir";
    public const string WizardBack = "Geri";

    // Tepsi
    public const string TrayToolTipOn = "VeriKalkan · Tasarruf Modu açık";
    public const string TrayToolTipOff = "VeriKalkan · Tasarruf Modu kapalı";
    public const string TrayOpenWindow = "Pencereyi aç";
    public const string TrayExit = "Çıkış";
    public const string TrayHintTitle = "VeriKalkan arka planda çalışıyor";
    public const string TrayHintText = "Pencereyi kapatsan da seni korumaya devam eder. Saatin yanındaki simgeden açabilirsin.";
    public const string ExitConfirmTitle = "Koruma açık kalsın mı?";
    public const string ExitConfirmText = "Tasarruf Modu açık. Açık kalırsa VeriKalkan kapalıyken de sadece izin verdiğin uygulamalar internete çıkabilir.";
    public const string ExitKeepOn = "Açık kalsın";
    public const string ExitTurnOff = "Kapat ve çık";

    // Bildirimler
    public const string AutoEnabledTitle = "Hotspot ağına bağlandın";
    public const string AutoEnabledTextFormat = "{0} ağında Tasarruf Modu açıldı. Sadece izin verdiğin uygulamalar internete çıkabilir.";
    public const string AutoDisabledTitle = "Hotspot ağından ayrıldın";
    public const string AutoDisabledText = "Tasarruf Modu kapandı. Tüm uygulamalar internete çıkabilir.";
    public const string SuggestHotspotTitleFormat = "{0} bir hotspot gibi görünüyor";
    public const string SuggestHotspotText = "Hotspot ağlarına ekleyeyim mi? Bu ağa bağlanınca Tasarruf Modu kendiliğinden açılır.";
    public const string SuggestHotspotYes = "Evet, ekle";
    public const string SuggestHotspotNo = "Hayır";
    public const string BackgroundAlertTitleFormat = "{0} arka planda {1} harcadı";
    public const string BackgroundAlertText = "Penceresi açık değil ama hotspot'ta veri harcamaya devam ediyor.";
    public const string BlockedDoneFormat = "{0} artık internete çıkamıyor.";
    public const string ClosedDoneFormat = "{0} kapatıldı.";
    public const string DismissNotification = "Bildirimi kapat";
}
