namespace VeriKalkan.Core.Apps;

/// <summary>İlk açılış sihirbazında varsayılan olarak izinli seçilen tarayıcılar.</summary>
public static class Browsers
{
    private static readonly HashSet<string> Exes = new(StringComparer.OrdinalIgnoreCase)
    {
        "chrome.exe", "msedge.exe", "firefox.exe", "brave.exe", "vivaldi.exe",
        "opera.exe", "waterfox.exe", "librewolf.exe", "zen.exe", "floorp.exe",
    };

    public static bool IsBrowser(AppInfo app)
    {
        if (app.Kind != AppKind.Desktop || app.ExePath is not { } path)
            return false;
        var file = Path.GetFileName(path);
        if (Exes.Contains(file))
            return true;

        // Opera ve Yandex kısayolları genel adlı bir başlatıcıyı gösterir.
        return (file.Equals("launcher.exe", StringComparison.OrdinalIgnoreCase) && path.Contains("Opera", StringComparison.OrdinalIgnoreCase))
            || (file.Equals("browser.exe", StringComparison.OrdinalIgnoreCase) && path.Contains("Yandex", StringComparison.OrdinalIgnoreCase));
    }
}
