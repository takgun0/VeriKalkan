using VeriKalkan.Core.Apps;
using VeriKalkan.Core.Protection;
using VeriKalkan.Core.Usage;

namespace VeriKalkan.App.Services;

/// <summary>Bildirimlerden de kullanılan "Engelle" ve "Kapat" işlemleri.</summary>
public sealed class AppActions(AllowListStore allowList, ProtectionManager protection, IProcessResolver resolver)
{
    /// <summary>Mod açıkken izni kaldırır, kapalıyken kalıcı olarak engeller.</summary>
    public async Task BlockAsync(AppInfo app)
    {
        if (protection.IsOn)
            allowList.SetAllowed(app, false);
        else
            allowList.SetBlocked(app, true);
        await protection.SyncAsync();
    }

    /// <returns>Kapatılamayan süreç sayısı.</returns>
    public Task<int> CloseAsync(string key) => Task.Run(() => ProcessCloser.Close(key, resolver));
}
