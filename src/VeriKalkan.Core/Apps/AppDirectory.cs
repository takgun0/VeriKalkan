namespace VeriKalkan.Core.Apps;

/// <summary>
/// Bilinen uygulamalar (katalog + kullanıcının ekledikleri). Çalışan bir süreci listedeki
/// uygulamaya bağlamak için kullanılır: steamwebhelper.exe → "Steam".
/// </summary>
public sealed class AppDirectory
{
    private readonly object _gate = new();
    private Dictionary<string, AppInfo> _byExe = new(StringComparer.OrdinalIgnoreCase);
    private Dictionary<string, AppInfo> _byPackage = new(StringComparer.OrdinalIgnoreCase);
    private List<(string Root, AppInfo App)> _byRoot = [];

    /// <summary>Liste güncellenince tetiklenir.</summary>
    public event EventHandler? Changed;

    public void Update(IEnumerable<AppInfo> apps)
    {
        var byExe = new Dictionary<string, AppInfo>(StringComparer.OrdinalIgnoreCase);
        var byPackage = new Dictionary<string, AppInfo>(StringComparer.OrdinalIgnoreCase);
        var byRoot = new List<(string, AppInfo)>();

        foreach (var app in apps)
        {
            if (app.PackageFamilyName is not null)
                byPackage.TryAdd(app.PackageFamilyName, app);
            if (app.ExePath is null)
                continue;
            byExe.TryAdd(app.ExePath, app);
            if (InstallFolder.RootOf(app.ExePath) is { } root)
                byRoot.Add((root.TrimEnd('\\') + "\\", app));
        }

        lock (_gate)
        {
            _byExe = byExe;
            _byPackage = byPackage;
            // En uzun (en özel) klasör önce eşleşsin.
            _byRoot = byRoot.OrderByDescending(r => r.Item1.Length).ToList();
        }
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public AppInfo? FindByExe(string exePath)
    {
        lock (_gate)
        {
            if (_byExe.TryGetValue(exePath, out var app))
                return app;
            foreach (var (root, candidate) in _byRoot)
            {
                if (exePath.StartsWith(root, StringComparison.OrdinalIgnoreCase))
                    return candidate;
            }
            return null;
        }
    }

    public AppInfo? FindByPackage(string familyName)
    {
        lock (_gate)
            return _byPackage.GetValueOrDefault(familyName);
    }
}
