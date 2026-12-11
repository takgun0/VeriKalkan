using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using VeriKalkan.Core.Firewall.Interop;

namespace VeriKalkan.Core.Firewall;

/// <summary>
/// Gerçek Windows Güvenlik Duvarı. Yazma işlemleri yönetici yetkisi gerektirir.
/// Her işlemde yeni bir ilke nesnesi oluşturulur; COM nesneleri iş parçacıkları arasında paylaşılmaz.
/// </summary>
public sealed class ComFirewallService : IFirewallService
{
    private const int ActionBlock = 0;
    private const int ActionAllow = 1;
    private const int ModifyStateGpOverride = 1;

    public bool IsFake => false;

    public bool CanModifyLocalPolicy => Policy().LocalPolicyModifyState != ModifyStateGpOverride;

    public bool GetFirewallEnabled(FirewallProfile profile) => Policy().get_FirewallEnabled((int)profile);

    public void SetFirewallEnabled(FirewallProfile profile, bool enabled) => Policy().set_FirewallEnabled((int)profile, enabled);

    public bool GetOutboundBlocked(FirewallProfile profile) => Policy().get_DefaultOutboundAction((int)profile) == ActionBlock;

    public void SetOutboundBlocked(FirewallProfile profile, bool blocked) =>
        Policy().set_DefaultOutboundAction((int)profile, blocked ? ActionBlock : ActionAllow);

    public IReadOnlyList<FirewallRule> GetRules()
    {
        var result = new List<FirewallRule>();
        foreach (var com in Enumerate(Policy().Rules))
        {
            try
            {
                result.Add(Read(com));
            }
            catch (COMException)
            {
                // Okunamayan tek bir kural tüm listeyi bozmasın.
            }
            finally
            {
                Marshal.ReleaseComObject(com);
            }
        }
        return result;
    }

    public void AddRule(FirewallRule rule)
    {
        var type = Type.GetTypeFromProgID("HNetCfg.FWRule", throwOnError: true)!;
        var com = (INetFwRule3)Activator.CreateInstance(type)!;
        try
        {
            com.Name = rule.Name;
            if (rule.Description is not null)
                com.Description = rule.Description;
            if (rule.ApplicationName is not null)
                com.ApplicationName = rule.ApplicationName;
            if (rule.ServiceName is not null)
                com.ServiceName = rule.ServiceName;
            if (rule.PackageSid is not null)
                com.LocalAppPackageId = rule.PackageSid;

            // Portlar ancak protokol belirlendikten sonra atanabilir.
            com.Protocol = rule.Protocol;
            if (rule.LocalPorts is not null)
                com.LocalPorts = rule.LocalPorts;
            if (rule.RemotePorts is not null)
                com.RemotePorts = rule.RemotePorts;
            if (rule.RemoteAddresses is not null)
                com.RemoteAddresses = rule.RemoteAddresses;

            com.Direction = (int)rule.Direction;
            com.Action = rule.Action == RuleAction.Allow ? ActionAllow : ActionBlock;
            com.Profiles = rule.Profiles;
            if (rule.Grouping is not null)
                com.Grouping = rule.Grouping;
            com.Enabled = rule.Enabled;

            Policy().Rules.Add(com);
        }
        finally
        {
            Marshal.ReleaseComObject(com);
        }
    }

    public void RemoveRule(string name)
    {
        try
        {
            Policy().Rules.Remove(name);
        }
        catch (FileNotFoundException)
        {
            // Kural zaten yok.
        }
        catch (COMException ex) when (ex.HResult == unchecked((int)0x80070002))
        {
            // Kural zaten yok.
        }
    }

    public int SetRulesEnabled(IReadOnlyDictionary<string, int> fingerprintCounts, bool enabled)
    {
        if (fingerprintCounts.Count == 0)
            return 0;

        var remaining = new Dictionary<string, int>(fingerprintCounts);
        var changed = 0;
        foreach (var com in Enumerate(Policy().Rules))
        {
            try
            {
                if (com.Enabled == enabled)
                    continue;
                var key = RuleFingerprint.Of(Read(com));
                if (!remaining.TryGetValue(key, out var left) || left <= 0)
                    continue;

                com.Enabled = enabled;
                remaining[key] = left - 1;
                changed++;
            }
            finally
            {
                Marshal.ReleaseComObject(com);
            }
        }
        return changed;
    }

    private static INetFwPolicy2 Policy()
    {
        var type = Type.GetTypeFromProgID("HNetCfg.FwPolicy2", throwOnError: true)!;
        return (INetFwPolicy2)Activator.CreateInstance(type)!;
    }

    private static IEnumerable<INetFwRule3> Enumerate(INetFwRules rules)
    {
        var enumerator = (IEnumVARIANT)rules.get__NewEnum();
        var buffer = new object[1];
        while (enumerator.Next(1, buffer, IntPtr.Zero) == 0)
        {
            if (buffer[0] is INetFwRule3 rule)
                yield return rule;
            buffer[0] = null!;
        }
    }

    private static FirewallRule Read(INetFwRule3 com) => new()
    {
        Name = com.Name ?? string.Empty,
        Description = com.Description,
        ApplicationName = com.ApplicationName,
        ServiceName = com.ServiceName,
        PackageSid = Safe(() => com.LocalAppPackageId),
        Grouping = com.Grouping,
        Protocol = com.Protocol,
        LocalPorts = com.LocalPorts,
        RemotePorts = com.RemotePorts,
        RemoteAddresses = com.RemoteAddresses,
        Direction = (RuleDirection)com.Direction,
        Action = com.Action == ActionAllow ? RuleAction.Allow : RuleAction.Block,
        Enabled = com.Enabled,
        Profiles = com.Profiles,
    };

    private static string? Safe(Func<string?> read)
    {
        try
        {
            return read();
        }
        catch (COMException)
        {
            return null;
        }
    }
}
