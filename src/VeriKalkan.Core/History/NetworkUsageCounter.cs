using System.Net.NetworkInformation;
using VeriKalkan.Core.Network;
using VeriKalkan.Core.Storage;
using Windows.Networking.Connectivity;

namespace VeriKalkan.Core.History;

public sealed record DayUsage(DateOnly Day, long Bytes);

/// <summary>Windows'un her Wi-Fi ağı için tuttuğu günlük veri ölçümü.</summary>
public interface INetworkUsageReader
{
    IReadOnlyList<string> WifiProfiles();

    Task<IReadOnlyList<DayUsage>> ReadDailyAsync(string profile, DateOnly from, DateOnly to);
}

/// <summary>
/// <c>ConnectionProfile.GetNetworkUsageAsync</c>: Windows'un kendi ölçümü. Uygulama kapalıyken ve
/// hatta kurulmadan önce harcanan veriyi de kapsar.
/// </summary>
public sealed class WindowsNetworkUsageReader : INetworkUsageReader
{
    /// <summary>Windows daha eskisini istemeyi "Parametre hatalı" ile reddediyor (60 gün ve üstü).</summary>
    public const int MaxDaysBack = 59;

    private static readonly NetworkUsageStates AnyState = new() { Roaming = TriStates.DoNotCare, Shared = TriStates.DoNotCare };

    public IReadOnlyList<string> WifiProfiles() =>
        NetworkInformation.GetConnectionProfiles()
            .Where(p => p.IsWlanConnectionProfile && !string.IsNullOrWhiteSpace(p.ProfileName))
            .Select(p => p.ProfileName.Trim())
            .Distinct(StringComparer.Ordinal)
            .ToList();

    public async Task<IReadOnlyList<DayUsage>> ReadDailyAsync(string profile, DateOnly from, DateOnly to)
    {
        // Adı yalnızca kenar boşluğuyla ayrılan profiller ("Telefonum" ve "Telefonum ") ekranda tek ağdır: toplanır.
        var connections = NetworkInformation.GetConnectionProfiles()
            .Where(p => p.IsWlanConnectionProfile && p.ProfileName.Trim() == profile)
            .ToList();
        if (connections.Count == 0)
            return [];
        var earliest = DateOnly.FromDateTime(DateTime.Today).AddDays(-MaxDaysBack);
        if (from < earliest)
            from = earliest;
        if (from > to)
            return [];

        // Günlük dilimler başlangıç anına göre bölünür: yerel gece yarısından başlatılır.
        var start = new DateTimeOffset(from.ToDateTime(TimeOnly.MinValue));
        var end = new DateTimeOffset(to.AddDays(1).ToDateTime(TimeOnly.MinValue));
        if (end > DateTimeOffset.Now)
            end = DateTimeOffset.Now;
        var totals = new SortedDictionary<DateOnly, long>();
        foreach (var connection in connections)
        {
            var usage = await connection.GetNetworkUsageAsync(start, end, DataUsageGranularity.PerDay, AnyState);
            for (var i = 0; i < usage.Count; i++)
            {
                var day = from.AddDays(i);
                if (day <= to)
                    totals[day] = totals.GetValueOrDefault(day) + (long)(usage[i].BytesSent + usage[i].BytesReceived);
            }
        }
        return totals.Select(t => new DayUsage(t.Key, t.Value)).ToList();
    }
}

/// <summary>usage.json: ağ adı → gün → bayt.</summary>
public sealed class NetworkUsageData
{
    public Dictionary<string, Dictionary<string, long>> Networks { get; set; } = [];

    /// <summary>Bütün ağların eksiksiz tarandığı son gün (yyyy-MM-dd); hiç taranmadıysa null.</summary>
    public string? ScannedThrough { get; set; }
}

/// <summary>
/// Her Wi-Fi ağında harcanan veriyi gün gün tutar (usage.json). Kaynak Windows'un kendi
/// ölçümüdür; okunamazsa Wi-Fi bağdaştırıcısının gönderdiği/aldığı bayt farkı kullanılır.
/// </summary>
public sealed class NetworkUsageCounter : IDisposable
{
    private const string FileName = "usage";
    private static readonly TimeSpan RefreshEvery = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan ScanPause = TimeSpan.FromMilliseconds(500);

    private readonly JsonStore _store;
    private readonly INetworkUsageReader _reader;
    private readonly INetworkMonitor _network;
    private readonly Func<long?>? _adapterBytes;
    private readonly NetworkUsageData _data;
    private readonly object _gate = new();
    private readonly SemaphoreSlim _refresh = new(1, 1);
    private Timer? _timer;
    private long? _lastAdapterBytes;

    /// <param name="adapterBytes">Yedek ölçüm: Wi-Fi bağdaştırıcısının toplam baytı (null: okunamadı).</param>
    public NetworkUsageCounter(JsonStore store, INetworkUsageReader reader, INetworkMonitor network, Func<long?>? adapterBytes = null)
    {
        _store = store;
        _reader = reader;
        _network = network;
        _adapterBytes = adapterBytes;
        _data = store.Load<NetworkUsageData>(FileName);
        MergeUntrimmedNames();
    }

    /// <summary>Eski sürüm "Telefonum " adını boşluğuyla kaydediyordu; bağlı ağla eşleşmediği için sayaç 0 görünüyordu.</summary>
    private void MergeUntrimmedNames()
    {
        foreach (var name in _data.Networks.Keys.Where(k => k != k.Trim()).ToList())
        {
            _data.Networks.Remove(name, out var days);
            if (!_data.Networks.TryGetValue(name.Trim(), out var target))
                _data.Networks[name.Trim()] = target = [];
            foreach (var (day, bytes) in days!)
                target[day] = target.GetValueOrDefault(day) + bytes;
        }
    }

    /// <summary>Sayılar değişti. Arka plan iş parçacığından gelir.</summary>
    public event EventHandler? Changed;

    /// <summary>Windows'un ölçümü okunamadı, yedek ölçüm kullanılıyor.</summary>
    public bool UsingFallback { get; private set; }

    public void Start()
    {
        _timer = new Timer(_ => _ = RefreshCurrentAsync(), null, RefreshEvery, RefreshEvery);
        _ = Task.Run(FullScanAsync);
    }

    public void Dispose() => _timer?.Dispose();

    public long Total(string network, DateOnly from, DateOnly to)
    {
        lock (_gate)
            return _data.Networks.TryGetValue(network, out var days) ? Sum(days, from, to) : 0;
    }

    /// <summary>Dönemde veri harcanan ağlar, en çok harcayan önce.</summary>
    public IReadOnlyList<(string Network, long Bytes)> ByNetwork(DateOnly from, DateOnly to)
    {
        lock (_gate)
        {
            return _data.Networks
                .Select(n => (Network: n.Key, Bytes: Sum(n.Value, from, to)))
                .Where(n => n.Bytes > 0)
                .OrderByDescending(n => n.Bytes)
                .ThenBy(n => n.Network, StringComparer.CurrentCulture)
                .ToList();
        }
    }

    /// <summary>
    /// Bilinen tüm Wi-Fi ağlarını Windows'tan okur (açılışta bir kez). Windows her ağ için yaklaşık bir
    /// saniye çalışır: ilk seferde bütün geçmiş, sonrakilerde yalnızca son taramadan beri geçen günler
    /// okunur ve işlemci sürekli dolu kalmasın diye ağlar arasında kısa ara verilir.
    /// </summary>
    public async Task FullScanAsync()
    {
        var today = DateOnly.FromDateTime(DateTime.Now);
        IReadOnlyList<string> profiles;
        try
        {
            profiles = _reader.WifiProfiles();
        }
        catch (Exception)
        {
            return;
        }

        // Önce bağlı ağ: ekranda hemen doğru sayı görünsün.
        var current = _network.Current.Name;
        var from = UsageDays.Oldest(today);
        if (UsageDays.TryParse(_data.ScannedThrough ?? string.Empty, out var scanned) && scanned <= today && scanned.AddDays(-1) > from)
            from = scanned.AddDays(-1);
        var complete = true;
        foreach (var profile in profiles.OrderBy(p => p == current ? 0 : 1))
        {
            try
            {
                Merge(profile, await _reader.ReadDailyAsync(profile, from, today).ConfigureAwait(false));
                if (profile == current)
                    Save();
            }
            catch (Exception)
            {
                // Tek bir ağın okunamaması diğerlerini durdurmasın; bir sonraki açılışta yine denenir.
                complete = false;
            }
            await Task.Delay(ScanPause).ConfigureAwait(false);
        }
        if (complete)
        {
            lock (_gate)
                _data.ScannedThrough = UsageDays.Key(today);
        }
        Save();
    }

    /// <summary>Bağlı ağın dünü ve bugünü (gece yarısı geçişi için dün de) yenilenir.</summary>
    public async Task RefreshCurrentAsync()
    {
        if (!await _refresh.WaitAsync(0).ConfigureAwait(false))
            return;
        try
        {
            var name = _network.Current.Name;
            var adapter = _adapterBytes?.Invoke();
            var delta = adapter is { } now && _lastAdapterBytes is { } last
                ? (now >= last ? now - last : now) // sayaç sıfırlandıysa eksiye düşme
                : 0;
            _lastAdapterBytes = adapter;
            if (name is null)
                return;

            var today = DateOnly.FromDateTime(DateTime.Now);
            try
            {
                Merge(name, await _reader.ReadDailyAsync(name, today.AddDays(-1), today).ConfigureAwait(false));
                UsingFallback = false;
            }
            catch (Exception)
            {
                UsingFallback = true;
                AddFallback(name, today, delta);
            }
            Save();
        }
        finally
        {
            _refresh.Release();
        }
    }

    internal void Merge(string network, IReadOnlyList<DayUsage> days)
    {
        lock (_gate)
        {
            if (!_data.Networks.TryGetValue(network, out var map))
                _data.Networks[network] = map = [];
            foreach (var d in days)
            {
                // Windows'un sayısı esastır; Windows eski günleri silmişse bizdeki kayıt kalır.
                if (d.Bytes > 0)
                    map[UsageDays.Key(d.Day)] = d.Bytes;
            }
        }
    }

    internal void AddFallback(string network, DateOnly day, long bytes)
    {
        if (bytes <= 0)
            return;
        lock (_gate)
        {
            if (!_data.Networks.TryGetValue(network, out var map))
                _data.Networks[network] = map = [];
            var key = UsageDays.Key(day);
            map[key] = map.GetValueOrDefault(key) + bytes;
        }
    }

    private void Save()
    {
        var oldest = UsageDays.Oldest(DateOnly.FromDateTime(DateTime.Now));
        lock (_gate)
        {
            foreach (var (network, days) in _data.Networks.ToList())
            {
                foreach (var key in days.Keys.Where(k => !UsageDays.TryParse(k, out var d) || d < oldest).ToList())
                    days.Remove(key);
                if (days.Count == 0)
                    _data.Networks.Remove(network);
            }
            _store.Save(FileName, _data);
        }
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private static long Sum(Dictionary<string, long> days, DateOnly from, DateOnly to) =>
        days.Where(d => UsageDays.TryParse(d.Key, out var day) && day >= from && day <= to).Sum(d => d.Value);

    /// <summary>Bağlı Wi-Fi bağdaştırıcılarının toplam gönderilen + alınan baytı.</summary>
    public static long? WifiAdapterBytes()
    {
        try
        {
            var wifi = NetworkInterface.GetAllNetworkInterfaces()
                .Where(n => n.NetworkInterfaceType == NetworkInterfaceType.Wireless80211 && n.OperationalStatus == OperationalStatus.Up)
                .ToList();
            if (wifi.Count == 0)
                return null;
            return wifi.Sum(n =>
            {
                var s = n.GetIPStatistics();
                return s.BytesSent + s.BytesReceived;
            });
        }
        catch (Exception)
        {
            return null;
        }
    }
}

/// <summary>Testler ve deneme modu için hazır veri döndürür.</summary>
public sealed class FakeNetworkUsageReader : INetworkUsageReader
{
    public Dictionary<string, Dictionary<DateOnly, long>> Data { get; } = [];

    public bool Fail { get; set; }

    public DateOnly LastFrom { get; private set; }

    public IReadOnlyList<string> WifiProfiles() => Data.Keys.ToList();

    public Task<IReadOnlyList<DayUsage>> ReadDailyAsync(string profile, DateOnly from, DateOnly to)
    {
        LastFrom = from;
        if (Fail)
            throw new InvalidOperationException("okunamadı");
        var days = Data.GetValueOrDefault(profile) ?? [];
        IReadOnlyList<DayUsage> result = Enumerable.Range(0, to.DayNumber - from.DayNumber + 1)
            .Select(i => from.AddDays(i))
            .Select(d => new DayUsage(d, days.GetValueOrDefault(d)))
            .ToList();
        return Task.FromResult(result);
    }
}
