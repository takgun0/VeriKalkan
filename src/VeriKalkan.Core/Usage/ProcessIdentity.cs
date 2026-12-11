using VeriKalkan.Core.Apps;

namespace VeriKalkan.Core.Usage;

public enum ProcessCategory
{
    /// <summary>Normal uygulama.</summary>
    App,

    /// <summary>svchost içinde Windows Update hizmetleri.</summary>
    WindowsUpdate,

    /// <summary>svchost içindeki diğer Windows hizmetleri.</summary>
    WindowsServices,

    /// <summary>Çekirdek ve korumalı süreçler.</summary>
    System,

    /// <summary>VeriKalkan'ın kendisi.</summary>
    Self,
}

/// <summary>Bir sürecin hangi uygulamaya ait olduğu.</summary>
/// <param name="Key">Aynı uygulamanın süreçlerini gruplayan anahtar (ör. Steam'in tüm süreçleri).</param>
/// <param name="App">Engelleme için kullanılacak uygulama bilgisi.</param>
/// <param name="CanClose">"Kapat" gösterilsin mi? Windows'un kendi süreçlerinde gizlenir.</param>
/// <param name="CanBlock">"Engelle" gösterilsin mi?</param>
public sealed record ProcessIdentity(
    int Pid,
    string Key,
    string Name,
    ProcessCategory Category,
    AppInfo? App,
    bool CanClose,
    bool CanBlock);

public interface IProcessResolver
{
    /// <param name="fresh">Önbelleği atla (ör. kapatmadan önce PID'in hâlâ aynı uygulamada olduğunu doğrulamak için).</param>
    ProcessIdentity? Resolve(int pid, bool fresh = false);
}
