using VeriKalkan.Core.Apps;

namespace VeriKalkan.Core.Usage;

/// <summary>"Şu an internet kullananlar" listesindeki bir satır.</summary>
public sealed record LiveAppUsage
{
    public required string Key { get; init; }
    public required string Name { get; init; }
    public required ProcessCategory Category { get; init; }
    public AppInfo? App { get; init; }
    public bool CanClose { get; init; }
    public bool CanBlock { get; init; }

    /// <summary>Son birkaç saniyenin ortalama hızı.</summary>
    public long BytesPerSecond { get; init; }

    /// <summary>Bugün harcanan toplam.</summary>
    public long TodayBytes { get; init; }

    /// <summary>Şu an internete çıkmaya çalışıyor ama trafiği yok (büyük ihtimalle engelleniyor).</summary>
    public bool IsBlockedAttempt { get; init; }
}

/// <summary>
/// Kullanım kaynağını saniyede bir okur, süreçleri uygulamalara göre toplar; anlık hızı ve
/// bugünkü toplamı hesaplar. Tasarruf Modu açıkken bağlanmaya çalışıp engellenenleri de bulur.
/// </summary>
public sealed class LiveUsageMonitor : IDisposable
{
    public static readonly TimeSpan VisibleFor = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan QuietBeforeBlocked = TimeSpan.FromSeconds(10);
    private const int SpeedWindow = 3;

    private readonly IUsageSource _source;
    private readonly IProcessResolver _resolver;
    private readonly Func<IReadOnlyCollection<int>> _pendingConnections;
    private readonly Func<bool> _protectionOn;
    private readonly Dictionary<string, AppState> _apps = [];
    private readonly object _gate = new();
    private Timer? _timer;
    private DateOnly _day;
    private int _ticks;

    public LiveUsageMonitor(
        IUsageSource source,
        IProcessResolver resolver,
        Func<bool> protectionOn,
        Func<IReadOnlyCollection<int>>? pendingConnections = null)
    {
        _source = source;
        _resolver = resolver;
        _protectionOn = protectionOn;
        _pendingConnections = pendingConnections ?? Interop.TcpConnections.PendingInternetConnections;
    }

    /// <summary>Her ölçümden sonra (saniyede bir) tetiklenir. Arka plan iş parçacığından gelir.</summary>
    public event EventHandler<IReadOnlyList<LiveAppUsage>>? Updated;

    public bool IsFake => _source.IsFake;

    public IReadOnlyList<LiveAppUsage> Current { get; private set; } = [];

    public void Start()
    {
        _source.Start();
        _timer = new Timer(_ => SafeTick(), null, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(1));
    }

    public void Dispose()
    {
        _timer?.Dispose();
        _source.Dispose();
    }

    private void SafeTick()
    {
        try
        {
            var list = Tick(DateTime.Now);
            Updated?.Invoke(this, list);
        }
        catch (Exception)
        {
            // Bir ölçüm turunun hatası izlemeyi durdurmasın.
        }
    }

    internal IReadOnlyList<LiveAppUsage> Tick(DateTime now)
    {
        var drained = _source.Drain();
        var pending = (_ticks++ % 2 == 0 && _protectionOn()) ? _pendingConnections() : null;

        lock (_gate)
        {
            var today = DateOnly.FromDateTime(now);
            if (today != _day)
            {
                // Gün değişti: bugünkü toplamlar sıfırlanır.
                foreach (var state in _apps.Values)
                    state.TodayBytes = 0;
                _day = today;
            }

            foreach (var (pid, bytes) in drained)
            {
                if (_resolver.Resolve(pid) is not { } identity)
                    continue;
                StateOf(identity).SecondBytes += bytes;
            }

            if (pending is not null)
            {
                foreach (var pid in pending)
                {
                    if (_resolver.Resolve(pid) is { CanBlock: true } identity)
                        StateOf(identity).LastAttempt = now;
                }
            }

            var visible = new List<LiveAppUsage>();
            foreach (var state in _apps.Values)
            {
                state.Recent.Enqueue(state.SecondBytes);
                while (state.Recent.Count > SpeedWindow)
                    state.Recent.Dequeue();
                state.TodayBytes += state.SecondBytes;
                if (state.SecondBytes > 0)
                    state.LastActive = now;
                state.SecondBytes = 0;

                var active = now - state.LastActive < VisibleFor;
                var attempted = now - state.LastAttempt < VisibleFor;
                if (!active && !attempted)
                    continue;

                var id = state.Identity;
                visible.Add(new LiveAppUsage
                {
                    Key = id.Key,
                    Name = id.Name,
                    Category = id.Category,
                    App = id.App,
                    CanClose = id.CanClose,
                    CanBlock = id.CanBlock,
                    BytesPerSecond = (long)state.Recent.Average(),
                    TodayBytes = state.TodayBytes,
                    IsBlockedAttempt = attempted && now - state.LastActive >= QuietBeforeBlocked,
                });
            }

            Current = visible
                .OrderBy(u => u.IsBlockedAttempt)
                .ThenByDescending(u => u.TodayBytes)
                .ThenBy(u => u.Name, StringComparer.CurrentCulture)
                .ToList();
            return Current;
        }
    }

    private AppState StateOf(ProcessIdentity identity)
    {
        if (!_apps.TryGetValue(identity.Key, out var state))
            _apps[identity.Key] = state = new AppState(identity);
        state.Identity = identity;
        return state;
    }

    private sealed class AppState(ProcessIdentity identity)
    {
        public ProcessIdentity Identity { get; set; } = identity;
        public long SecondBytes { get; set; }
        public long TodayBytes { get; set; }
        public Queue<long> Recent { get; } = new();
        public DateTime LastActive { get; set; } = DateTime.MinValue;
        public DateTime LastAttempt { get; set; } = DateTime.MinValue;
    }
}
