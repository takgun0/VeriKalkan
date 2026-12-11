using VeriKalkan.Core.Apps;

namespace VeriKalkan.Core.Usage;

/// <summary>"Steam arka planda 120 MB harcadı" uyarısı.</summary>
public sealed record BackgroundAlert(string Key, string Name, long Bytes, AppInfo? App, bool CanClose, bool CanBlock);

/// <summary>Bir uygulamanın açık (görünen) bir penceresi var mı?</summary>
public interface IWindowedApps
{
    bool HasVisibleWindow(string key);
}

/// <summary>
/// Hotspot ağındayken penceresi olmayan (arka planda çalışan) bir uygulama kısa sürede çok veri
/// harcarsa haber verir. Aynı uygulama için bir saat içinde tekrar uyarmaz.
/// </summary>
public sealed class BackgroundUsageWatcher : IDisposable
{
    public const long DefaultThreshold = 50L * 1024 * 1024;
    public static readonly TimeSpan DefaultWindow = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan Cooldown = TimeSpan.FromHours(1);
    private static readonly TimeSpan WindowRecheck = TimeSpan.FromSeconds(30);

    private readonly LiveUsageMonitor? _monitor;
    private readonly Func<bool> _isOnHotspot;
    private readonly IWindowedApps _windows;
    private readonly long _threshold;
    private readonly TimeSpan _window;
    private readonly Dictionary<string, AppTrack> _tracks = [];
    private readonly object _gate = new();

    public BackgroundUsageWatcher(
        LiveUsageMonitor? monitor,
        Func<bool> isOnHotspot,
        IWindowedApps windows,
        long threshold = DefaultThreshold,
        TimeSpan? window = null)
    {
        _monitor = monitor;
        _isOnHotspot = isOnHotspot;
        _windows = windows;
        _threshold = threshold;
        _window = window ?? DefaultWindow;
        if (_monitor is not null)
            _monitor.Updated += OnUpdated;
    }

    /// <summary>Arka plan iş parçacığından gelir.</summary>
    public event EventHandler<BackgroundAlert>? Alert;

    public void Dispose()
    {
        if (_monitor is not null)
            _monitor.Updated -= OnUpdated;
    }

    private void OnUpdated(object? sender, IReadOnlyList<LiveAppUsage> list)
    {
        try
        {
            foreach (var alert in Observe(list, DateTime.Now))
                Alert?.Invoke(this, alert);
        }
        catch (Exception)
        {
            // Uyarı hesaplanamazsa ölçüm etkilenmesin.
        }
    }

    internal List<BackgroundAlert> Observe(IReadOnlyList<LiveAppUsage> list, DateTime now)
    {
        var alerts = new List<BackgroundAlert>();
        var onHotspot = _isOnHotspot();
        lock (_gate)
        {
            foreach (var u in list)
            {
                if (!_tracks.TryGetValue(u.Key, out var t))
                    _tracks[u.Key] = t = new AppTrack { LastTotal = u.TodayBytes };

                // Bugünkü toplamın farkı = son turda harcanan. Gece yarısı toplam sıfırlanır.
                var delta = u.TodayBytes >= t.LastTotal ? u.TodayBytes - t.LastTotal : u.TodayBytes;
                t.LastTotal = u.TodayBytes;

                if (!onHotspot || (!u.CanClose && !u.CanBlock))
                {
                    t.Samples.Clear();
                    t.Sum = 0;
                    continue;
                }

                if (delta > 0)
                {
                    t.Samples.Enqueue((now, delta));
                    t.Sum += delta;
                }
                while (t.Samples.Count > 0 && now - t.Samples.Peek().At > _window)
                    t.Sum -= t.Samples.Dequeue().Bytes;

                if (t.Sum <= _threshold || now < t.MutedUntil || now < t.NextWindowCheck)
                    continue;

                if (_windows.HasVisibleWindow(u.Key))
                {
                    // Önünde açık duran bir uygulama: kullanıcı zaten görüyor.
                    t.NextWindowCheck = now + WindowRecheck;
                    continue;
                }

                alerts.Add(new BackgroundAlert(u.Key, u.Name, t.Sum, u.App, u.CanClose, u.CanBlock));
                t.MutedUntil = now + Cooldown;
                t.Samples.Clear();
                t.Sum = 0;
            }
        }
        return alerts;
    }

    private sealed class AppTrack
    {
        public long LastTotal { get; set; }
        public Queue<(DateTime At, long Bytes)> Samples { get; } = new();
        public long Sum { get; set; }
        public DateTime MutedUntil { get; set; }
        public DateTime NextWindowCheck { get; set; }
    }
}
