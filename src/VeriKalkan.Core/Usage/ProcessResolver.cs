using VeriKalkan.Core.Apps;
using VeriKalkan.Core.Usage.Interop;

namespace VeriKalkan.Core.Usage;

/// <summary>PID → uygulama. Sonuçlar kısa süre önbelleğe alınır.</summary>
public sealed class ProcessResolver : IProcessResolver
{
    private static readonly TimeSpan CacheLife = TimeSpan.FromSeconds(30);
    private static readonly string WindowsDir = Environment.GetFolderPath(Environment.SpecialFolder.Windows) + "\\";
    private static readonly string SvcHost = Path.Combine(Environment.SystemDirectory, "svchost.exe");

    private readonly AppDirectory _directory;
    private readonly Dictionary<int, (ProcessIdentity? Identity, DateTime At)> _cache = [];
    private readonly object _gate = new();
    private Dictionary<int, List<string>> _services = [];
    private DateTime _servicesAt;

    public ProcessResolver(AppDirectory directory)
    {
        _directory = directory;
        // Uygulama listesi değişince eski eşleşmeler (ör. "Steam Client WebHelper") yenilensin.
        directory.Changed += (_, _) =>
        {
            lock (_gate)
                _cache.Clear();
        };
    }

    public ProcessIdentity? Resolve(int pid, bool fresh = false)
    {
        var now = DateTime.UtcNow;
        lock (_gate)
        {
            if (!fresh && _cache.TryGetValue(pid, out var hit) && now - hit.At < CacheLife)
                return hit.Identity;
        }

        var identity = ResolveCore(pid, fresh);
        lock (_gate)
        {
            _cache[pid] = (identity, now);
            if (_cache.Count > 2000)
            {
                foreach (var old in _cache.Where(c => now - c.Value.At > CacheLife).Select(c => c.Key).ToList())
                    _cache.Remove(old);
            }
        }
        return identity;
    }

    private ProcessIdentity? ResolveCore(int pid, bool fresh)
    {
        if (pid == Environment.ProcessId)
            return new(pid, "self", "VeriKalkan", ProcessCategory.Self, null, CanClose: false, CanBlock: false);

        var path = pid is 0 or 4 ? null : ProcessPaths.TryGet(pid);
        if (path is null)
        {
            // Çekirdek ya da korumalı bir sistem süreci (ya da süreç çoktan kapandı).
            return pid is 0 or 4
                ? new(pid, "sys", "Windows", ProcessCategory.System, null, CanClose: false, CanBlock: false)
                : null;
        }

        // VeriKalkan'ın kendisi (başka bir kopyası, ör. deneme sürümü dahil): kapatılmaz, engellenmez.
        if (string.Equals(Path.GetFileName(path), "VeriKalkan.exe", StringComparison.OrdinalIgnoreCase))
            return new(pid, "self", "VeriKalkan", ProcessCategory.Self, null, CanClose: false, CanBlock: false);

        if (string.Equals(path, SvcHost, StringComparison.OrdinalIgnoreCase))
        {
            var services = ServicesOf(pid, fresh);
            if (services.Any(s => AppInfo.WindowsUpdate.ServiceNames!.Contains(s, StringComparer.OrdinalIgnoreCase)))
                return new(pid, AppInfo.WindowsUpdate.Id, AppInfo.WindowsUpdate.Name, ProcessCategory.WindowsUpdate, AppInfo.WindowsUpdate, CanClose: false, CanBlock: true);
            return new(pid, "svc:windows", "Windows hizmetleri", ProcessCategory.WindowsServices, null, CanClose: false, CanBlock: false);
        }

        var isWindows = path.StartsWith(WindowsDir, StringComparison.OrdinalIgnoreCase);

        if (ProcessPaths.TryGetPackageFamily(pid) is { } family)
        {
            var app = _directory.FindByPackage(family) ?? new AppInfo
            {
                Id = AppInfo.StoreId(family),
                Name = AppCatalog.FriendlyName(path),
                Kind = AppKind.Store,
                PackageFamilyName = family,
            };
            return new(pid, app.Id, app.Name, ProcessCategory.App, app, CanClose: !isWindows, CanBlock: true);
        }

        var desktop = _directory.FindByExe(path) ?? new AppInfo
        {
            Id = AppInfo.DesktopId(path),
            Name = AppCatalog.FriendlyName(path),
            Kind = AppKind.Desktop,
            ExePath = path,
        };
        return new(pid, desktop.Id, desktop.Name, ProcessCategory.App, desktop, CanClose: !isWindows, CanBlock: true);
    }

    private List<string> ServicesOf(int pid, bool fresh)
    {
        lock (_gate)
        {
            if (fresh || DateTime.UtcNow - _servicesAt > CacheLife || !_services.ContainsKey(pid))
            {
                _services = ServiceMap.Snapshot();
                _servicesAt = DateTime.UtcNow;
            }
            return _services.GetValueOrDefault(pid) ?? [];
        }
    }
}
