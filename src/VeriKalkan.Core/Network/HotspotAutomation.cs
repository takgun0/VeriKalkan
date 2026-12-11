using VeriKalkan.Core.Protection;
using VeriKalkan.Core.Storage;

namespace VeriKalkan.Core.Network;

public enum HotspotEventKind
{
    /// <summary>Hotspot ağına bağlanıldı, Tasarruf Modu açıldı.</summary>
    AutoEnabled,

    /// <summary>Hotspot ağından ayrılındı, Tasarruf Modu kapandı.</summary>
    AutoDisabled,

    /// <summary>Windows bu ağı ölçülü sayıyor ama listede yok: "hotspot mu?" diye sorulmalı.</summary>
    SuggestHotspot,

    /// <summary>Wi-Fi'ye bağlı ama ağın adı okunamıyor (konum izni).</summary>
    NameHidden,

    /// <summary>Mod açılıp kapatılamadı.</summary>
    Failed,
}

public sealed record HotspotEvent(HotspotEventKind Kind, string? Network, Exception? Error = null);

/// <summary>
/// "Hotspot ağım" listesindeki bir ağa bağlanınca Tasarruf Modu'nu açar, ayrılınca kapatır.
/// Yalnızca geçişlerde davranır: kullanıcı modu elle değiştirirse onunla çekişmez.
/// </summary>
public sealed class HotspotAutomation : IDisposable
{
    /// <summary>Ağ kısa süre gidip gelirse (ör. sinyal zayıf) mod açılıp kapanmasın diye beklenen süre.</summary>
    public static readonly TimeSpan DefaultSettle = TimeSpan.FromSeconds(4);

    private readonly INetworkMonitor _network;
    private readonly SettingsStore _settings;
    private readonly ProtectionManager _protection;
    private readonly TimeSpan _settle;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly HashSet<string> _suggested = new(StringComparer.OrdinalIgnoreCase);
    private Timer? _timer;
    private bool _evaluated;
    private string? _lastName;
    private bool _lastWasHotspot;
    private bool _warnedHidden;
    private List<string> _knownHotspots = [];
    private readonly Func<string, bool>? _meteredByUs;

    /// <param name="meteredByUs">VeriKalkan'ın ölçülü yaptığı ağlar için "hotspot mu?" diye sorulmaz.</param>
    public HotspotAutomation(INetworkMonitor network, SettingsStore settings, ProtectionManager protection, TimeSpan? settle = null, Func<string, bool>? meteredByUs = null)
    {
        _meteredByUs = meteredByUs;
        _network = network;
        _settings = settings;
        _protection = protection;
        _settle = settle ?? DefaultSettle;
    }

    /// <summary>Kullanıcıya gösterilecek olaylar. Arka plan iş parçacığından gelebilir.</summary>
    public event EventHandler<HotspotEvent>? Notify;

    /// <summary>Bağlı ağ ya da hotspot listesi değişti (arayüz yenilensin).</summary>
    public event EventHandler? StateChanged;

    public NetworkSnapshot Network => _network.Current;

    public bool IsOnHotspot => _settings.Current.IsHotspot(_network.Current.Name);

    public void Start()
    {
        _network.Start();
        _knownHotspots = _settings.Current.HotspotNetworks;
        _network.Changed += OnNetworkChanged;
        _settings.Changed += OnSettingsChanged;
        StateChanged?.Invoke(this, EventArgs.Empty);
        _ = EvaluateAsync(listChanged: false);
    }

    public void Dispose()
    {
        _network.Changed -= OnNetworkChanged;
        _settings.Changed -= OnSettingsChanged;
        _timer?.Dispose();
    }

    private void OnNetworkChanged(object? sender, EventArgs e)
    {
        StateChanged?.Invoke(this, EventArgs.Empty);
        // Kısa kopmalarda mod açılıp kapanmasın: ağ bir süre aynı kalınca karar ver.
        _timer?.Dispose();
        _timer = new Timer(_ => _ = EvaluateAsync(listChanged: false), null, _settle, Timeout.InfiniteTimeSpan);
    }

    private void OnSettingsChanged(object? sender, EventArgs e)
    {
        var now = _settings.Current.HotspotNetworks;
        var added = now.Except(_knownHotspots, StringComparer.OrdinalIgnoreCase).Any();
        _knownHotspots = now;
        StateChanged?.Invoke(this, EventArgs.Empty);
        if (added)
            _ = EvaluateAsync(listChanged: true);
    }

    /// <param name="listChanged">Hotspot listesine ağ eklendi: şu anki ağ yeni hotspot olduysa mod açılır.</param>
    internal async Task EvaluateAsync(bool listChanged)
    {
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            var current = _network.Current;
            var settings = _settings.Current;
            var name = current.Name;
            var isHotspot = settings.IsHotspot(name);
            var networkChanged = !_evaluated || !string.Equals(name, _lastName, StringComparison.OrdinalIgnoreCase);

            if (isHotspot && !_protection.IsOn && (networkChanged || (listChanged && !_lastWasHotspot)))
            {
                await RunAsync(_protection.EnableAsync, HotspotEventKind.AutoEnabled, name).ConfigureAwait(false);
            }
            else if (!isHotspot && _lastWasHotspot && networkChanged && _protection.IsOn)
            {
                await RunAsync(_protection.DisableAsync, HotspotEventKind.AutoDisabled, _lastName).ConfigureAwait(false);
            }

            if (networkChanged && name is not null && !isHotspot && current.IsMetered
                && !settings.IgnoredNetworks.Contains(name, StringComparer.OrdinalIgnoreCase)
                && _meteredByUs?.Invoke(name) != true
                && _suggested.Add(name))
            {
                Notify?.Invoke(this, new HotspotEvent(HotspotEventKind.SuggestHotspot, name));
            }

            if (current.NameHidden && !_warnedHidden)
            {
                _warnedHidden = true;
                Notify?.Invoke(this, new HotspotEvent(HotspotEventKind.NameHidden, null));
            }

            _evaluated = true;
            _lastName = name;
            _lastWasHotspot = isHotspot;
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task RunAsync(Func<Task> action, HotspotEventKind kind, string? network)
    {
        try
        {
            await action().ConfigureAwait(false);
            Notify?.Invoke(this, new HotspotEvent(kind, network));
        }
        catch (Exception ex)
        {
            Notify?.Invoke(this, new HotspotEvent(HotspotEventKind.Failed, network, ex));
        }
    }
}

/// <summary>Testler ve deneme için elle ayarlanan ağ.</summary>
public sealed class FakeNetworkMonitor : INetworkMonitor
{
    public NetworkSnapshot Current { get; private set; } = NetworkSnapshot.None;

    public event EventHandler? Changed;

    public void Start()
    {
    }

    public List<string> Known { get; } = [];

    public IReadOnlyList<string> KnownWifiNames() => Known;

    public void Set(NetworkSnapshot snapshot)
    {
        Current = snapshot;
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
