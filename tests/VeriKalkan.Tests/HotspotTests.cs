using VeriKalkan.Core.Apps;
using VeriKalkan.Core.Firewall;
using VeriKalkan.Core.Network;
using VeriKalkan.Core.Protection;
using VeriKalkan.Core.Startup;
using VeriKalkan.Core.Storage;
using VeriKalkan.Core.Usage;

namespace VeriKalkan.Tests;

public class HotspotTests : IDisposable
{
    private readonly TempDirectory _dir = new();
    private readonly FakeNetworkMonitor _network = new();
    private readonly SettingsStore _settings;
    private readonly ProtectionManager _protection;
    private readonly HotspotAutomation _automation;
    private readonly List<HotspotEvent> _events = [];

    public HotspotTests()
    {
        var store = new JsonStore(_dir.Path);
        _settings = new SettingsStore(store);
        _protection = new ProtectionManager(new FakeFirewallService(), store, new AllowListStore(store), new RuleBuilder(new NoPackages()));
        _automation = new HotspotAutomation(_network, _settings, _protection);
        _automation.Notify += (_, e) => _events.Add(e);
        _settings.Update(s => s.HotspotNetworks.Add("Telefonum"));
    }

    public void Dispose() => _dir.Dispose();

    private Task ConnectAsync(string? name, bool metered = false, bool hidden = false)
    {
        _network.Set(new NetworkSnapshot(name, metered, hidden));
        return _automation.EvaluateAsync(listChanged: false);
    }

    private HotspotEventKind[] Kinds() => _events.Select(e => e.Kind).ToArray();

    [Fact]
    public async Task Hotspota_baglaninca_acilir_ayrilinca_kapanir()
    {
        await ConnectAsync("Ev");
        Assert.False(_protection.IsOn);

        await ConnectAsync("telefonum"); // büyük/küçük harf fark etmez
        Assert.True(_protection.IsOn);

        await ConnectAsync("Ev");
        Assert.False(_protection.IsOn);
        Assert.Equal([HotspotEventKind.AutoEnabled, HotspotEventKind.AutoDisabled], Kinds());
        Assert.Equal("telefonum", _events[1].Network);
    }

    [Fact]
    public async Task Acilista_hotspottaysa_mod_acilir()
    {
        await ConnectAsync("Telefonum");
        Assert.True(_protection.IsOn);
    }

    [Fact]
    public async Task Kullanici_modu_elle_degistirirse_cekismez()
    {
        await ConnectAsync("Telefonum");
        await _protection.DisableAsync(); // kullanıcı kapattı
        await _automation.EvaluateAsync(listChanged: false); // aynı ağ: tekrar açılmaz
        Assert.False(_protection.IsOn);

        await ConnectAsync("Ev");
        await _protection.EnableAsync(); // evde elle açtı
        await ConnectAsync(null); // hotspottan ayrılmadı: kapatılmaz
        Assert.True(_protection.IsOn);
    }

    [Fact]
    public async Task Su_anki_ag_listeye_eklenince_mod_acilir()
    {
        await ConnectAsync("Kafe");
        _settings.Update(s => s.HotspotNetworks.Add("Kafe"));
        await _automation.EvaluateAsync(listChanged: true);
        Assert.True(_protection.IsOn);
    }

    [Fact]
    public async Task Olculu_ag_icin_bir_kez_hotspot_onerisi_yapilir()
    {
        await ConnectAsync("Baskasinin telefonu", metered: true);
        await ConnectAsync("Ev");
        await ConnectAsync("Baskasinin telefonu", metered: true);
        Assert.Equal([HotspotEventKind.SuggestHotspot], Kinds());

        _settings.Update(s => s.IgnoredNetworks.Add("Diger"));
        await ConnectAsync("Diger", metered: true);
        await ConnectAsync("Telefonum", metered: true); // zaten listede: öneri yok, mod açılır
        Assert.Equal([HotspotEventKind.SuggestHotspot, HotspotEventKind.AutoEnabled], Kinds());
    }

    [Fact]
    public async Task Ad_okunamazsa_bir_kez_uyarir()
    {
        await ConnectAsync(null, hidden: true);
        await ConnectAsync(null, hidden: true);
        Assert.Equal([HotspotEventKind.NameHidden], Kinds());
    }

    [Fact]
    public async Task Ag_kisa_sure_gidip_gelirse_beklenir()
    {
        var automation = new HotspotAutomation(_network, _settings, _protection, settle: TimeSpan.FromMilliseconds(300));
        automation.Start();
        _network.Set(new NetworkSnapshot("Telefonum", false, false));
        _network.Set(new NetworkSnapshot(null, false, false));
        _network.Set(new NetworkSnapshot("Telefonum", false, false));
        Assert.False(_protection.IsOn); // henüz karar verilmedi
        await Task.Delay(1500, TestContext.Current.CancellationToken);
        Assert.True(_protection.IsOn);
        automation.Dispose();
    }

    [Fact]
    public void Baslangic_gorevi_en_yuksek_yetkiyle_tepside_acar()
    {
        var xml = ScheduledStartupTask.BuildXml(@"C:\Program Files\VeriKalkan\VeriKalkan.exe", @"PC\Ali & Veli");
        Assert.Contains("<RunLevel>HighestAvailable</RunLevel>", xml);
        Assert.Contains("<LogonTrigger>", xml);
        Assert.Contains(@"<Command>""C:\Program Files\VeriKalkan\VeriKalkan.exe""</Command>", xml);
        Assert.Contains("<Arguments>--tepside</Arguments>", xml);
        Assert.Contains(@"PC\Ali &amp; Veli", xml);
        Assert.Contains("<DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>", xml);
    }

    private sealed class NoPackages : IPackageLocator
    {
        public PackageLocation? Find(string familyName) => null;
    }
}

public class BackgroundUsageTests
{
    private const long MB = 1024 * 1024;
    private bool _onHotspot = true;
    private readonly HashSet<string> _windowed = [];
    private readonly BackgroundUsageWatcher _watcher;
    private readonly Dictionary<string, long> _totals = [];
    private DateTime _now = new(2026, 12, 11, 20, 0, 0);

    public BackgroundUsageTests() =>
        _watcher = new BackgroundUsageWatcher(null, () => _onHotspot, new StubWindows(_windowed));

    private sealed class StubWindows(HashSet<string> keys) : IWindowedApps
    {
        public bool HasVisibleWindow(string key) => keys.Contains(key);
    }

    /// <summary>Her dakika <paramref name="mbPerMinute"/> harcayan bir uygulamayı ilerletir.</summary>
    private List<BackgroundAlert> Run(string key, int minutes, long mbPerMinute, bool canClose = true, bool canBlock = true)
    {
        var alerts = new List<BackgroundAlert>();
        for (var i = 0; i < minutes; i++)
        {
            _now = _now.AddMinutes(1);
            _totals[key] = _totals.GetValueOrDefault(key) + mbPerMinute * MB;
            var usage = new LiveAppUsage
            {
                Key = key,
                Name = key,
                Category = ProcessCategory.App,
                CanClose = canClose,
                CanBlock = canBlock,
                TodayBytes = _totals[key],
            };
            alerts.AddRange(_watcher.Observe([usage], _now));
        }
        return alerts;
    }

    [Fact]
    public void On_dakikada_50_MB_asan_penceresiz_uygulama_icin_uyarir()
    {
        Run("steam", 1, 0); // ilk görülme: başlangıç toplamı sayılmaz
        var alerts = Run("steam", 10, 6);
        var alert = Assert.Single(alerts);
        Assert.Equal("steam", alert.Key);
        Assert.True(alert.Bytes > 50 * MB);
    }

    [Fact]
    public void Yavas_harcayan_uyarilmaz()
    {
        Run("steam", 1, 0);
        Assert.Empty(Run("steam", 60, 4)); // 10 dakikada 40 MB
    }

    [Fact]
    public void Penceresi_acik_uygulama_uyarilmaz()
    {
        _windowed.Add("chrome");
        Run("chrome", 1, 0);
        Assert.Empty(Run("chrome", 20, 10));
    }

    [Fact]
    public void Hotspot_disinda_uyarilmaz_ve_sayilmaz()
    {
        _onHotspot = false;
        Run("steam", 1, 0);
        Assert.Empty(Run("steam", 20, 10));
        _onHotspot = true;
        Assert.Empty(Run("steam", 4, 10)); // evde harcanan sayılmadı
    }

    [Fact]
    public void Ayni_uygulama_bir_saat_icinde_tekrar_uyarilmaz()
    {
        Run("steam", 1, 0);
        Assert.Single(Run("steam", 30, 10));
        Assert.Single(Run("steam", 60, 10)); // bir saat sonra yeniden
    }

    [Fact]
    public void Kapatilamayan_ve_engellenemeyen_uyarilmaz()
    {
        Run("svc", 1, 0, canClose: false, canBlock: false);
        Assert.Empty(Run("svc", 20, 10, canClose: false, canBlock: false));
    }
}
