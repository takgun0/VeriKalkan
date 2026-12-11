namespace VeriKalkan.Core.Usage;

/// <summary>Süreç kimliğine (PID) göre internet trafiği ölçen kaynak.</summary>
public interface IUsageSource : IDisposable
{
    /// <summary>Gerçek ölçüm mü, deneme verisi mi?</summary>
    bool IsFake { get; }

    void Start();

    /// <summary>Son çağrıdan bu yana biriken byte'ları PID'e göre verir ve sayacı sıfırlar.</summary>
    IReadOnlyDictionary<int, long> Drain();

    /// <summary>
    /// Son çağrıdan bu yana internete bağlanmaya çalışıp güvenlik duvarınca reddedilen süreçler.
    /// </summary>
    IReadOnlyCollection<int> DrainBlockedAttempts();
}
