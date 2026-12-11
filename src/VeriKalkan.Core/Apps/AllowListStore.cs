using VeriKalkan.Core.Storage;

namespace VeriKalkan.Core.Apps;

/// <summary>apps.json içeriği.</summary>
public sealed class AppListData
{
    /// <summary>İnternete çıkmasına izin verilen uygulamalar.</summary>
    public List<AppInfo> Allowed { get; set; } = [];

    /// <summary>Kullanıcının .exe seçerek eklediği uygulamalar (izinli olmasa da listede kalır).</summary>
    public List<AppInfo> Custom { get; set; } = [];
}

/// <summary>Hangi uygulamaların izinli olduğunu saklar.</summary>
public sealed class AllowListStore
{
    private const string FileName = "apps";
    private readonly JsonStore _store;
    private readonly object _gate = new();
    private AppListData _data;

    public AllowListStore(JsonStore store)
    {
        _store = store;
        _data = store.Load<AppListData>(FileName);
    }

    public event EventHandler? Changed;

    public IReadOnlyList<AppInfo> Allowed
    {
        get
        {
            lock (_gate)
                return [.. _data.Allowed];
        }
    }

    public IReadOnlyList<AppInfo> Custom
    {
        get
        {
            lock (_gate)
                return [.. _data.Custom];
        }
    }

    public int AllowedCount
    {
        get
        {
            lock (_gate)
                return _data.Allowed.Count;
        }
    }

    public bool IsAllowed(string id)
    {
        lock (_gate)
            return _data.Allowed.Any(a => a.Id == id);
    }

    public void SetAllowed(AppInfo app, bool allowed)
    {
        lock (_gate)
        {
            _data.Allowed.RemoveAll(a => a.Id == app.Id);
            if (allowed)
                _data.Allowed.Add(app);
            _store.Save(FileName, _data);
        }
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void AddCustom(AppInfo app)
    {
        lock (_gate)
        {
            _data.Custom.RemoveAll(a => a.Id == app.Id);
            _data.Custom.Add(app with { UserAdded = true });
            _store.Save(FileName, _data);
        }
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Reset()
    {
        lock (_gate)
        {
            _data = new AppListData();
            _store.Delete(FileName);
        }
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
