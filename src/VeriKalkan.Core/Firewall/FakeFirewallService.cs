namespace VeriKalkan.Core.Firewall;

/// <summary>
/// Bellekte çalışan sahte güvenlik duvarı. Gerçek sisteme hiç dokunmaz.
/// Debug derlemesinde ve testlerde kullanılır.
/// </summary>
public sealed class FakeFirewallService : IFirewallService
{
    private readonly object _gate = new();
    private readonly List<FirewallRule> _rules = [];
    private readonly Dictionary<FirewallProfile, bool> _enabled = new();
    private readonly Dictionary<FirewallProfile, bool> _outboundBlocked = new();

    public FakeFirewallService(bool withSampleRules = true)
    {
        foreach (var p in FirewallConstants.Profiles)
        {
            _enabled[p] = true;
            _outboundBlocked[p] = false;
        }

        if (withSampleRules)
        {
            // Gerçek bir Windows'ta bulunan türden örnek kurallar.
            _rules.Add(new FirewallRule
            {
                Name = "Temel Ağ İletişimi - DNS (UDP-Out)",
                Grouping = FirewallConstants.CoreNetworkingGroup,
                Protocol = FirewallConstants.ProtocolUdp,
                RemotePorts = "53",
            });
            _rules.Add(new FirewallRule { Name = "Microsoft Store", PackageSid = "S-1-15-2-1-2-3", Grouping = "Microsoft Store" });
            _rules.Add(new FirewallRule { Name = "Steam", ApplicationName = @"C:\Program Files (x86)\Steam\steam.exe" });
            _rules.Add(new FirewallRule { Name = "Steam", ApplicationName = @"C:\Program Files (x86)\Steam\steam.exe", Direction = RuleDirection.Inbound });
            _rules.Add(new FirewallRule { Name = "Kapalı eski kural", ApplicationName = @"C:\eski.exe", Enabled = false });
        }
    }

    public bool IsFake => true;

    public bool CanModifyLocalPolicy { get; set; } = true;

    /// <summary>Testler için: belirli sayıda işlemden sonra hata fırlatır.</summary>
    public int? FailAfterWrites { get; set; }

    private int _writes;

    public bool GetFirewallEnabled(FirewallProfile profile)
    {
        lock (_gate)
            return _enabled[profile];
    }

    public void SetFirewallEnabled(FirewallProfile profile, bool enabled)
    {
        lock (_gate)
        {
            CountWrite();
            _enabled[profile] = enabled;
        }
    }

    public bool GetOutboundBlocked(FirewallProfile profile)
    {
        lock (_gate)
            return _outboundBlocked[profile];
    }

    public void SetOutboundBlocked(FirewallProfile profile, bool blocked)
    {
        lock (_gate)
        {
            CountWrite();
            _outboundBlocked[profile] = blocked;
        }
    }

    public IReadOnlyList<FirewallRule> GetRules()
    {
        lock (_gate)
            return [.. _rules];
    }

    public void AddRule(FirewallRule rule)
    {
        lock (_gate)
        {
            CountWrite();
            _rules.Add(rule);
        }
    }

    public void RemoveRule(string name)
    {
        lock (_gate)
        {
            CountWrite();
            var index = _rules.FindIndex(r => r.Name == name);
            if (index >= 0)
                _rules.RemoveAt(index);
        }
    }

    public int SetRulesEnabled(IReadOnlyDictionary<string, int> fingerprintCounts, bool enabled)
    {
        lock (_gate)
        {
            var remaining = new Dictionary<string, int>(fingerprintCounts);
            var changed = 0;
            for (var i = 0; i < _rules.Count; i++)
            {
                var rule = _rules[i];
                if (rule.Enabled == enabled)
                    continue;
                var key = RuleFingerprint.Of(rule);
                if (!remaining.TryGetValue(key, out var left) || left <= 0)
                    continue;

                CountWrite();
                _rules[i] = rule with { Enabled = enabled };
                remaining[key] = left - 1;
                changed++;
            }
            return changed;
        }
    }

    private void CountWrite()
    {
        _writes++;
        if (FailAfterWrites is { } limit && _writes > limit)
            throw new InvalidOperationException("Sahte güvenlik duvarı: yapay hata.");
    }
}
