using VeriKalkan.Core.Storage;

namespace VeriKalkan.Core.Network;

/// <summary>
/// Hotspot olarak işaretlenen ağları Windows'ta sürekli, diğer ağları yalnızca Tasarruf Modu açıkken
/// ölçülü yapar; böylece Windows Update ve Store gibi işler kendiliğinden bekler. Ağ hotspot listesinden
/// çıkınca (ya da mod kapanınca) yalnızca VeriKalkan'ın değiştirdiği ağlar eski haline döner
/// (metered.json'da tutulur; uygulama çökse bile bir sonraki açılışta düzeltilir).
/// </summary>
public sealed class MeteredSaver
{
    public const string StateFile = "metered";

    private readonly IMeteredSetting _setting;
    private readonly INetworkMonitor _network;
    private readonly SettingsStore _settings;
    private readonly JsonStore _store;
    private readonly SemaphoreSlim _gate = new(1, 1);

    // Bu oturumda ölçülü yapılan profiller: kullanıcı Windows Ayarları'ndan geri alırsa çekişilmez.
    private readonly HashSet<string> _applied = new(StringComparer.Ordinal);

    public MeteredSaver(IMeteredSetting setting, INetworkMonitor network, SettingsStore settings, JsonStore store)
    {
        _setting = setting;
        _network = network;
        _settings = settings;
        _store = store;
    }

    /// <summary>Bu ağı şu an VeriKalkan mı ölçülü yaptı ("hotspot mu?" önerisi gösterilmesin diye).</summary>
    public bool ChangedByUs(string network) => Load().Networks.Any(n => WifiName.Same(n, network));

    /// <summary>Hotspot ağlarını (mod açıksa bağlı ağı da) ölçülü yapar, artık gerekmeyenleri geri alır.</summary>
    public async Task ReconcileAsync(bool modeOn)
    {
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            var state = Load();
            var settings = _settings.Current;
            var changed = false;

            if (!modeOn)
            {
                // Elle verilen karar hotspot'ta kalıcıdır; diğer ağlarda mod kapanınca unutulur.
                changed |= state.UserChoices.RemoveAll(n => !settings.IsHotspot(n)) > 0;

                foreach (var profile in state.Networks.Where(n => !settings.IsHotspot(n)).ToList())
                {
                    // Ağ profili silinmiş olabilir; geri alma başarısız olsa da kayıt bırakılmaz.
                    await _setting.SetAsync(profile, false).ConfigureAwait(false);
                    state.Networks.Remove(profile);
                    _applied.Remove(profile);
                    changed = true;
                }
            }

            IEnumerable<string> wanted = settings.HotspotNetworks;
            if (modeOn && _network.Current.Name is { } current)
                wanted = wanted.Append(current);

            foreach (var network in wanted.Where(w => !state.UserChoices.Any(c => WifiName.Same(c, w))))
            {
                foreach (var profile in _setting.Find(network).Where(p => !p.IsMetered))
                {
                    var recorded = state.Networks.Contains(profile.Name);
                    if (recorded && _applied.Contains(profile.Name))
                        continue;
                    // Önce kayıt, sonra değişiklik: arada çökerse geri alma yine çalışır.
                    if (!recorded)
                    {
                        state.Networks.Add(profile.Name);
                        Save(state);
                    }
                    if (await _setting.SetAsync(profile.Name, true).ConfigureAwait(false))
                    {
                        _applied.Add(profile.Name);
                    }
                    else
                    {
                        state.Networks.Remove(profile.Name);
                        changed = true;
                    }
                }
            }

            if (changed)
                Save(state);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Kullanıcı bu ağın ölçülü ayarını elle değiştirdi: karar geçerli kalır, geri alınmaz.</summary>
    /// <returns>Başarılıysa true.</returns>
    public async Task<bool> SetByUserAsync(string network, bool metered)
    {
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            var state = Load();
            state.Networks.RemoveAll(n => WifiName.Same(n, network));
            if (!state.UserChoices.Any(n => WifiName.Same(n, network)))
                state.UserChoices.Add(network);
            Save(state);

            var profiles = _setting.Find(network);
            var ok = profiles.Count > 0;
            foreach (var profile in profiles.Where(p => p.IsMetered != metered))
                ok &= await _setting.SetAsync(profile.Name, metered).ConfigureAwait(false);
            return ok;
        }
        finally
        {
            _gate.Release();
        }
    }

    private MeteredState Load() => _store.TryLoad<MeteredState>(StateFile) ?? new MeteredState();

    private void Save(MeteredState state)
    {
        if (state.Networks.Count == 0 && state.UserChoices.Count == 0)
            _store.Delete(StateFile);
        else
            _store.Save(StateFile, state);
    }
}

public sealed class MeteredState
{
    /// <summary>VeriKalkan'ın ölçülü yaptığı Wi-Fi profilleri (tam adlarıyla).</summary>
    public List<string> Networks { get; set; } = [];

    /// <summary>Ölçülü ayarını kullanıcının elle belirlediği ağlar.</summary>
    public List<string> UserChoices { get; set; } = [];
}
