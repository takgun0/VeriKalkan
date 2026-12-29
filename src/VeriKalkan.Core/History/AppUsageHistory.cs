using VeriKalkan.Core.Apps;
using VeriKalkan.Core.Network;
using VeriKalkan.Core.Storage;
using VeriKalkan.Core.Usage;

namespace VeriKalkan.Core.History;

/// <summary>Geçmişte adı ve ikonu gösterilebilsin diye saklanan uygulama bilgisi.</summary>
public sealed class AppRecord
{
    public string Name { get; set; } = string.Empty;

    public AppInfo? App { get; set; }
}

/// <summary>app-usage.json: gün → ağ → uygulama anahtarı → bayt.</summary>
public sealed class AppUsageData
{
    public Dictionary<string, Dictionary<string, Dictionary<string, long>>> Days { get; set; } = [];

    public Dictionary<string, AppRecord> Apps { get; set; } = [];
}

public sealed record AppTotal(string Key, string Name, AppInfo? App, long Bytes);

/// <summary>
/// Anlık ölçümü ağ + gün + uygulama bazında biriktirir ve 5 dakikada bir (ve çıkışta) app-usage.json'a yazar.
/// Her ölçüm kendi anına göre güne eklendiği için gece yarısı doğru bölünür. 90 günden eskisi silinir.
/// </summary>
public sealed class AppUsageHistory : IDisposable
{
    private const string FileName = "app-usage";
    private static readonly TimeSpan FlushEvery = TimeSpan.FromMinutes(5);

    private readonly JsonStore _store;
    private readonly LiveUsageMonitor? _monitor;
    private readonly INetworkMonitor _network;
    private readonly AppUsageData _data;
    private readonly object _gate = new();
    private Timer? _timer;
    private bool _dirty;

    public AppUsageHistory(JsonStore store, LiveUsageMonitor? monitor, INetworkMonitor network)
    {
        _store = store;
        _monitor = monitor;
        _network = network;
        _data = store.Load<AppUsageData>(FileName);
    }

    /// <summary>Geçmiş diske yazıldı. Arka plan iş parçacığından gelir.</summary>
    public event EventHandler? Changed;

    public void Start()
    {
        if (_monitor is not null)
        {
            _monitor.SeedToday(DateOnly.FromDateTime(DateTime.Now), TodayByApp(DateOnly.FromDateTime(DateTime.Now)));
            _monitor.Measured += OnMeasured;
        }
        _timer = new Timer(_ => Flush(), null, FlushEvery, FlushEvery);
    }

    public void Dispose()
    {
        if (_monitor is not null)
            _monitor.Measured -= OnMeasured;
        _timer?.Dispose();
        Flush();
    }

    private void OnMeasured(object? sender, UsageSample sample) => Record(sample, _network.Current.Name);

    internal void Record(UsageSample sample, string? network)
    {
        if (network is null)
            return; // Wi-Fi'ye bağlı değil ya da ağın adı bilinmiyor
        lock (_gate)
        {
            var dayKey = UsageDays.Key(DateOnly.FromDateTime(sample.At));
            if (!_data.Days.TryGetValue(dayKey, out var networks))
                _data.Days[dayKey] = networks = [];
            if (!networks.TryGetValue(network, out var apps))
                networks[network] = apps = [];
            foreach (var (identity, bytes) in sample.Apps)
            {
                apps[identity.Key] = apps.GetValueOrDefault(identity.Key) + bytes;
                if (!_data.Apps.TryGetValue(identity.Key, out var record))
                    _data.Apps[identity.Key] = record = new AppRecord();
                record.Name = identity.Name;
                record.App = identity.App ?? record.App;
            }
            _dirty = true;
        }
    }

    public void Flush()
    {
        lock (_gate)
        {
            if (!_dirty)
                return;
            var oldest = UsageDays.Oldest(DateOnly.FromDateTime(DateTime.Now));
            foreach (var key in _data.Days.Keys.Where(k => !UsageDays.TryParse(k, out var d) || d < oldest).ToList())
                _data.Days.Remove(key);
            var used = _data.Days.Values.SelectMany(n => n.Values).SelectMany(a => a.Keys).ToHashSet();
            foreach (var key in _data.Apps.Keys.Where(k => !used.Contains(k)).ToList())
                _data.Apps.Remove(key);
            _store.Save(FileName, _data);
            _dirty = false;
        }
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Bir ağda dönem içinde en çok harcayan uygulamalar.</summary>
    public IReadOnlyList<AppTotal> TopApps(string network, DateOnly from, DateOnly to)
    {
        lock (_gate)
        {
            var totals = new Dictionary<string, long>();
            foreach (var (dayKey, networks) in _data.Days)
            {
                if (!UsageDays.TryParse(dayKey, out var day) || day < from || day > to)
                    continue;
                if (!networks.TryGetValue(network, out var apps))
                    continue;
                foreach (var (key, bytes) in apps)
                    totals[key] = totals.GetValueOrDefault(key) + bytes;
            }
            return totals
                .Where(t => t.Value > 0)
                .Select(t =>
                {
                    var record = _data.Apps.GetValueOrDefault(t.Key);
                    return new AppTotal(t.Key, record?.Name ?? t.Key, record?.App, t.Value);
                })
                .OrderByDescending(t => t.Bytes)
                .ThenBy(t => t.Name, StringComparer.CurrentCulture)
                .ToList();
        }
    }

    /// <summary>Bir günde uygulamaların tüm ağlardaki toplamı.</summary>
    public IReadOnlyDictionary<string, long> TodayByApp(DateOnly day)
    {
        lock (_gate)
        {
            var result = new Dictionary<string, long>();
            if (_data.Days.TryGetValue(UsageDays.Key(day), out var networks))
            {
                foreach (var apps in networks.Values)
                {
                    foreach (var (key, bytes) in apps)
                        result[key] = result.GetValueOrDefault(key) + bytes;
                }
            }
            return result;
        }
    }
}
