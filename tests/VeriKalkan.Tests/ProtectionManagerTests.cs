using VeriKalkan.Core.Apps;
using VeriKalkan.Core.Firewall;
using VeriKalkan.Core.Protection;
using VeriKalkan.Core.Storage;

namespace VeriKalkan.Tests;

public class ProtectionManagerTests : IDisposable
{
    private readonly TempDirectory _dir = new();
    private readonly FakeFirewallService _fw = new();
    private readonly JsonStore _store;
    private readonly AllowListStore _allowList;

    private static readonly AppInfo Chrome = new()
    {
        Id = "exe:c:\\chrome\\chrome.exe",
        Name = "Chrome",
        Kind = AppKind.Desktop,
        ExePath = @"C:\Chrome\chrome.exe",
    };

    private static readonly AppInfo WhatsApp = new()
    {
        Id = "pkg:whatsapp_123",
        Name = "WhatsApp",
        Kind = AppKind.Store,
        PackageFamilyName = "WhatsApp_123",
    };

    public ProtectionManagerTests()
    {
        _store = new JsonStore(_dir.Path);
        _allowList = new AllowListStore(_store);
    }

    public void Dispose() => _dir.Dispose();

    private readonly RecordingResetter _resetter = new();

    private ProtectionManager NewManager(IFirewallService? fw = null) =>
        new(fw ?? _fw, _store, _allowList, NewBuilder(), _resetter);

    private sealed class RecordingResetter : IConnectionResetter
    {
        public List<ConnectionPolicy> Calls { get; } = [];
        public int Reset(ConnectionPolicy policy)
        {
            Calls.Add(policy);
            return 0;
        }
    }

    private static RuleBuilder NewBuilder() => new(
        new StubPackages(),
        executablesFor: exe => [exe, Path.Combine(Path.GetDirectoryName(exe)!, "helper.exe")],
        executablesIn: _ => [@"C:\Program Files\WindowsApps\WhatsApp_1.0\WhatsApp.exe"]);

    private sealed class StubPackages : IPackageLocator
    {
        public PackageLocation? Find(string familyName) =>
            new(familyName, @"C:\Program Files\WindowsApps\WhatsApp_1.0", "S-1-15-2-99");
    }

    private (List<FirewallRule> Rules, Dictionary<FirewallProfile, (bool, bool)> Profiles) Snapshot() => (
        _fw.GetRules().ToList(),
        FirewallConstants.Profiles.ToDictionary(p => p, p => (_fw.GetFirewallEnabled(p), _fw.GetOutboundBlocked(p))));

    private static void AssertSame((List<FirewallRule> Rules, Dictionary<FirewallProfile, (bool, bool)> Profiles) a,
                                   (List<FirewallRule> Rules, Dictionary<FirewallProfile, (bool, bool)> Profiles) b)
    {
        Assert.Equal(a.Profiles, b.Profiles);
        Assert.Equal(
            a.Rules.Select(r => RuleFingerprint.Of(r) + r.Enabled).Order(),
            b.Rules.Select(r => RuleFingerprint.Of(r) + r.Enabled).Order());
    }

    [Fact]
    public async Task Ac_kapa_sonrasi_her_sey_eski_haline_doner()
    {
        _fw.SetFirewallEnabled(FirewallProfile.Domain, false); // kullanıcı bir türü kapatmış olsun
        var before = Snapshot();
        _allowList.SetAllowed(Chrome, true);
        var manager = NewManager();

        await manager.EnableAsync();
        await manager.DisableAsync();

        AssertSame(before, Snapshot());
        Assert.False(File.Exists(_store.PathOf("protection")));
        Assert.False(manager.IsOn);
    }

    [Fact]
    public async Task Acikken_giden_trafik_engellenir_ve_yabanci_izinler_kapanir()
    {
        _allowList.SetAllowed(Chrome, true);
        var manager = NewManager();

        await manager.EnableAsync();

        Assert.True(manager.IsOn);
        Assert.All(FirewallConstants.Profiles, p => Assert.True(_fw.GetOutboundBlocked(p)));
        Assert.All(FirewallConstants.Profiles, p => Assert.True(_fw.GetFirewallEnabled(p)));

        var rules = _fw.GetRules();
        // Steam'in giden izin kuralı ve Store kuralı kapatıldı.
        Assert.False(rules.Single(r => r.Name == "Steam" && r.Direction == RuleDirection.Outbound).Enabled);
        Assert.False(rules.Single(r => r.Name == "Microsoft Store").Enabled);
        // Gelen kurallara ve Temel Ağ İletişimi'ne dokunulmadı.
        Assert.True(rules.Single(r => r.Name == "Steam" && r.Direction == RuleDirection.Inbound).Enabled);
        Assert.True(rules.Single(r => r.Grouping == FirewallConstants.CoreNetworkingGroup).Enabled);
        // İzinli uygulama, yardımcısı ve gizli sistem izinleri eklendi.
        var ours = rules.Where(RuleBuilder.IsOurs).ToList();
        Assert.Contains(ours, r => r.ApplicationName == @"C:\Chrome\chrome.exe");
        Assert.Contains(ours, r => r.ApplicationName == @"C:\Chrome\helper.exe");
        Assert.Contains(ours, r => r.RemotePorts == "53" && r.Protocol == FirewallConstants.ProtocolUdp);
        Assert.Contains(ours, r => r.ServiceName == "NlaSvc");
    }

    [Fact]
    public async Task Store_uygulamasi_paket_kimligi_ve_exe_yoluyla_izin_alir()
    {
        _allowList.SetAllowed(WhatsApp, true);
        var manager = NewManager();

        await manager.EnableAsync();

        var ours = _fw.GetRules().Where(RuleBuilder.IsOurs).ToList();
        Assert.Contains(ours, r => r.PackageSid == "S-1-15-2-99");
        Assert.Contains(ours, r => r.ApplicationName?.EndsWith("WhatsApp.exe") == true);
    }

    [Fact]
    public async Task Acikken_izin_listesi_degisince_kurallar_eslenir()
    {
        var manager = NewManager();
        await manager.EnableAsync();

        _allowList.SetAllowed(Chrome, true);
        await manager.SyncAsync();
        Assert.Contains(_fw.GetRules(), r => r.ApplicationName == @"C:\Chrome\chrome.exe");

        _allowList.SetAllowed(Chrome, false);
        await manager.SyncAsync();
        Assert.DoesNotContain(_fw.GetRules(), r => r.ApplicationName == @"C:\Chrome\chrome.exe");
    }

    [Fact]
    public async Task Acikken_yeni_eklenen_yabanci_izin_kurali_da_kapatilir_ve_sonra_geri_acilir()
    {
        var manager = NewManager();
        await manager.EnableAsync();

        _fw.AddRule(new FirewallRule { Name = "Yeni oyun", ApplicationName = @"C:\oyun.exe" });
        await manager.SyncAsync();
        Assert.False(_fw.GetRules().Single(r => r.Name == "Yeni oyun").Enabled);

        await manager.DisableAsync();
        Assert.True(_fw.GetRules().Single(r => r.Name == "Yeni oyun").Enabled);
    }

    [Fact]
    public async Task Ayni_parmak_izli_kurallarin_sadece_acik_olanlari_geri_acilir()
    {
        var rule = new FirewallRule { Name = "İkiz", ApplicationName = @"C:\ikiz.exe" };
        _fw.AddRule(rule);
        _fw.AddRule(rule);
        _fw.AddRule(rule with { Enabled = false });
        var manager = NewManager();

        await manager.EnableAsync();
        Assert.Equal(0, _fw.GetRules().Count(r => r.Name == "İkiz" && r.Enabled));

        await manager.DisableAsync();
        Assert.Equal(2, _fw.GetRules().Count(r => r.Name == "İkiz" && r.Enabled));
        Assert.Equal(1, _fw.GetRules().Count(r => r.Name == "İkiz" && !r.Enabled));
    }

    [Fact]
    public async Task Acilirken_hata_olursa_her_sey_geri_alinir()
    {
        var before = Snapshot();
        _allowList.SetAllowed(Chrome, true);
        // Kuralların bir kısmı eklendikten sonra hata.
        var failing = new FailingOnceFirewall(_fw, failAtWrite: 9);
        var m = NewManager(failing);

        await Assert.ThrowsAsync<ProtectionException>(m.EnableAsync);

        Assert.False(m.IsOn);
        AssertSame(before, Snapshot());
    }

    [Fact]
    public async Task Grup_ilkesi_yonetiyorsa_hicbir_sey_degismez()
    {
        _fw.CanModifyLocalPolicy = false;
        var before = Snapshot();
        var manager = NewManager();

        var ex = await Assert.ThrowsAsync<ProtectionException>(manager.EnableAsync);

        Assert.Equal(ProtectionError.ManagedByPolicy, ex.Error);
        AssertSame(before, Snapshot());
    }

    [Fact]
    public async Task Acilirken_coktuyse_sonraki_acilista_geri_alinir()
    {
        var before = Snapshot();
        _allowList.SetAllowed(Chrome, true);
        var crashing = new FailingOnceFirewall(_fw, failAtWrite: 6, crash: true);

        // "Çökme": işlem yarıda kesilir ve geri alma da yapılamaz.
        await Assert.ThrowsAnyAsync<Exception>(NewManager(crashing).EnableAsync);
        Assert.Contains(_fw.GetRules(), RuleBuilder.IsOurs);

        // Uygulama yeniden açılır.
        var result = await NewManager().RecoverAsync();

        Assert.Equal(RecoveryResult.RestoredOff, result);
        AssertSame(before, Snapshot());
    }

    [Fact]
    public async Task Acikken_coktuyse_sonraki_acilista_eksikler_tamamlanir()
    {
        _allowList.SetAllowed(Chrome, true);
        await NewManager().EnableAsync();

        // Biri kuralımızı silmiş ve giden trafiği serbest bırakmış olsun.
        var ourRule = _fw.GetRules().First(r => r.ApplicationName == @"C:\Chrome\chrome.exe");
        _fw.RemoveRule(ourRule.Name);
        _fw.SetOutboundBlocked(FirewallProfile.Public, false);

        var manager = NewManager();
        var result = await manager.RecoverAsync();

        Assert.Equal(RecoveryResult.ResyncedOn, result);
        Assert.True(manager.IsOn);
        Assert.True(_fw.GetOutboundBlocked(FirewallProfile.Public));
        Assert.Contains(_fw.GetRules(), r => r.ApplicationName == @"C:\Chrome\chrome.exe");
    }

    [Fact]
    public async Task Durum_dosyasi_kayboldu_ama_kalinti_kural_varsa_temizlenir()
    {
        await NewManager().EnableAsync();
        _store.Delete("protection");

        var result = await NewManager().RecoverAsync();

        Assert.Equal(RecoveryResult.RestoredOff, result);
        Assert.DoesNotContain(_fw.GetRules(), RuleBuilder.IsOurs);
        Assert.All(FirewallConstants.Profiles, p => Assert.False(_fw.GetOutboundBlocked(p)));
    }

    [Fact]
    public async Task Her_seyi_sifirla_modu_kapatir_ve_izinleri_siler()
    {
        var before = Snapshot();
        _allowList.SetAllowed(Chrome, true);
        var manager = NewManager();
        await manager.EnableAsync();

        await manager.ResetAsync();

        AssertSame(before, Snapshot());
        Assert.Equal(0, _allowList.AllowedCount);
    }

    [Fact]
    public async Task Kapaliyken_sifirlama_kullanicinin_ayarlarina_dokunmaz()
    {
        _fw.SetOutboundBlocked(FirewallProfile.Domain, true); // kullanıcının kendi tercihi
        var before = Snapshot();

        await NewManager().ResetAsync();

        AssertSame(before, Snapshot());
    }

    [Fact]
    public async Task Mod_kapaliyken_engellenen_uygulama_icin_engel_kurali_eklenir_ve_kaldirilir()
    {
        var before = Snapshot();
        var manager = NewManager();

        _allowList.SetBlocked(Chrome, true);
        await manager.SyncAsync();

        var blocks = _fw.GetRules().Where(RuleBuilder.IsOurBlock).ToList();
        Assert.Contains(blocks, r => r.ApplicationName == @"C:\Chrome\chrome.exe" && r.Action == RuleAction.Block);
        Assert.Contains(blocks, r => r.ApplicationName == @"C:\Chrome\helper.exe");
        Assert.All(FirewallConstants.Profiles, p => Assert.False(_fw.GetOutboundBlocked(p))); // mod kapalı kaldı
        Assert.False(manager.IsOn);

        _allowList.SetBlocked(Chrome, false);
        await manager.SyncAsync();
        AssertSame(before, Snapshot());
    }

    [Fact]
    public async Task Engel_kurallari_tasarruf_modu_kapaninca_yerinde_kalir()
    {
        _allowList.SetBlocked(Chrome, true);
        var manager = NewManager();
        await manager.SyncAsync();

        await manager.EnableAsync();
        await manager.DisableAsync();

        Assert.Contains(_fw.GetRules(), r => RuleBuilder.IsOurBlock(r) && r.ApplicationName == @"C:\Chrome\chrome.exe");
        Assert.DoesNotContain(_fw.GetRules(), RuleBuilder.IsOurAllow);
        Assert.Equal(RecoveryResult.Nothing, await NewManager().RecoverAsync());
    }

    [Fact]
    public async Task Sifirlama_engel_kurallarini_da_siler()
    {
        var before = Snapshot();
        _allowList.SetBlocked(Chrome, true);
        var manager = NewManager();
        await manager.SyncAsync();

        await manager.ResetAsync();

        AssertSame(before, Snapshot());
        Assert.Empty(_allowList.Blocked);
    }

    [Fact]
    public void Izin_vermek_engeli_engellemek_izni_kaldirir()
    {
        _allowList.SetAllowed(Chrome, true);
        _allowList.SetBlocked(Chrome, true);
        Assert.False(_allowList.IsAllowed(Chrome.Id));
        Assert.True(_allowList.IsBlocked(Chrome.Id));

        _allowList.SetAllowed(Chrome, true);
        Assert.True(_allowList.IsAllowed(Chrome.Id));
        Assert.False(_allowList.IsBlocked(Chrome.Id));
    }

    [Fact]
    public async Task Windows_Update_hizmet_adlariyla_engellenir()
    {
        _allowList.SetBlocked(AppInfo.WindowsUpdate, true);
        await NewManager().SyncAsync();

        var rules = _fw.GetRules().Where(RuleBuilder.IsOurBlock).ToList();
        Assert.Equal(AppInfo.WindowsUpdate.ServiceNames!.Order(), rules.Select(r => r.ServiceName!).Order());
        Assert.All(rules, r => Assert.EndsWith("svchost.exe", r.ApplicationName, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Mod_acilinca_izinsizlerin_acik_baglantilari_kesilir()
    {
        _allowList.SetAllowed(Chrome, true);
        await NewManager().EnableAsync();

        var call = Assert.Single(_resetter.Calls);
        Assert.True(call.BlockAllExceptAllowed);
        Assert.Equal([Chrome.Id], call.Allowed.Select(a => a.Id));
    }

    [Fact]
    public async Task Mod_kapaliyken_yalnizca_kalici_engellilerin_baglantilari_kesilir()
    {
        var manager = NewManager();
        await manager.SyncAsync();
        Assert.Empty(_resetter.Calls); // engelli yok: hiçbir şey kesilmez

        _allowList.SetBlocked(Chrome, true);
        await manager.SyncAsync();

        var call = Assert.Single(_resetter.Calls);
        Assert.False(call.BlockAllExceptAllowed);
        Assert.Equal([Chrome.Id], call.Blocked.Select(a => a.Id));
    }

    [Fact]
    public void Baglanti_kesme_karari()
    {
        var builder = NewBuilder();
        var allowed = AppSets.From(builder.Build([Chrome]));
        var blocked = AppSets.From(builder.BuildBlocks([AppInfo.WindowsUpdate]));
        var empty = AppSets.From([]);
        var chrome = new ProcessFacts(@"C:\Chrome\chrome.exe", null, [], false);
        var helper = new ProcessFacts(@"C:\Chrome\helper.exe", null, [], false);
        var steam = new ProcessFacts(@"C:\Steam\steam.exe", null, [], false);
        var update = new ProcessFacts(@"C:\Windows\System32\svchost.exe", null, ["wuauserv", "BITS"], true);
        var shared = new ProcessFacts(@"C:\Windows\System32\svchost.exe", null, ["Dnscache", "wuauserv"], true);
        var protectedProcess = new ProcessFacts(null, null, [], false);

        // Mod açık: izinli olmayan her şey kesilir.
        Assert.False(ConnectionResetter.ShouldReset(chrome, true, allowed, empty));
        Assert.False(ConnectionResetter.ShouldReset(helper, true, allowed, empty));
        Assert.True(ConnectionResetter.ShouldReset(steam, true, allowed, empty));
        Assert.True(ConnectionResetter.ShouldReset(update, true, allowed, empty));
        // Ortak svchost ve korumalı süreçlere hiç dokunulmaz.
        Assert.False(ConnectionResetter.ShouldReset(shared, true, allowed, empty));
        Assert.False(ConnectionResetter.ShouldReset(protectedProcess, true, allowed, empty));

        // Mod kapalı: yalnızca her zaman engelliler.
        Assert.False(ConnectionResetter.ShouldReset(steam, false, allowed, blocked));
        Assert.True(ConnectionResetter.ShouldReset(update, false, allowed, blocked));
    }

    /// <summary>Belirli bir yazma işleminde bir kez hata veren güvenlik duvarı.</summary>
    private sealed class FailingOnceFirewall(FakeFirewallService inner, int failAtWrite, bool crash = false) : IFirewallService
    {
        private int _writes;
        private bool _failed;

        private void Write()
        {
            _writes++;
            if (crash && _failed)
                throw new InvalidOperationException("Uygulama çöktü.");
            if (!_failed && _writes >= failAtWrite)
            {
                _failed = true;
                throw new InvalidOperationException("Yapay hata.");
            }
        }

        public bool IsFake => true;
        public bool CanModifyLocalPolicy => inner.CanModifyLocalPolicy;
        public bool GetFirewallEnabled(FirewallProfile p) => inner.GetFirewallEnabled(p);
        public void SetFirewallEnabled(FirewallProfile p, bool e) { Write(); inner.SetFirewallEnabled(p, e); }
        public bool GetOutboundBlocked(FirewallProfile p) => inner.GetOutboundBlocked(p);
        public void SetOutboundBlocked(FirewallProfile p, bool b) { Write(); inner.SetOutboundBlocked(p, b); }
        public IReadOnlyList<FirewallRule> GetRules() => inner.GetRules();
        public void AddRule(FirewallRule r) { Write(); inner.AddRule(r); }
        public void RemoveRule(string n) { Write(); inner.RemoveRule(n); }
        public int SetRulesEnabled(IReadOnlyDictionary<string, int> c, bool e) { Write(); return inner.SetRulesEnabled(c, e); }
    }
}
