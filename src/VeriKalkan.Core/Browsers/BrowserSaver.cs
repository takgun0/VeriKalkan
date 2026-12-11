using VeriKalkan.Core.Storage;

namespace VeriKalkan.Core.Browsers;

/// <summary>
/// Tasarruf Modu açıkken Chrome ve Edge'e veri tasarrufu politikaları yazar, mod kapanınca
/// eski haline döndürür. Yazmadan önce önceki değerler diske kaydedilir (browser-policy.json);
/// uygulama çökse bile bir sonraki açılışta <see cref="Reconcile"/> her şeyi geri alır.
/// </summary>
public sealed class BrowserSaver
{
    public const string StateFile = "browser-policy";
    public const string ChromeKey = @"SOFTWARE\Policies\Google\Chrome";
    public const string EdgeKey = @"SOFTWARE\Policies\Microsoft\Edge";

    /// <summary>Her iki tarayıcıya da yazılan politikalar.</summary>
    public static readonly IReadOnlyList<(string Name, int Value)> Policies =
    [
        ("NetworkPredictionOptions", 2), // Sayfaları önceden yükleme
        ("AutoplayAllowed", 0),          // Videoları kendiliğinden oynatma
        ("BackgroundModeEnabled", 0),    // Pencereler kapanınca arka planda çalışma
    ];

    private static readonly string[] BrowserKeys = [ChromeKey, EdgeKey];

    private readonly IPolicyRegistry _registry;
    private readonly JsonStore _store;
    private readonly object _gate = new();

    public BrowserSaver(IPolicyRegistry registry, JsonStore store)
    {
        _registry = registry;
        _store = store;
    }

    public bool IsApplied
    {
        get
        {
            lock (_gate)
                return _store.TryLoad<BrowserPolicyState>(StateFile) is not null;
        }
    }

    /// <summary>Uygulanması gerekiyorsa uygular, gerekmiyorsa geri alır.</summary>
    public void Reconcile(bool shouldApply)
    {
        if (shouldApply)
            Apply();
        else
            Remove();
    }

    /// <summary>Politikaları yazar. Zaten uygulanmışsa yalnızca değerleri tazeler.</summary>
    public void Apply()
    {
        lock (_gate)
        {
            var state = _store.TryLoad<BrowserPolicyState>(StateFile);
            if (state is null)
            {
                state = new BrowserPolicyState();
                foreach (var key in BrowserKeys)
                {
                    // Oluşturacağımız anahtarları en alttan yukarı doğru kaydet; geri alırken boşsa silinir.
                    foreach (var path in KeyChain(key))
                    {
                        if (!_registry.KeyExists(path) && !state.CreatedKeys.Contains(path))
                            state.CreatedKeys.Add(path);
                    }
                    foreach (var (name, _) in Policies)
                    {
                        var before = _registry.Get(key, name);
                        // Kullanıcının kendi DWORD dışı bir değeri varsa ona dokunma.
                        if (before.Exists && before.Dword is null)
                            continue;
                        state.Values.Add(new SavedPolicy { Key = key, Name = name, Previous = before.Dword });
                    }
                }
                // Önce yedek, sonra değişiklik: arada çökerse geri alma yine çalışır.
                _store.Save(StateFile, state);
            }

            foreach (var saved in state.Values)
                _registry.SetDword(saved.Key, saved.Name, Policies.First(p => p.Name == saved.Name).Value);
        }
    }

    /// <summary>Yazılan politikaları eski haline döndürür. Uygulanmamışsa hiçbir şey yapmaz.</summary>
    public void Remove()
    {
        lock (_gate)
        {
            if (_store.TryLoad<BrowserPolicyState>(StateFile) is not { } state)
                return;

            foreach (var saved in state.Values)
            {
                if (saved.Previous is { } previous)
                    _registry.SetDword(saved.Key, saved.Name, previous);
                else
                    _registry.Delete(saved.Key, saved.Name);
            }
            // En derindeki anahtar önce; yalnızca boşsa silinir.
            foreach (var key in state.CreatedKeys.OrderByDescending(k => k.Length))
                _registry.DeleteKeyIfEmpty(key);

            _store.Delete(StateFile);
        }
    }

    /// <summary>"SOFTWARE\Policies\Google\Chrome" → Google, Google\Chrome (Policies Windows'ta hep vardır).</summary>
    private static IEnumerable<string> KeyChain(string key)
    {
        var parts = key.Split('\\');
        for (var i = 3; i <= parts.Length; i++)
            yield return string.Join('\\', parts[..i]);
    }
}

public sealed class BrowserPolicyState
{
    public List<SavedPolicy> Values { get; set; } = [];

    /// <summary>VeriKalkan'ın oluşturduğu kayıt defteri anahtarları.</summary>
    public List<string> CreatedKeys { get; set; } = [];
}

public sealed class SavedPolicy
{
    public string Key { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    /// <summary>Önceki DWORD değeri; yoksa null (geri alırken silinir).</summary>
    public int? Previous { get; set; }
}
