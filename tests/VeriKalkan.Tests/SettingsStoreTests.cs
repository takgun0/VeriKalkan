using VeriKalkan.Core.Storage;

namespace VeriKalkan.Tests;

public class SettingsStoreTests
{
    [Fact]
    public void Ayarlar_kaydedilip_yeniden_okunabilir()
    {
        using var dir = new TempDirectory();
        var store = new SettingsStore(new JsonStore(dir.Path));

        store.Update(s =>
        {
            s.Theme = ThemeChoice.Dark;
            s.HotspotNetworks.Add("Telefonum");
            s.SetQuota("Telefonum", 15);
        });

        var reloaded = new SettingsStore(new JsonStore(dir.Path)).Current;
        Assert.Equal(ThemeChoice.Dark, reloaded.Theme);
        Assert.Equal(["Telefonum"], reloaded.HotspotNetworks);
        Assert.Equal(15, reloaded.QuotaFor("TELEFONUM"));
    }

    [Fact]
    public void Eski_ortak_kota_her_hotspota_ayri_sinir_olur()
    {
        using var dir = new TempDirectory();
        new SettingsStore(new JsonStore(dir.Path)).Update(s =>
        {
            s.HotspotNetworks.AddRange(["Telefonum", "Tablet"]);
            s.SetQuota("Tablet", 5);
            s.MonthlyQuotaGb = 20;
        });

        var reloaded = new SettingsStore(new JsonStore(dir.Path)).Current;
        Assert.Equal(20, reloaded.QuotaFor("Telefonum"));
        Assert.Equal(5, reloaded.QuotaFor("Tablet")); // önceden konan sınır korunur
        Assert.Equal(0, reloaded.MonthlyQuotaGb);
    }

    [Fact]
    public void Hotspot_kaldirilinca_siniri_da_silinir()
    {
        var s = new AppSettings();
        s.HotspotNetworks.Add("Telefonum");
        s.SetQuota("Telefonum", 10);
        s.RemoveHotspot("telefonum");
        Assert.Empty(s.HotspotNetworks);
        Assert.Empty(s.HotspotQuotasGb);
    }

    [Fact]
    public void Current_kopyasi_degistirilince_ayarlar_bozulmaz()
    {
        using var dir = new TempDirectory();
        var store = new SettingsStore(new JsonStore(dir.Path));

        store.Current.HotspotNetworks.Add("Sizinti");

        Assert.Empty(store.Current.HotspotNetworks);
    }

    [Fact]
    public void Bozuk_dosya_varsayilan_ayarlara_doner_ve_yedeklenir()
    {
        using var dir = new TempDirectory();
        var json = new JsonStore(dir.Path);
        File.WriteAllText(json.PathOf("settings"), "{ bozuk json");

        var store = new SettingsStore(json);

        Assert.Equal(ThemeChoice.System, store.Current.Theme);
        Assert.Single(Directory.GetFiles(dir.Path, "settings.json.bozuk-*"));
    }

    [Fact]
    public void Sifirlama_dosyayi_siler()
    {
        using var dir = new TempDirectory();
        var json = new JsonStore(dir.Path);
        var store = new SettingsStore(json);
        store.Update(s => s.Theme = ThemeChoice.Light);

        store.Reset();

        Assert.False(File.Exists(json.PathOf("settings")));
        Assert.Equal(ThemeChoice.System, store.Current.Theme);
    }
}
