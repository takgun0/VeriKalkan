using System.Security.Cryptography;
using System.Text;
using VeriKalkan.Core.Apps;
using VeriKalkan.Core.Firewall;

namespace VeriKalkan.Core.Protection;

/// <summary>İzinli ve engelli uygulamalardan VeriKalkan grubundaki güvenlik duvarı kurallarını üretir.</summary>
public sealed class RuleBuilder
{
    public const string Group = "VeriKalkan";
    private const string Prefix = "VeriKalkan - ";
    private const string BlockPrefix = "VeriKalkan Engel - ";

    private readonly IPackageLocator _packages;
    private readonly Func<string, IReadOnlyList<string>> _executablesFor;
    private readonly Func<string, IReadOnlyList<string>> _executablesIn;

    public RuleBuilder(
        IPackageLocator packages,
        Func<string, IReadOnlyList<string>>? executablesFor = null,
        Func<string, IReadOnlyList<string>>? executablesIn = null)
    {
        _packages = packages;
        _executablesFor = executablesFor ?? InstallFolder.ExecutablesFor;
        _executablesIn = executablesIn ?? InstallFolder.ExecutablesIn;
    }

    public static bool IsOurs(FirewallRule rule) =>
        string.Equals(rule.Grouping, Group, StringComparison.OrdinalIgnoreCase);

    /// <summary>Tasarruf Modu'nun izin kuralı (mod kapanınca silinir).</summary>
    public static bool IsOurAllow(FirewallRule rule) => IsOurs(rule) && rule.Action == RuleAction.Allow;

    /// <summary>"Her zaman engelle" kuralı (mod kapalıyken de kalır).</summary>
    public static bool IsOurBlock(FirewallRule rule) => IsOurs(rule) && rule.Action == RuleAction.Block;

    /// <summary>Tasarruf Modu açıkken gereken izin kuralları.</summary>
    public IReadOnlyList<FirewallRule> Build(IEnumerable<AppInfo> allowed) =>
        SystemRules()
            .Concat(allowed.SelectMany(app => RulesFor(app, RuleAction.Allow)))
            .DistinctBy(r => r.Name)
            .ToList();

    /// <summary>Her zaman engellenen uygulamaların kuralları.</summary>
    public IReadOnlyList<FirewallRule> BuildBlocks(IEnumerable<AppInfo> blocked) =>
        blocked.SelectMany(app => RulesFor(app, RuleAction.Block))
            .DistinctBy(r => r.Name)
            .ToList();

    private IEnumerable<FirewallRule> RulesFor(AppInfo app, RuleAction action)
    {
        switch (app.Kind)
        {
            case AppKind.Desktop when app.ExePath is not null:
                foreach (var exe in _executablesFor(app.ExePath))
                    yield return AppRule(app.Name, exe, action);
                break;

            case AppKind.Store when app.PackageFamilyName is not null:
                var location = _packages.Find(app.PackageFamilyName);
                if (location?.Sid is not null)
                    yield return New($"{app.Name} (paket) [{Hash(location.Sid)}]", action) with { PackageSid = location.Sid };
                // Tam yetkili (AppContainer dışı) paketlenmiş uygulamalar exe yoluyla eşleşir.
                if (location?.InstallPath is not null)
                {
                    foreach (var exe in _executablesIn(location.InstallPath))
                        yield return AppRule(app.Name, exe, action);
                }
                break;

            case AppKind.Service when app.ServiceNames is not null:
                foreach (var service in app.ServiceNames)
                {
                    yield return New($"{app.Name} - {service}", action) with
                    {
                        ApplicationName = SvcHost,
                        ServiceName = service,
                    };
                }
                break;
        }
    }

    /// <summary>
    /// Kullanıcıya gösterilmeyen, her zaman açık izinler. Bunlar olmadan
    /// hiçbir uygulama adres çözemez ya da ağa bağlanamaz.
    /// </summary>
    public static IEnumerable<FirewallRule> SystemRules()
    {
        yield return New("Sistem - Alan adı çözme (UDP)", RuleAction.Allow) with { Protocol = FirewallConstants.ProtocolUdp, RemotePorts = "53" };
        yield return New("Sistem - Alan adı çözme (TCP)", RuleAction.Allow) with { Protocol = FirewallConstants.ProtocolTcp, RemotePorts = "53" };
        yield return New("Sistem - Adres alma (IPv4)", RuleAction.Allow) with { Protocol = FirewallConstants.ProtocolUdp, LocalPorts = "68", RemotePorts = "67" };
        yield return New("Sistem - Adres alma (IPv6)", RuleAction.Allow) with { Protocol = FirewallConstants.ProtocolUdp, LocalPorts = "546", RemotePorts = "547" };
        // Ağ Konum Farkındalığı: Windows'un "İnternet var mı?" kontrolü. Olmazsa "İnternet yok" görünür.
        yield return New("Sistem - İnternet bağlantı kontrolü", RuleAction.Allow) with
        {
            ApplicationName = SvcHost,
            ServiceName = "NlaSvc",
            Protocol = FirewallConstants.ProtocolTcp,
            RemotePorts = "80",
        };
    }

    private static readonly string SvcHost = Environment.ExpandEnvironmentVariables(@"%SystemRoot%\System32\svchost.exe");

    private static FirewallRule AppRule(string appName, string exe, RuleAction action) =>
        New($"{appName} - {Path.GetFileName(exe)} [{Hash(exe.ToLowerInvariant())}]", action) with { ApplicationName = exe };

    private static FirewallRule New(string name, RuleAction action) => new()
    {
        Name = (action == RuleAction.Block ? BlockPrefix : Prefix) + name,
        Description = action == RuleAction.Block
            ? "VeriKalkan tarafından eklendi. Sen engeli kaldırana kadar kalır."
            : "VeriKalkan tarafından eklendi. Tasarruf Modu kapanınca silinir.",
        Grouping = Group,
        Direction = RuleDirection.Outbound,
        Action = action,
    };

    private static string Hash(string value) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)))[..8].ToLowerInvariant();
}
