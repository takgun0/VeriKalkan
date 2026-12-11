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

    /// <summary>İnternete çıkmaya çalışıyor ama güvenlik duvarı reddediyor (ve trafiği yok).</summary>
    public bool IsBlockedAttempt { get; init; }
}

/// <summary>Bir ölçüm turunda uygulamaların harcadığı bayt.</summary>
public sealed record UsageSample(DateTime At, IReadOnlyList<(ProcessIdentity Identity, long Bytes)> Apps);

/// <summary>
/// Kullanım kaynağını saniyede bir okur, süreçleri uygulamalara göre toplar; anlık hızı ve
/// bugünkü toplamı hesaplar. Güvenlik duvarınca reddedilen bağlantı denemelerini de gösterir.
/// </summary>
public sealed class LiveUsageMonitor : IDisposable
{
    public static readonly TimeSpan VisibleFor = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan QuietBeforeBlocked = TimeSpan.FromSeconds(10);
    private const int SpeedWindow = 3;

    private readonly IUsageSource _source;
    private readonly IProcessResolver _resolver;
    private readonly Dictionary<string, AppState> _apps = [];
    private readonly object _gate = new();
    private Timer? _timer;
    private DateOnly _day;
    private IReadOnlyDictionary<string, long> _seed = new Dictionary<string, long>();
    private DateOnly _seedDay;
    private UsageSample? _lastSample;

    public LiveUsageMonitor(IUsageSource source, IProcessResolver resolver)
    {
        _source = source;
        _resolver = resolver;
    }

    /// <summary>Her ölçümden sonra (saniyede bir) tetiklenir. Arka plan iş parçacığından gelir.</summary>
    public event EventHandler<IReadOnlyList<LiveAppUsage>>? Updated;

    /// <summary>Her turda harcanan baytlar (geçmişe yazmak için). Arka plan iş parçacığından gelir.</summary>
    public event EventHandler<UsageSample>? Measured;

    public bool IsFake => _source.IsFake;

    /// <summary>Uygulama yeniden açıldığında "Bugün" toplamları geçmişten devam etsin.</summary>
    public void SeedToday(DateOnly day, IReadOnlyDictionary<string, long> totals)
    {
        lock (_gate)
        {
            _seedDay = day;
            _seed = totals;
            foreach (var state in _apps.Values)
            {
                if (_day == day && totals.TryGetValue(state.Identity.Key, out var t) && t > state.TodayBytes)
                    state.TodayBytes = t;
            }
        }
    }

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
            if (_lastSample is { Apps.Count: > 0 } sample)
                Measured?.Invoke(this, sample);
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
        var blocked = _source.DrainBlockedAttempts();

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

            foreach (var pid in blocked)
            {
                if (_resolver.Resolve(pid) is { CanBlock: true } identity)
                    StateOf(identity).LastAttempt = now;
            }

            var visible = new List<LiveAppUsage>();
            var measured = new List<(ProcessIdentity, long)>();
            foreach (var state in _apps.Values)
            {
                if (state.SecondBytes > 0)
                    measured.Add((state.Identity, state.SecondBytes));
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

            _lastSample = new UsageSample(now, measured);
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
        {
            _apps[identity.Key] = state = new AppState(identity);
            if (_day == _seedDay)
                state.TodayBytes = _seed.GetValueOrDefault(identity.Key);
        }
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
