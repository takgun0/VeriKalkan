namespace VeriKalkan.Core.Storage;

/// <summary>Ayarları bellekte tutar, değişince diske yazar ve haber verir.</summary>
public sealed class SettingsStore
{
    private const string FileName = "settings";
    private readonly JsonStore _store;
    private AppSettings _current;

    public SettingsStore(JsonStore store)
    {
        _store = store;
        _current = store.Load<AppSettings>(FileName);
    }

    public event EventHandler? Changed;

    /// <summary>Ayarların bir kopyası. Değiştirmek için <see cref="Update"/> kullan.</summary>
    public AppSettings Current => _current.Clone();

    public void Update(Action<AppSettings> change)
    {
        var next = _current.Clone();
        change(next);
        _store.Save(FileName, next);
        _current = next;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Reset()
    {
        _store.Delete(FileName);
        _current = new AppSettings();
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
