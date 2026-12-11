using VeriKalkan.Core.Storage;

namespace VeriKalkan.Core.Network;

/// <summary>
/// Tasarruf Modu açıkken bağlı Wi-Fi'ı Windows'ta ölçülü yapar; böylece Windows Update ve
/// Store gibi işler engele takılıp hata vermek yerine kendiliğinden bekler. Mod kapanınca
/// yalnızca VeriKalkan'ın ölçülü yaptığı ağlar eski haline döner (metered.json'da tutulur;
/// uygulama çökse bile bir sonraki açılışta geri alınır). Zaten ölçülü olan ağlara dokunulmaz.
/// </summary>
public sealed class MeteredSaver
{
    public const string StateFile = "metered";

    private readonly IMeteredSetting _setting;
    private readonly INetworkMonitor _network;
    private readonly JsonStore _store;
    private readonly SemaphoreSlim _gate = new(1, 1);

    // Mod açıkken kullanıcının elle değiştirdiği ağlar: onunla çekişilmez (mod kapanınca unutulur).
    private readonly HashSet<string> _userChoice = new(StringComparer.OrdinalIgnoreCase);

    public MeteredSaver(IMeteredSetting setting, INetworkMonitor network, JsonStore store)
    {
        _setting = setting;
        _network = network;
        _store = store;
    }

    /// <summary>Bu ağı şu an VeriKalkan mı ölçülü yaptı ("hotspot mu?" önerisi gösterilmesin diye).</summary>
    public bool ChangedByUs(string network) =>
        Load().Networks.Contains(network, StringComparer.OrdinalIgnoreCase);

    /// <summary>Mod açıksa bağlı Wi-Fi'ı ölçülü yapar, kapalıysa değiştirilen ağları geri alır.</summary>
    public async Task ReconcileAsync(bool modeOn)
    {
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            var state = Load();
            if (modeOn)
            {
                var current = _network.Current;
                if (current.Name is not { } name || current.IsMetered || _userChoice.Contains(name)
                    || state.Networks.Contains(name, StringComparer.OrdinalIgnoreCase))
                    return;
                // Önce kayıt, sonra değişiklik: arada çökerse geri alma yine çalışır.
                state.Networks.Add(name);
                Save(state);
                if (!await _setting.SetAsync(name, true).ConfigureAwait(false))
                {
                    state.Networks.Remove(name);
                    Save(state);
                }
                return;
            }

            _userChoice.Clear();
            foreach (var name in state.Networks.ToList())
            {
                // Ağ profili silinmiş olabilir; geri alma başarısız olsa da kayıt bırakılmaz.
                await _setting.SetAsync(name, false).ConfigureAwait(false);
                state.Networks.Remove(name);
            }
            Save(state);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Kullanıcı bu ağın ölçülü ayarını elle değiştirdi: mod kapanınca dokunulmaz.</summary>
    public void UserChanged(string network)
    {
        _gate.Wait();
        try
        {
            _userChoice.Add(network);
            var state = Load();
            if (state.Networks.RemoveAll(n => string.Equals(n, network, StringComparison.OrdinalIgnoreCase)) > 0)
                Save(state);
        }
        finally
        {
            _gate.Release();
        }
    }

    private MeteredState Load() => _store.TryLoad<MeteredState>(StateFile) ?? new MeteredState();

    private void Save(MeteredState state)
    {
        if (state.Networks.Count == 0)
            _store.Delete(StateFile);
        else
            _store.Save(StateFile, state);
    }
}

public sealed class MeteredState
{
    /// <summary>VeriKalkan'ın ölçülü yaptığı Wi-Fi ağları.</summary>
    public List<string> Networks { get; set; } = [];
}
