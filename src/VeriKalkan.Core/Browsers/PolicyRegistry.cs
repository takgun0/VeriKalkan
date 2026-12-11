using Microsoft.Win32;

namespace VeriKalkan.Core.Browsers;

/// <summary>Tarayıcı politikalarının durduğu kayıt defteri (HKLM). Testte sahte olanı kullanılır.</summary>
public interface IPolicyRegistry
{
    bool KeyExists(string key);

    /// <summary>Değer yoksa null; DWORD değilse <see cref="PolicyValue.Other"/>.</summary>
    PolicyValue Get(string key, string name);

    void SetDword(string key, string name, int value);

    void Delete(string key, string name);

    /// <summary>Anahtar boşsa (değer ve alt anahtar yoksa) siler.</summary>
    void DeleteKeyIfEmpty(string key);
}

public readonly record struct PolicyValue(bool Exists, int? Dword)
{
    public static readonly PolicyValue Missing = new(false, null);
    public static readonly PolicyValue Other = new(true, null);

    public static PolicyValue Of(int value) => new(true, value);
}

/// <summary>Gerçek kayıt defteri; 64 bit görünümü kullanır (tarayıcılar orayı okur).</summary>
public sealed class WindowsPolicyRegistry : IPolicyRegistry
{
    private static RegistryKey Root() => RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);

    public bool KeyExists(string key)
    {
        using var root = Root();
        using var k = root.OpenSubKey(key);
        return k is not null;
    }

    public PolicyValue Get(string key, string name)
    {
        using var root = Root();
        using var k = root.OpenSubKey(key);
        if (k?.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames) is not { } value)
            return PolicyValue.Missing;
        return k.GetValueKind(name) == RegistryValueKind.DWord ? PolicyValue.Of((int)value) : PolicyValue.Other;
    }

    public void SetDword(string key, string name, int value)
    {
        using var root = Root();
        using var k = root.CreateSubKey(key, writable: true);
        k.SetValue(name, value, RegistryValueKind.DWord);
    }

    public void Delete(string key, string name)
    {
        using var root = Root();
        using var k = root.OpenSubKey(key, writable: true);
        k?.DeleteValue(name, throwOnMissingValue: false);
    }

    public void DeleteKeyIfEmpty(string key)
    {
        using var root = Root();
        using (var k = root.OpenSubKey(key))
        {
            if (k is null || k.ValueCount > 0 || k.SubKeyCount > 0)
                return;
        }
        root.DeleteSubKey(key, throwOnMissingSubKey: false);
    }
}

/// <summary>Bellekte çalışan kayıt defteri (Debug ve testler).</summary>
public sealed class FakePolicyRegistry : IPolicyRegistry
{
    private readonly Dictionary<string, Dictionary<string, PolicyValue>> _keys = new(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyDictionary<string, Dictionary<string, PolicyValue>> Keys => _keys;

    public bool KeyExists(string key) => _keys.ContainsKey(key);

    public PolicyValue Get(string key, string name) =>
        _keys.TryGetValue(key, out var k) && k.TryGetValue(name, out var v) ? v : PolicyValue.Missing;

    public void SetDword(string key, string name, int value) => Put(key, name, PolicyValue.Of(value));

    /// <summary>Testler için: DWORD olmayan bir değer koyar.</summary>
    public void SetOther(string key, string name) => Put(key, name, PolicyValue.Other);

    public void Delete(string key, string name)
    {
        if (_keys.TryGetValue(key, out var k))
            k.Remove(name);
    }

    public void DeleteKeyIfEmpty(string key)
    {
        var hasChildren = _keys.Keys.Any(k => k.StartsWith(key + "\\", StringComparison.OrdinalIgnoreCase));
        if (_keys.TryGetValue(key, out var values) && values.Count == 0 && !hasChildren)
            _keys.Remove(key);
    }

    private void Put(string key, string name, PolicyValue value)
    {
        // Gerçek kayıt defteri gibi üst anahtarları da oluştur.
        var parts = key.Split('\\');
        for (var i = 1; i <= parts.Length; i++)
        {
            var path = string.Join('\\', parts[..i]);
            if (!_keys.ContainsKey(path))
                _keys[path] = new Dictionary<string, PolicyValue>(StringComparer.OrdinalIgnoreCase);
        }
        _keys[key][name] = value;
    }
}
