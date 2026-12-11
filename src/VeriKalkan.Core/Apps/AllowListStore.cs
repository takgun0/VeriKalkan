using VeriKalkan.Core.Storage;

namespace VeriKalkan.Core.Apps;

/// <summary>apps.json içeriği.</summary>
public sealed class AppListData
{
    /// <summary>İnternete çıkmasına izin verilen uygulamalar.</summary>
    public List<AppInfo> Allowed { get; set; } = [];

    /// <summary>Kullanıcının .exe seçerek eklediği uygulamalar (izinli olmasa da listede kalır).</summary>
    public List<AppInfo> Custom { get; set; } = [];

    /// <summary>
    /// Tasarruf Modu kapalıyken de engellenen uygulamalar. Kullanıcı engeli kaldırana
    /// ya da her şeyi sıfırlayana kadar güvenlik duvarında kalır.
    /// </summary>
    public List<AppInfo> Blocked { get; set; } = [];
}

/// <summary>Hangi uygulamaların izinli ya da her zaman engelli olduğunu saklar.</summary>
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

    public IReadOnlyList<AppInfo> Blocked
    {
        get
        {
            lock (_gate)
                return [.. _data.Blocked];
        }
    }

    public bool IsAllowed(string id)
    {
        lock (_gate)
            return _data.Allowed.Any(a => a.Id == id);
    }

    public bool IsBlocked(string id)
    {
        lock (_gate)
            return _data.Blocked.Any(a => a.Id == id);
    }

    /// <summary>İzin verince "her zaman engelli" işareti de kalkar.</summary>
    public void SetAllowed(AppInfo app, bool allowed)
    {
        lock (_gate)
        {
            _data.Allowed.RemoveAll(a => a.Id == app.Id);
            if (allowed)
            {
                _data.Allowed.Add(app);
                _data.Blocked.RemoveAll(a => a.Id == app.Id);
            }
            _store.Save(FileName, _data);
        }
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Her zaman engelle. Engellenen uygulamanın Tasarruf Modu izni de kalkar.</summary>
    public void SetBlocked(AppInfo app, bool blocked)
    {
        lock (_gate)
        {
            _data.Blocked.RemoveAll(a => a.Id == app.Id);
            if (blocked)
            {
                _data.Blocked.Add(app);
                _data.Allowed.RemoveAll(a => a.Id == app.Id);
            }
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
