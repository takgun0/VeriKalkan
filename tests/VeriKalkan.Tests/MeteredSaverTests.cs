using VeriKalkan.Core.Network;
using VeriKalkan.Core.Storage;

namespace VeriKalkan.Tests;

public sealed class MeteredSaverTests : IDisposable
{
    private readonly TempDirectory _dir = new();
    private readonly FakeMeteredSetting _setting = new();
    private readonly FakeNetworkMonitor _network = new();

    public void Dispose() => _dir.Dispose();

    private MeteredSaver NewSaver() => new(_setting, _network, new JsonStore(_dir.Path));

    [Fact]
    public async Task Mod_acikken_olculu_yapar_kapaninca_geri_alir()
    {
        var saver = NewSaver();
        _network.Set(new NetworkSnapshot("Telefonum", IsMetered: false, NameHidden: false));

        await saver.ReconcileAsync(modeOn: true);
        Assert.True(_setting.Values["Telefonum"]);
        Assert.True(saver.ChangedByUs("telefonum"));

        // Mod açıkken başka ağa geçildi: o da ölçülü olur.
        _network.Set(new NetworkSnapshot("Tablet", IsMetered: false, NameHidden: false));
        await saver.ReconcileAsync(modeOn: true);

        await saver.ReconcileAsync(modeOn: false);
        Assert.False(_setting.Values["Telefonum"]);
        Assert.False(_setting.Values["Tablet"]);
        Assert.False(saver.ChangedByUs("Telefonum"));
    }

    [Fact]
    public async Task Zaten_olculu_aga_dokunmaz()
    {
        var saver = NewSaver();
        _network.Set(new NetworkSnapshot("Telefonum", IsMetered: true, NameHidden: false));

        await saver.ReconcileAsync(modeOn: true);
        await saver.ReconcileAsync(modeOn: false);

        Assert.Empty(_setting.Values);
    }

    [Fact]
    public async Task Cokme_sonrasi_yeni_oturum_geri_alir()
    {
        _network.Set(new NetworkSnapshot("Telefonum", IsMetered: false, NameHidden: false));
        await NewSaver().ReconcileAsync(modeOn: true);

        // Yeni oturum mod kapalı başlar.
        await NewSaver().ReconcileAsync(modeOn: false);

        Assert.False(_setting.Values["Telefonum"]);
    }

    [Fact]
    public async Task Elle_verilen_karar_ezilmez()
    {
        var saver = NewSaver();
        _network.Set(new NetworkSnapshot("Telefonum", IsMetered: false, NameHidden: false));
        await saver.ReconcileAsync(modeOn: true);

        // Kullanıcı mod açıkken ölçülüyü elle kapattı.
        saver.UserChanged("Telefonum");
        _setting.Values["Telefonum"] = false;
        _network.Set(new NetworkSnapshot("Telefonum", IsMetered: false, NameHidden: false));
        await saver.ReconcileAsync(modeOn: true);
        Assert.False(_setting.Values["Telefonum"]); // yeniden açılmadı

        // Elle açıp mod kapanırsa da geri alınmaz.
        var other = NewSaver();
        _setting.Values.Clear();
        _network.Set(new NetworkSnapshot("Ev", IsMetered: false, NameHidden: false));
        await other.ReconcileAsync(modeOn: true);
        other.UserChanged("Ev");
        await other.ReconcileAsync(modeOn: false);
        Assert.True(_setting.Values["Ev"]);
    }
}
