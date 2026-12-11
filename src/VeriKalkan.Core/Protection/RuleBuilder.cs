using System.Security.Cryptography;
using System.Text;
using VeriKalkan.Core.Apps;
using VeriKalkan.Core.Firewall;

namespace VeriKalkan.Core.Protection;

/// <summary>İzinli uygulamalardan VeriKalkan grubundaki güvenlik duvarı kurallarını üretir.</summary>
public sealed class RuleBuilder
{
    public const string Group = "VeriKalkan";
    private const string Prefix = "VeriKalkan - ";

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

    public IReadOnlyList<FirewallRule> Build(IEnumerable<AppInfo> allowed)
    {
        var rules = new List<FirewallRule>(SystemRules());
        foreach (var app in allowed)
        {
            switch (app.Kind)
            {
                case AppKind.Desktop when app.ExePath is not null:
                    foreach (var exe in _executablesFor(app.ExePath))
                        rules.Add(AppRule(app.Name, exe));
                    break;

                case AppKind.Store when app.PackageFamilyName is not null:
                    var location = _packages.Find(app.PackageFamilyName);
                    if (location?.Sid is not null)
                    {
                        rules.Add(Allow($"{app.Name} (paket) [{Hash(location.Sid)}]") with { PackageSid = location.Sid });
                    }
                    // Tam yetkili (AppContainer dışı) paketlenmiş uygulamalar exe yoluyla eşleşir.
                    if (location?.InstallPath is not null)
                    {
                        foreach (var exe in _executablesIn(location.InstallPath))
                            rules.Add(AppRule(app.Name, exe));
                    }
                    break;
            }
        }

        return rules.DistinctBy(r => r.Name).ToList();
    }

    /// <summary>
    /// Kullanıcıya gösterilmeyen, her zaman açık izinler. Bunlar olmadan
    /// hiçbir uygulama adres çözemez ya da ağa bağlanamaz.
    /// </summary>
    public static IEnumerable<FirewallRule> SystemRules()
    {
        yield return Allow("Sistem - Alan adı çözme (UDP)") with { Protocol = FirewallConstants.ProtocolUdp, RemotePorts = "53" };
        yield return Allow("Sistem - Alan adı çözme (TCP)") with { Protocol = FirewallConstants.ProtocolTcp, RemotePorts = "53" };
        yield return Allow("Sistem - Adres alma (IPv4)") with { Protocol = FirewallConstants.ProtocolUdp, LocalPorts = "68", RemotePorts = "67" };
        yield return Allow("Sistem - Adres alma (IPv6)") with { Protocol = FirewallConstants.ProtocolUdp, LocalPorts = "546", RemotePorts = "547" };
        // Ağ Konum Farkındalığı: Windows'un "İnternet var mı?" kontrolü. Olmazsa "İnternet yok" görünür.
        yield return Allow("Sistem - İnternet bağlantı kontrolü") with
        {
            ApplicationName = Environment.ExpandEnvironmentVariables(@"%SystemRoot%\System32\svchost.exe"),
            ServiceName = "NlaSvc",
            Protocol = FirewallConstants.ProtocolTcp,
            RemotePorts = "80",
        };
    }

    private static FirewallRule AppRule(string appName, string exe) =>
        Allow($"{appName} - {Path.GetFileName(exe)} [{Hash(exe.ToLowerInvariant())}]") with { ApplicationName = exe };

    private static FirewallRule Allow(string name) => new()
    {
        Name = Prefix + name,
        Description = "VeriKalkan tarafından eklendi. Tasarruf Modu kapanınca silinir.",
        Grouping = Group,
        Direction = RuleDirection.Outbound,
        Action = RuleAction.Allow,
    };

    private static string Hash(string value) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)))[..8].ToLowerInvariant();
}
