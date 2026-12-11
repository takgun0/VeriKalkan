using System.Diagnostics;

namespace VeriKalkan.Core.Usage;

/// <summary>
/// Deneme modu (yöneticisiz) için gerçekçi ama sahte kullanım üretir. Arayüzün isim ve
/// ikonları gerçek gösterebilmesi için bilgisayarda açık olan gerçek süreçleri kullanır.
/// </summary>
public sealed class FakeUsageSource : IUsageSource
{
    private readonly Random _random = new(42);
    private readonly List<(int Pid, double AverageKbPerSecond, double ActiveChance)> _profiles = [];
    private DateTime _last = DateTime.UtcNow;

    public bool IsFake => true;

    public void Start()
    {
        var windowsDir = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        var candidates = Process.GetProcesses()
            .Where(p => SafeHasWindow(p) && p.Id != Environment.ProcessId)
            .Select(p => (p.Id, Path: Apps.ProcessPaths.TryGet(p.Id)))
            .Where(p => p.Path is not null && !p.Path.StartsWith(windowsDir, StringComparison.OrdinalIgnoreCase))
            .DistinctBy(p => p.Path, StringComparer.OrdinalIgnoreCase)
            .Take(4)
            .ToList();

        // İlki "arka planda çok indiren" uygulama gibi davranır (Steam örneği).
        double[] speeds = [900, 120, 35, 8];
        double[] chances = [0.95, 0.6, 0.4, 0.25];
        for (var i = 0; i < candidates.Count; i++)
            _profiles.Add((candidates[i].Id, speeds[i], chances[i]));

        var svchost = Process.GetProcessesByName("svchost").FirstOrDefault();
        if (svchost is not null)
            _profiles.Add((svchost.Id, 15, 0.3));
    }

    public IReadOnlyDictionary<int, long> Drain()
    {
        var now = DateTime.UtcNow;
        var seconds = Math.Clamp((now - _last).TotalSeconds, 0, 5);
        _last = now;

        var result = new Dictionary<int, long>();
        foreach (var (pid, kbps, chance) in _profiles)
        {
            if (_random.NextDouble() > chance)
                continue;
            var jitter = 0.5 + _random.NextDouble();
            result[pid] = (long)(kbps * 1024 * jitter * seconds);
        }
        return result;
    }

    public IReadOnlyCollection<int> DrainBlockedAttempts() => [];

    public void Dispose()
    {
    }

    private static bool SafeHasWindow(Process p)
    {
        try
        {
            return p.MainWindowHandle != IntPtr.Zero;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }
}
