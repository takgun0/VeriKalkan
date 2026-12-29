using System.Net;
using VeriKalkan.Core.Apps;
using VeriKalkan.Core.Usage;

namespace VeriKalkan.Tests;

public class LiveUsageTests
{
    private sealed class ScriptedSource : IUsageSource
    {
        public Dictionary<int, long> Next { get; set; } = [];
        public List<int> NextBlocked { get; set; } = [];
        public bool IsFake => true;
        public void Start() { }
        public void Dispose() { }

        public IReadOnlyDictionary<int, long> Drain()
        {
            var result = Next;
            Next = [];
            return result;
        }

        public IReadOnlyCollection<int> DrainBlockedAttempts()
        {
            var result = NextBlocked;
            NextBlocked = [];
            return result;
        }
    }

    private sealed class StubResolver : IProcessResolver
    {
        public Dictionary<int, ProcessIdentity> Map { get; } = [];
        public ProcessIdentity? Resolve(int pid, bool fresh = false) => Map.GetValueOrDefault(pid);
    }

    private static ProcessIdentity Steam(int pid) =>
        new(pid, "exe:steam", "Steam", ProcessCategory.App, null, CanClose: true, CanBlock: true);

    private readonly ScriptedSource _source = new();
    private readonly StubResolver _resolver = new();
    private readonly LiveUsageMonitor _monitor;
    private DateTime _now = new(2026, 12, 11, 23, 59, 50);

    public LiveUsageTests()
    {
        _resolver.Map[100] = Steam(100);
        _resolver.Map[101] = Steam(101); // steamwebhelper
        _resolver.Map[200] = new(200, "exe:chrome", "Chrome", ProcessCategory.App, null, true, true);
        _resolver.Map[300] = new(300, "svc:windows", "Windows hizmetleri", ProcessCategory.WindowsServices, null, false, false);
        _monitor = new LiveUsageMonitor(_source, _resolver);
    }

    private IReadOnlyList<LiveAppUsage> Tick(Dictionary<int, long>? bytes = null, List<int>? blocked = null)
    {
        _source.Next = bytes ?? [];
        _source.NextBlocked = blocked ?? [];
        var result = _monitor.Tick(_now);
        _now = _now.AddSeconds(1);
        return result;
    }

    [Fact]
    public void Ayni_uygulamanin_surecleri_tek_satirda_toplanir()
    {
        var list = Tick(new() { [100] = 1000, [101] = 500, [200] = 100 });

        Assert.Equal(2, list.Count);
        Assert.Equal("Steam", list[0].Name);
        Assert.Equal(1500, list[0].TodayBytes);
        Assert.Equal("Chrome", list[1].Name);
    }

    [Fact]
    public void Hiz_son_uc_saniyenin_ortalamasidir()
    {
        Tick(new() { [100] = 3000 });
        Tick(new() { [100] = 3000 });
        var list = Tick(new() { [100] = 0 });

        Assert.Equal(2000, list.Single().BytesPerSecond);
        Assert.Equal(6000, list.Single().TodayBytes);
    }

    [Fact]
    public void En_cok_harcayan_en_ustte()
    {
        Tick(new() { [200] = 10_000 });
        var list = Tick(new() { [100] = 2_000 });

        Assert.Equal(["Chrome", "Steam"], list.Select(u => u.Name));
    }

    [Fact]
    public void Bir_dakika_sessiz_kalan_listeden_cikar()
    {
        Tick(new() { [100] = 1000 });
        for (var i = 0; i < 58; i++)
            Assert.Single(Tick());
        Tick();
        Assert.Empty(Tick());
    }

    [Fact]
    public void Gece_yarisi_bugunku_toplam_sifirlanir()
    {
        _now = new DateTime(2026, 12, 11, 23, 59, 58);
        Tick(new() { [100] = 5000 });
        Tick(new() { [100] = 5000 });
        var list = Tick(new() { [100] = 700 }); // 00:00:00

        Assert.Equal(700, list.Single().TodayBytes);
    }

    [Fact]
    public void Reddedilen_baglanti_engellendi_olarak_gorunur()
    {
        var list = Tick(blocked: [200, 300]);

        var chrome = Assert.Single(list); // Windows hizmetleri engellenemez, gösterilmez
        Assert.True(chrome.IsBlockedAttempt);
        Assert.Equal("Chrome", chrome.Name);
    }

    [Fact]
    public void Trafigi_olan_uygulama_engellendi_sayilmaz_ve_engellenenler_altta_kalir()
    {
        var list = Tick(new() { [100] = 10, [200] = 10 }, blocked: [200]);
        Assert.All(list, u => Assert.False(u.IsBlockedAttempt));

        for (var i = 0; i < 12; i++)
            list = Tick(new() { [100] = 10 });
        list = Tick(new() { [100] = 10 }, blocked: [200]);

        Assert.Equal("Steam", list[0].Name);
        Assert.True(list[1].IsBlockedAttempt);
    }

    [Fact]
    public void Reddedilen_baglanti_adresi_sockaddr_icinden_okunur()
    {
        var v4 = new byte[16];
        v4[0] = 2; // AF_INET
        IPAddress.Parse("93.184.215.14").GetAddressBytes().CopyTo(v4, 4);
        var v6 = new byte[28];
        v6[0] = 23; // AF_INET6
        IPAddress.Parse("2a00:1450:4017:80b::200e").GetAddressBytes().CopyTo(v6, 8);

        Assert.Equal(RawAddress.From(IPAddress.Parse("93.184.215.14")), EtwUsageSource.FromSockAddr(v4));
        Assert.Equal(RawAddress.From(IPAddress.Parse("2a00:1450:4017:80b::200e")), EtwUsageSource.FromSockAddr(v6));
        Assert.Null(EtwUsageSource.FromSockAddr([1, 2, 3]));
    }

    [Theory]
    [InlineData("8.8.8.8", true)]
    [InlineData("142.250.187.14", true)]
    [InlineData("192.168.1.5", false)]
    [InlineData("172.20.10.1", false)]   // iPhone hotspot ağ geçidi
    [InlineData("10.0.0.1", false)]
    [InlineData("100.64.0.1", false)]
    [InlineData("169.254.3.3", false)]
    [InlineData("127.0.0.1", false)]
    [InlineData("239.255.255.250", false)]
    [InlineData("2a00:1450:4017:80b::200e", true)]
    [InlineData("fe80::1", false)]
    [InlineData("fd00::1", false)]
    [InlineData("::1", false)]
    [InlineData("::ffff:192.168.1.1", false)]
    public void Internet_adresi_ayrimi(string address, bool expected)
    {
        Assert.Equal(expected, AddressRules.IsInternet(IPAddress.Parse(address)));
        Assert.Equal(expected, RawAddress.From(IPAddress.Parse(address)).IsInternet);
    }

    [Fact]
    public void Hizli_adres_kurallari_yavas_olanla_ayni_sonucu_verir()
    {
        var random = new Random(7);
        var bytes = new byte[16];
        byte[] tops = [0x00, 0x20, 0x2A, 0xFC, 0xFD, 0xFE, 0xFF];
        for (var i = 0; i < 200_000; i++)
        {
            random.NextBytes(bytes);
            var v4 = new IPAddress(bytes.AsSpan(0, 4));
            Assert.Equal(AddressRules.IsInternet(v4), RawAddress.From(v4).IsInternet);
            Assert.Equal(RawAddress.From(v4), RawAddress.From(v4.MapToIPv6()));

            bytes[0] = tops[i % tops.Length];
            var v6 = new IPAddress(bytes);
            Assert.Equal(AddressRules.IsInternet(v6), RawAddress.From(v6).IsInternet);
        }
        Assert.False(RawAddress.From(IPAddress.IPv6Any).IsInternet);
    }

    [Theory]
    [InlineData(11, "142.250.187.14", "192.168.1.20")]
    [InlineData(59, "2a00:1450:4017:80b::200e", "2a02:ff0::15")]
    public void Ag_olayi_ham_baytlardan_okunur(int id, string destination, string source)
    {
        byte[] data = [.. BitConverter.GetBytes(4321), .. BitConverter.GetBytes(1400),
            .. IPAddress.Parse(destination).GetAddressBytes(), .. IPAddress.Parse(source).GetAddressBytes(), 1, 187, 200, 10];

        Assert.True(EtwUsageSource.TryDecodeTransfer(id, data, out var t));
        Assert.Equal((4321, 1400L), (t.Pid, t.Size));
        Assert.Equal(RawAddress.From(IPAddress.Parse(destination)), t.Destination);
        Assert.Equal(RawAddress.From(IPAddress.Parse(source)), t.Source);

        Assert.False(EtwUsageSource.TryDecodeTransfer(id, data.AsSpan(0, 12), out _)); // eksik olay
        Assert.False(EtwUsageSource.TryDecodeTransfer(12, data, out _));                // ilgisiz olay
    }

    [Theory]
    [InlineData(0xC0000022, true)]   // güvenlik duvarı reddetti
    [InlineData(0xC00000B5, false)]  // zaman aşımı
    public void Yalnizca_reddedilen_baglanti_engelli_sayilir(uint status, bool expected)
    {
        var address = new byte[16];
        address[0] = 2;
        IPAddress.Parse("93.184.215.14").GetAddressBytes().CopyTo(address, 4);
        byte[] data = [.. BitConverter.GetBytes(16), .. new byte[16], .. BitConverter.GetBytes(16), .. address,
            .. BitConverter.GetBytes(status), .. BitConverter.GetBytes(77), .. BitConverter.GetBytes(1)];

        Assert.Equal(expected, EtwUsageSource.TryDecodeRefusedConnect(data, out var pid, out var remote));
        if (expected)
        {
            Assert.Equal(77, pid);
            Assert.Equal(RawAddress.From(IPAddress.Parse("93.184.215.14")), remote);
        }
        Assert.False(EtwUsageSource.TryDecodeRefusedConnect(data.AsSpan(0, 30), out _, out _));
    }

    [Fact]
    public void Yardimci_surec_kurulum_klasorunden_uygulamaya_baglanir()
    {
        using var dir = new TempDirectory();
        var steamExe = Path.Combine(dir.Path, "Steam", "steam.exe");
        Directory.CreateDirectory(Path.GetDirectoryName(steamExe)!);
        File.WriteAllText(steamExe, "");
        var directory = new AppDirectory();
        directory.Update([new AppInfo { Id = AppInfo.DesktopId(steamExe), Name = "Steam", Kind = AppKind.Desktop, ExePath = steamExe }]);

        var helper = Path.Combine(dir.Path, "Steam", "bin", "cef", "steamwebhelper.exe");

        Assert.Equal("Steam", directory.FindByExe(helper)?.Name);
        Assert.Null(directory.FindByExe(Path.Combine(dir.Path, "Baska", "x.exe")));
    }
}
