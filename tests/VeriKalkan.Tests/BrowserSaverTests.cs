using VeriKalkan.Core.Browsers;
using VeriKalkan.Core.Storage;

namespace VeriKalkan.Tests;

public sealed class BrowserSaverTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "vk-browser-" + Guid.NewGuid().ToString("N"));
    private readonly FakePolicyRegistry _registry = new();

    public void Dispose()
    {
        if (Directory.Exists(_dir))
            Directory.Delete(_dir, recursive: true);
    }

    private BrowserSaver NewSaver() => new(_registry, new JsonStore(_dir));

    [Fact]
    public void Uygulayinca_iki_tarayiciya_da_yazar_kaldirinca_iz_birakmaz()
    {
        _registry.SetDword(@"SOFTWARE\Policies\Other", "X", 1); // SOFTWARE\Policies var
        var saver = NewSaver();

        saver.Apply();

        Assert.True(saver.IsApplied);
        foreach (var key in new[] { BrowserSaver.ChromeKey, BrowserSaver.EdgeKey })
        {
            Assert.Equal(PolicyValue.Of(2), _registry.Get(key, "NetworkPredictionOptions"));
            Assert.Equal(PolicyValue.Of(0), _registry.Get(key, "AutoplayAllowed"));
            Assert.Equal(PolicyValue.Of(0), _registry.Get(key, "BackgroundModeEnabled"));
        }

        saver.Remove();

        Assert.False(saver.IsApplied);
        Assert.False(_registry.KeyExists(@"SOFTWARE\Policies\Google"));
        Assert.False(_registry.KeyExists(@"SOFTWARE\Policies\Microsoft"));
        Assert.True(_registry.KeyExists(@"SOFTWARE\Policies\Other"));
    }

    [Fact]
    public void Kullanicinin_onceki_degerleri_geri_gelir()
    {
        _registry.SetDword(BrowserSaver.ChromeKey, "AutoplayAllowed", 1);
        _registry.SetDword(BrowserSaver.ChromeKey, "HomepageIsNewTabPage", 1);
        _registry.SetOther(BrowserSaver.EdgeKey, "NetworkPredictionOptions");
        var saver = NewSaver();

        saver.Apply();
        Assert.Equal(PolicyValue.Of(0), _registry.Get(BrowserSaver.ChromeKey, "AutoplayAllowed"));
        // DWORD olmayan kullanıcı değerine dokunulmaz.
        Assert.Equal(PolicyValue.Other, _registry.Get(BrowserSaver.EdgeKey, "NetworkPredictionOptions"));

        saver.Remove();

        Assert.Equal(PolicyValue.Of(1), _registry.Get(BrowserSaver.ChromeKey, "AutoplayAllowed"));
        Assert.Equal(PolicyValue.Of(1), _registry.Get(BrowserSaver.ChromeKey, "HomepageIsNewTabPage"));
        Assert.Equal(PolicyValue.Missing, _registry.Get(BrowserSaver.ChromeKey, "NetworkPredictionOptions"));
        Assert.Equal(PolicyValue.Other, _registry.Get(BrowserSaver.EdgeKey, "NetworkPredictionOptions"));
        Assert.True(_registry.KeyExists(BrowserSaver.ChromeKey));
    }

    [Fact]
    public void Iki_kez_uygulamak_yedegi_bozmaz()
    {
        _registry.SetDword(BrowserSaver.ChromeKey, "AutoplayAllowed", 1);
        var saver = NewSaver();

        saver.Apply();
        saver.Apply(); // ikinci kez: önceki değer 0 olarak kaydedilmemeli
        saver.Remove();

        Assert.Equal(PolicyValue.Of(1), _registry.Get(BrowserSaver.ChromeKey, "AutoplayAllowed"));
    }

    [Fact]
    public void Cokme_sonrasi_yeni_oturum_geri_alir()
    {
        NewSaver().Apply();

        // Uygulama çöktü; yeni oturumda mod kapalı başlar.
        var next = NewSaver();
        Assert.True(next.IsApplied);
        next.Reconcile(shouldApply: false);

        Assert.False(next.IsApplied);
        Assert.Equal(PolicyValue.Missing, _registry.Get(BrowserSaver.ChromeKey, "AutoplayAllowed"));
    }

    [Fact]
    public void Uygulanmamisken_kaldirmak_bir_sey_yapmaz()
    {
        _registry.SetDword(BrowserSaver.ChromeKey, "AutoplayAllowed", 1);
        NewSaver().Remove();
        Assert.Equal(PolicyValue.Of(1), _registry.Get(BrowserSaver.ChromeKey, "AutoplayAllowed"));
    }
}

public class VpnAdapterTests
{
    [Theory]
    [InlineData(System.Net.NetworkInformation.NetworkInterfaceType.Ethernet, "TAP-Windows Adapter V9 for OpenVPN Connect", true)]
    [InlineData(System.Net.NetworkInformation.NetworkInterfaceType.Unknown, "OpenVPN Data Channel Offload", true)]
    [InlineData(System.Net.NetworkInformation.NetworkInterfaceType.Unknown, "WireGuard Tunnel", true)]
    [InlineData(System.Net.NetworkInformation.NetworkInterfaceType.Ppp, "WAN Miniport (IKEv2)", true)]
    [InlineData(System.Net.NetworkInformation.NetworkInterfaceType.Tunnel, "Teredo Tunneling Pseudo-Interface", false)]
    [InlineData(System.Net.NetworkInformation.NetworkInterfaceType.Ethernet, "Realtek PCIe GbE Family Controller", false)]
    [InlineData(System.Net.NetworkInformation.NetworkInterfaceType.Ethernet, "Hyper-V Virtual Ethernet Adapter", false)]
    public void Vpn_bagdastiricisi_tanınır(System.Net.NetworkInformation.NetworkInterfaceType type, string description, bool expected) =>
        Assert.Equal(expected, VeriKalkan.Core.Usage.WifiAddresses.IsVpnAdapter(type, description));
}
