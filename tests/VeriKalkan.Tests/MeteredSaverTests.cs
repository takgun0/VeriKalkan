using VeriKalkan.Core.Network;
using VeriKalkan.Core.Storage;

namespace VeriKalkan.Tests;

public sealed class MeteredSaverTests : IDisposable
{
    private readonly TempDirectory _dir = new();
    private readonly FakeMeteredSetting _setting = new();
    private readonly FakeNetworkMonitor _network = new();
    private readonly JsonStore _store;
    private readonly SettingsStore _settings;

    public MeteredSaverTests()
    {
        _store = new JsonStore(_dir.Path);
        _settings = new SettingsStore(_store);
    }

    public void Dispose() => _dir.Dispose();

    private MeteredSaver NewSaver() => new(_setting, _network, _settings, _store);

    private void Connect(string name) => _network.Set(new NetworkSnapshot(name, IsMetered: false, NameHidden: false));

    [Fact]
    public async Task Hotspot_mod_kapaliyken_de_olculu_olur_listeden_cikinca_geri_alinir()
    {
        _setting.Values["Telefonum"] = false;
        _setting.Values["Ev"] = false;
        _settings.Update(s => s.HotspotNetworks.Add("Telefonum"));
        var saver = NewSaver();
        Connect("Ev");

        await saver.ReconcileAsync(modeOn: false);
        Assert.True(_setting.Values["Telefonum"]);
        Assert.False(_setting.Values["Ev"]);

        // Tasarruf Modu açılıp kapansa da hotspot ölçülü kalır.
        await saver.ReconcileAsync(modeOn: true);
        await saver.ReconcileAsync(modeOn: false);
        Assert.True(_setting.Values["Telefonum"]);

        _settings.Update(s => s.RemoveHotspot("Telefonum"));
        await saver.ReconcileAsync(modeOn: false);
        Assert.False(_setting.Values["Telefonum"]);
        Assert.False(saver.ChangedByUs("Telefonum"));
    }

    [Fact]
    public async Task Adi_boslukla_biten_hotspot_da_olculu_olur()
    {
        // Windows iki ayrı profil tutar; bağlı olan "Telefonum " (sonunda boşluk) idi ve atlanıyordu.
        _setting.Values["Telefonum"] = true;
        _setting.Values["Telefonum "] = false;
        _settings.Update(s => s.HotspotNetworks.Add("Telefonum"));
        var saver = NewSaver();

        await saver.ReconcileAsync(modeOn: false);
        Assert.True(_setting.Values["Telefonum "]);

        // Geri alırken yalnızca bizim değiştirdiğimiz profile dokunulur.
        _settings.Update(s => s.RemoveHotspot("Telefonum"));
        await saver.ReconcileAsync(modeOn: false);
        Assert.False(_setting.Values["Telefonum "]);
        Assert.True(_setting.Values["Telefonum"]);
    }

    [Fact]
    public async Task Mod_acikken_diger_aglar_da_olculu_olur_kapaninca_geri_alinir()
    {
        var saver = NewSaver();
        Connect("Kafe");

        await saver.ReconcileAsync(modeOn: true);
        Assert.True(_setting.Values["Kafe"]);
        Assert.True(saver.ChangedByUs("kafe"));

        // Mod açıkken başka ağa geçildi: o da ölçülü olur.
        Connect("Okul");
        await saver.ReconcileAsync(modeOn: true);

        await saver.ReconcileAsync(modeOn: false);
        Assert.False(_setting.Values["Kafe"]);
        Assert.False(_setting.Values["Okul"]);
        Assert.False(saver.ChangedByUs("Kafe"));
    }

    [Fact]
    public async Task Zaten_olculu_aga_dokunmaz()
    {
        _setting.Values["Kafe"] = true;
        var saver = NewSaver();
        Connect("Kafe");

        await saver.ReconcileAsync(modeOn: true);
        await saver.ReconcileAsync(modeOn: false);

        Assert.True(_setting.Values["Kafe"]);
    }

    [Fact]
    public async Task Cokme_sonrasi_yeni_oturum_geri_alir()
    {
        Connect("Kafe");
        await NewSaver().ReconcileAsync(modeOn: true);

        // Yeni oturum mod kapalı başlar.
        await NewSaver().ReconcileAsync(modeOn: false);

        Assert.False(_setting.Values["Kafe"]);
    }

    [Fact]
    public async Task Elle_verilen_karar_ezilmez()
    {
        _settings.Update(s => s.HotspotNetworks.Add("Telefonum"));
        var saver = NewSaver();
        await saver.ReconcileAsync(modeOn: false);

        // Kullanıcı hotspot'un ölçülü ayarını uygulamadan kapattı: yeniden açılışta da geçerli.
        Assert.True(await saver.SetByUserAsync("Telefonum", metered: false));
        Assert.False(_setting.Values["Telefonum"]);
        await saver.ReconcileAsync(modeOn: true);
        await NewSaver().ReconcileAsync(modeOn: false);
        Assert.False(_setting.Values["Telefonum"]);

        // Hotspot olmayan ağı elle açıp mod kapanırsa geri alınmaz.
        Connect("Ev");
        await saver.ReconcileAsync(modeOn: true);
        await saver.SetByUserAsync("Ev", metered: true);
        await saver.ReconcileAsync(modeOn: false);
        Assert.True(_setting.Values["Ev"]);
    }

    [Fact]
    public async Task Windows_ayarlarindan_kapatilirsa_ayni_oturumda_cekisilmez()
    {
        _settings.Update(s => s.HotspotNetworks.Add("Telefonum"));
        var saver = NewSaver();
        await saver.ReconcileAsync(modeOn: false);

        _setting.Values["Telefonum"] = false;
        await saver.ReconcileAsync(modeOn: false);
        Assert.False(_setting.Values["Telefonum"]);
    }
}
