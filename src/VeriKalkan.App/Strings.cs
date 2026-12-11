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
    public const string QuotaFormat = "{0} kotanın %{1}'i kullanıldı";
    public const string NoQuota = "Aylık kota belirlemedin. Ayarlar'dan ekleyebilirsin.";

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

    // Ayarlar
    public const string SettingsTitle = "Ayarlar";
    public const string SectionHotspot = "Hotspot";
    public const string SectionData = "Veri";
    public const string SectionGeneral = "Genel";
    public const string MyHotspots = "Hotspot ağlarım";
    public const string MyHotspotsHint = "Bu ağlara bağlanınca Tasarruf Modu kendiliğinden açılır.";
    public const string AddCurrentNetwork = "Şu anki ağı ekle";
    public const string NoHotspots = "Henüz hotspot ağı eklemedin.";
    public const string Remove = "Kaldır";
    public const string MonthlyQuota = "Aylık kota";
    public const string MonthlyQuotaHint = "Kotanın %80'ine gelince seni uyarırım. 0 yazarsan kota olmaz.";
    public const string Gigabyte = "GB";
    public const string MeteredConnection = "Bu ağı ölçülü bağlantı yap";
    public const string MeteredConnectionHint = "Windows da bu ağda güncelleme gibi işleri erteler.";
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
}
