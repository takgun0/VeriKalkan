namespace VeriKalkan.Core.Firewall;

/// <summary>
/// Windows Güvenlik Duvarı ile konuşan tek nokta. Uygulamanın geri kalanı
/// güvenlik duvarına doğrudan dokunmaz; böylece sahte (Fake) sürümle güvenle test edilebilir.
/// </summary>
public interface IFirewallService
{
    /// <summary>Gerçek güvenlik duvarı mı, deneme amaçlı sahte mi?</summary>
    bool IsFake { get; }

    /// <summary>Yerel değişikliklerin etkili olup olmadığı. Kurum (grup ilkesi) yönetiyorsa false.</summary>
    bool CanModifyLocalPolicy { get; }

    bool GetFirewallEnabled(FirewallProfile profile);

    void SetFirewallEnabled(FirewallProfile profile, bool enabled);

    /// <summary>Giden trafik varsayılan olarak engelleniyor mu?</summary>
    bool GetOutboundBlocked(FirewallProfile profile);

    void SetOutboundBlocked(FirewallProfile profile, bool blocked);

    /// <summary>Tüm kuralların anlık bir kopyası.</summary>
    IReadOnlyList<FirewallRule> GetRules();

    void AddRule(FirewallRule rule);

    /// <summary>Verilen adı taşıyan kuralı siler.</summary>
    void RemoveRule(string name);

    /// <summary>
    /// Parmak izi eşleşen kuralları açar ya da kapatır. Her parmak izi için en fazla
    /// verilen sayıda kural değiştirilir. Değiştirilen kural sayısını döner.
    /// </summary>
    int SetRulesEnabled(IReadOnlyDictionary<string, int> fingerprintCounts, bool enabled);
}
