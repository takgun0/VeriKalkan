using VeriKalkan.Core.Apps;

namespace VeriKalkan.App.Services;

/// <summary>
/// Uygulama kataloğunu açılışta arka planda bir kez tarar ve süreç eşleştirmesi için
/// <see cref="AppDirectory"/>'yi doldurur.
/// </summary>
public sealed class AppCatalogService(AllowListStore allowList, AppDirectory directory)
{
    private Task<IReadOnlyList<AppInfo>>? _scan;

    public Task<IReadOnlyList<AppInfo>> GetAsync() => _scan ??= ScanAsync();

    /// <summary>Kullanıcı yeni bir uygulama ekleyince eşleştirme listesini günceller.</summary>
    public async Task RefreshDirectoryAsync() => directory.Update(Merge(await GetAsync()));

    private async Task<IReadOnlyList<AppInfo>> ScanAsync()
    {
        var apps = await UserMessages.RunSta(AppCatalog.Scan);
        directory.Update(Merge(apps));
        return apps;
    }

    private IEnumerable<AppInfo> Merge(IReadOnlyList<AppInfo> scanned) =>
        scanned.Concat(allowList.Custom).Concat(allowList.Allowed).Concat(allowList.Blocked)
            .DistinctBy(a => a.Id, StringComparer.OrdinalIgnoreCase);
}
