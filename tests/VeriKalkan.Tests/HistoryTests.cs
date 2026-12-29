using VeriKalkan.Core.Apps;
using VeriKalkan.Core.History;
using VeriKalkan.Core.Network;
using VeriKalkan.Core.Storage;
using VeriKalkan.Core.Usage;

namespace VeriKalkan.Tests;

public class HistoryTests : IDisposable
{
    private const long MB = 1024 * 1024;
    private readonly TempDirectory _dir = new();
    private readonly JsonStore _store;
    private readonly FakeNetworkUsageReader _reader = new();
    private readonly FakeNetworkMonitor _network = new();
    private static readonly DateOnly Today = DateOnly.FromDateTime(DateTime.Now);

    public HistoryTests() => _store = new JsonStore(_dir.Path);

    public void Dispose() => _dir.Dispose();

    private NetworkUsageCounter NewCounter(Func<long?>? adapter = null) => new(_store, _reader, _network, adapter);

    [Theory]
    [InlineData("2026-12-11", "2026-12-07")] // cuma → pazartesi
    [InlineData("2026-12-07", "2026-12-07")] // pazartesi
    [InlineData("2026-12-13", "2026-12-07")] // pazar → aynı haftanın pazartesisi
    public void Hafta_pazartesi_baslar(string today, string monday)
    {
        var (from, to) = UsageDays.Range(UsagePeriod.Week, DateOnly.Parse(today));
        Assert.Equal(DateOnly.Parse(monday), from);
        Assert.Equal(DateOnly.Parse(today), to);
        Assert.Equal(new DateOnly(2026, 12, 1), UsageDays.Range(UsagePeriod.Month, DateOnly.Parse(today)).From);
    }

    [Fact]
    public async Task Her_ag_ayri_sayilir_ve_en_cok_harcayan_once_gelir()
    {
        _reader.Data["Ev"] = new() { [Today] = 100 * MB, [Today.AddDays(-1)] = 50 * MB };
        _reader.Data["Telefonum"] = new() { [Today] = 300 * MB, [Today.AddDays(-40)] = 1 * MB };
        var counter = NewCounter();
        await counter.FullScanAsync();

        var day = counter.ByNetwork(Today, Today);
        Assert.Equal(["Telefonum", "Ev"], day.Select(n => n.Network));
        Assert.Equal(150 * MB, counter.Total("Ev", Today.AddDays(-1), Today));

        // Diske yazıldı: yeni sayaç aynı sayıları okur.
        Assert.Equal(300 * MB, NewCounter().Total("Telefonum", Today, Today));
    }

    [Fact]
    public async Task Windows_eski_gunu_silse_de_kayit_kalir()
    {
        _reader.Data["Ev"] = new() { [Today.AddDays(-5)] = 70 * MB };
        await NewCounter().FullScanAsync();
        _reader.Data["Ev"].Clear();
        var counter = NewCounter();
        await counter.FullScanAsync();
        Assert.Equal(70 * MB, counter.Total("Ev", Today.AddDays(-7), Today));
    }

    [Fact]
    public async Task Sonraki_acilista_yalnizca_son_taramadan_beri_gecen_gunler_okunur()
    {
        _reader.Data["Ev"] = new() { [Today] = 10 * MB, [Today.AddDays(-20)] = 5 * MB };
        await NewCounter().FullScanAsync();
        Assert.Equal(UsageDays.Oldest(Today), _reader.LastFrom);

        await NewCounter().FullScanAsync();
        Assert.Equal(Today.AddDays(-1), _reader.LastFrom);
        Assert.Equal(15 * MB, NewCounter().Total("Ev", Today.AddDays(-30), Today));
    }

    [Fact]
    public void Eski_surumun_boslukla_biten_ag_adi_birlestirilir()
    {
        var data = new NetworkUsageData();
        data.Networks["Telefonum "] = new() { [UsageDays.Key(Today)] = 30 * MB };
        data.Networks["Telefonum"] = new() { [UsageDays.Key(Today)] = 5 * MB };
        _store.Save("usage", data);

        var row = Assert.Single(NewCounter().ByNetwork(Today, Today));
        Assert.Equal(("Telefonum", 35 * MB), row);
    }

    [Fact]
    public async Task Windows_okunamazsa_bagdastirici_farki_kullanilir_ve_sifirlanma_eksiye_dusurmez()
    {
        _reader.Fail = true;
        _network.Set(new NetworkSnapshot("Telefonum", true, false));
        long? adapter = 1000 * MB;
        var counter = NewCounter(() => adapter);

        await counter.RefreshCurrentAsync(); // ilk okuma: yalnızca başlangıç noktası
        adapter = 1010 * MB;
        await counter.RefreshCurrentAsync();
        adapter = 3 * MB; // bağdaştırıcı sayacı sıfırlandı
        await counter.RefreshCurrentAsync();

        Assert.True(counter.UsingFallback);
        Assert.Equal(13 * MB, counter.Total("Telefonum", Today, Today));
    }

    private static ProcessIdentity Id(string key) =>
        new(1, key, key, ProcessCategory.App, new AppInfo { Id = key, Name = key, Kind = AppKind.Desktop, ExePath = $@"C:\{key}.exe" }, true, true);

    [Fact]
    public void Uygulama_gecmisi_ag_ve_gune_gore_tutulur_gece_yarisi_bolunur()
    {
        var history = new AppUsageHistory(_store, null, _network);
        var yesterday = Today.AddDays(-1).ToDateTime(new TimeOnly(23, 59, 59));
        var today = Today.ToDateTime(new TimeOnly(0, 0, 1));
        history.Record(new UsageSample(yesterday, [(Id("steam"), 40 * MB)]), "Telefonum");
        history.Record(new UsageSample(today, [(Id("steam"), 10 * MB), (Id("chrome"), 20 * MB)]), "Telefonum");
        history.Record(new UsageSample(today, [(Id("steam"), 99 * MB)]), "Ev");
        history.Record(new UsageSample(today, [(Id("steam"), 99 * MB)]), null); // ağ bilinmiyor: yazılmaz
        history.Flush();

        var reloaded = new AppUsageHistory(_store, null, _network);
        var todayTop = reloaded.TopApps("Telefonum", Today, Today);
        Assert.Equal(["chrome", "steam"], todayTop.Select(a => a.Key));
        Assert.Equal(10 * MB, todayTop[1].Bytes);
        Assert.Equal(50 * MB, reloaded.TopApps("Telefonum", Today.AddDays(-1), Today).Single(a => a.Key == "steam").Bytes);
        Assert.Equal(@"C:\steam.exe", todayTop[1].App?.ExePath);
        Assert.Equal(109 * MB, reloaded.TodayByApp(Today)["steam"]);
    }

    [Fact]
    public async Task Her_hotspotun_siniri_ayri_ve_ayda_bir_kez_uyarir()
    {
        var settings = new SettingsStore(_store);
        settings.Update(s =>
        {
            s.HotspotNetworks.AddRange(["Telefonum", "Tablet", "Sinirsiz"]);
            s.SetQuota("Telefonum", 1);
            s.SetQuota("Tablet", 2);
            s.SetQuota("Ev", 1); // hotspot değil: sınırı sayılmaz
        });
        _reader.Data["Telefonum"] = new() { [Today] = 700 * MB };
        _reader.Data["Tablet"] = new() { [Today] = 1700 * MB }; // 2 GB'nin %83'ü
        _reader.Data["Sinirsiz"] = new() { [Today] = 9000 * MB };
        _reader.Data["Ev"] = new() { [Today] = 5000 * MB };
        var counter = NewCounter();
        await counter.FullScanAsync();
        var quota = new QuotaWatcher(counter, settings);
        var alerts = new List<QuotaAlert>();
        quota.Warning += (_, a) => alerts.Add(a);

        Assert.Equal(["Telefonum", "Tablet"], quota.Statuses(Today).Select(q => q.Network));
        Assert.Null(quota.StatusOf("Ev", Today));

        quota.Check(Today);
        var tablet = Assert.Single(alerts);
        Assert.Equal(("Tablet", false), (tablet.Network, tablet.Reached));

        // Telefonum sınırı doğrudan aşar: yalnızca "ulaştın" uyarısı gelir.
        _reader.Data["Telefonum"][Today] = 1100 * MB;
        await counter.FullScanAsync();
        quota.Check(Today);
        quota.Check(Today);
        Assert.Equal(2, alerts.Count);
        Assert.Equal(("Telefonum", true), (alerts[1].Network, alerts[1].Reached));

        // Tablet de sınıra ulaşır: ikinci, ayrı uyarı.
        _reader.Data["Tablet"][Today] = 2100 * MB;
        await counter.FullScanAsync();
        quota.Check(Today);
        Assert.Equal(3, alerts.Count);
        Assert.Equal(("Tablet", true), (alerts[2].Network, alerts[2].Reached));

        quota.Check(Today.AddMonths(1)); // yeni ay: bu ayın verisi yok, uyarı yok
        Assert.Equal(3, alerts.Count);
    }
}

public class BrowserTests
{
    [Theory]
    [InlineData(@"C:\Program Files\Google\Chrome\Application\chrome.exe", true)]
    [InlineData(@"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe", true)]
    [InlineData(@"C:\Users\a\AppData\Local\Programs\Opera\launcher.exe", true)]
    [InlineData(@"C:\Users\a\AppData\Local\Yandex\YandexBrowser\Application\browser.exe", true)]
    [InlineData(@"C:\Games\Launcher\launcher.exe", false)]
    [InlineData(@"C:\Program Files (x86)\Steam\steam.exe", false)]
    public void Tarayicilar_tanınır(string exe, bool expected)
    {
        var app = new VeriKalkan.Core.Apps.AppInfo { Id = exe, Name = "x", Kind = VeriKalkan.Core.Apps.AppKind.Desktop, ExePath = exe };
        Assert.Equal(expected, VeriKalkan.Core.Apps.Browsers.IsBrowser(app));
    }
}
