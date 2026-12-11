using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;
using VeriKalkan.Core.Apps.Interop;
using Windows.ApplicationModel;
using Windows.Management.Deployment;

namespace VeriKalkan.Core.Apps;

/// <summary>
/// Bilgisayardaki uygulamaları bulur: Başlat menüsü kısayolları, Store paketleri
/// ve penceresi açık çalışan uygulamalar. Kısayolları okumak için STA iş parçacığında çağrılmalıdır.
/// </summary>
public static partial class AppCatalog
{
    public const string WebViewName = "Uygulama içi web görünümü (WebView2)";

    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    /// <summary>Uygulama olmayan kısayolları ayıklamak için.</summary>
    private static readonly string[] JunkWords =
    [
        "uninstall", "kaldır", "remove", "readme", "help", "yardım", "manual", "documentation",
        "website", "web site", "release notes", "license", "lisans", "setup", "install", "faq", "support",
    ];

    [GeneratedRegex(@"--processStart(?:AndWait)?\s+""?([^""\s]+\.exe)", RegexOptions.IgnoreCase)]
    private static partial Regex SquirrelProcessStart();

    public static IReadOnlyList<AppInfo> Scan()
    {
        var apps = new Dictionary<string, AppInfo>(StringComparer.OrdinalIgnoreCase);
        void AddAll(IEnumerable<AppInfo> source)
        {
            foreach (var app in source)
                apps.TryAdd(app.Id, app);
        }

        AddAll(StartMenuApps());
        AddAll(StoreApps());
        AddAll(RunningApps());
        if (WebView2() is { } webView)
            apps.TryAdd(webView.Id, webView);
        apps.TryAdd(AppInfo.WindowsUpdate.Id, AppInfo.WindowsUpdate);

        return apps.Values
            .GroupBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase)
            .Select(g => g.First())
            .OrderBy(a => a.Name, StringComparer.Create(Turkish, ignoreCase: true))
            .ToList();
    }

    /// <summary>Kullanıcının seçtiği .exe için uygulama bilgisi.</summary>
    public static AppInfo FromExe(string exePath) => new()
    {
        Id = AppInfo.DesktopId(exePath),
        Name = FriendlyName(exePath),
        Kind = AppKind.Desktop,
        ExePath = Path.GetFullPath(exePath),
        UserAdded = true,
    };

    public static string FriendlyName(string exePath)
    {
        try
        {
            var info = FileVersionInfo.GetVersionInfo(exePath);
            var name = string.IsNullOrWhiteSpace(info.FileDescription) ? info.ProductName : info.FileDescription;
            if (!string.IsNullOrWhiteSpace(name))
                return name.Trim();
        }
        catch (FileNotFoundException)
        {
        }
        return Path.GetFileNameWithoutExtension(exePath);
    }

    private static IEnumerable<AppInfo> StartMenuApps()
    {
        string[] roots =
        [
            Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms),
            Environment.GetFolderPath(Environment.SpecialFolder.Programs),
        ];

        foreach (var root in roots.Where(Directory.Exists))
        {
            IEnumerable<string> links;
            try
            {
                links = Directory.EnumerateFiles(root, "*.lnk", SearchOption.AllDirectories).ToList();
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
            {
                continue;
            }

            foreach (var lnk in links)
            {
                var name = Path.GetFileNameWithoutExtension(lnk);
                if (IsJunk(name))
                    continue;

                var (target, args) = ShellLink.Read(lnk);
                var exe = ResolveTarget(target, args);
                if (exe is null || IsJunk(Path.GetFileNameWithoutExtension(exe)) || IsSystemPath(exe))
                    continue;

                yield return new AppInfo { Id = AppInfo.DesktopId(exe), Name = name, Kind = AppKind.Desktop, ExePath = exe };
            }
        }
    }

    /// <summary>
    /// Kısayol hedefinden gerçek .exe'yi bulur. Discord, Slack gibi uygulamalar
    /// "Update.exe --processStart Discord.exe" ile açılır; gerçek .exe sürüm klasöründedir.
    /// </summary>
    internal static string? ResolveTarget(string? target, string? args)
    {
        if (string.IsNullOrWhiteSpace(target) || !target.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) || !File.Exists(target))
            return null;

        if (Path.GetFileName(target).Equals("Update.exe", StringComparison.OrdinalIgnoreCase) && args is not null)
        {
            var match = SquirrelProcessStart().Match(args);
            var dir = Path.GetDirectoryName(target);
            if (match.Success && dir is not null)
            {
                var real = Directory.EnumerateDirectories(dir, "app-*")
                    .OrderByDescending(d => d, StringComparer.OrdinalIgnoreCase)
                    .Select(d => Path.Combine(d, match.Groups[1].Value))
                    .FirstOrDefault(File.Exists);
                if (real is not null)
                    return real;
            }
        }
        return target;
    }

    private static IEnumerable<AppInfo> StoreApps()
    {
        IEnumerable<Package> packages;
        try
        {
            packages = new PackageManager().FindPackagesForUser(string.Empty).ToList();
        }
        catch (Exception)
        {
            yield break;
        }

        foreach (var package in packages)
        {
            AppInfo? app = null;
            try
            {
                if (package.IsFramework || package.IsResourcePackage || package.IsBundle
                    || package.SignatureKind == PackageSignatureKind.System)
                    continue;

                var entries = package.GetAppListEntries();
                if (entries.Count == 0)
                    continue;

                var name = entries[0].DisplayInfo?.DisplayName;
                if (string.IsNullOrWhiteSpace(name))
                    name = package.DisplayName;
                if (string.IsNullOrWhiteSpace(name) || name.StartsWith("ms-resource:", StringComparison.OrdinalIgnoreCase))
                    continue;

                var family = package.Id.FamilyName;
                app = new AppInfo
                {
                    Id = AppInfo.StoreId(family),
                    Name = name.Trim(),
                    Kind = AppKind.Store,
                    PackageFamilyName = family,
                    LogoPath = ResolveLogo(package.Logo?.LocalPath),
                };
            }
            catch (Exception)
            {
                // Bozuk ya da yarım kurulmuş paketleri atla.
            }

            if (app is not null)
                yield return app;
        }
    }

    private static IEnumerable<AppInfo> RunningApps()
    {
        var self = Environment.ProcessId;
        foreach (var process in Process.GetProcesses())
        {
            using (process)
            {
                if (process.Id == self)
                    continue;
                IntPtr window;
                try
                {
                    window = process.MainWindowHandle;
                }
                catch (InvalidOperationException)
                {
                    continue;
                }
                if (window == IntPtr.Zero)
                    continue;

                var path = ProcessPaths.TryGet(process.Id);
                if (path is null || IsSystemPath(path) || path.Contains(@"\WindowsApps\", StringComparison.OrdinalIgnoreCase))
                    continue;

                yield return new AppInfo
                {
                    Id = AppInfo.DesktopId(path),
                    Name = FriendlyName(path),
                    Kind = AppKind.Desktop,
                    ExePath = path,
                };
            }
        }
    }

    private static AppInfo? WebView2()
    {
        var root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), @"Microsoft\EdgeWebView\Application");
        if (!Directory.Exists(root))
            return null;
        var exe = Directory.EnumerateDirectories(root)
            .OrderByDescending(d => d, StringComparer.OrdinalIgnoreCase)
            .Select(d => Path.Combine(d, "msedgewebview2.exe"))
            .FirstOrDefault(File.Exists);
        return exe is null
            ? null
            : new AppInfo { Id = AppInfo.DesktopId(exe), Name = WebViewName, Kind = AppKind.Desktop, ExePath = exe };
    }

    /// <summary>Paket logoları çoğu zaman "Logo.scale-100.png" gibi ölçek ekiyle durur.</summary>
    private static string? ResolveLogo(string? logo)
    {
        if (logo is null)
            return null;
        if (File.Exists(logo))
            return logo;

        var dir = Path.GetDirectoryName(logo);
        var stem = Path.GetFileNameWithoutExtension(logo);
        if (dir is null || !Directory.Exists(dir))
            return null;

        var candidates = Directory.EnumerateFiles(dir, stem + ".*" + Path.GetExtension(logo)).ToList();
        return candidates.FirstOrDefault(c => c.Contains("scale-100", StringComparison.OrdinalIgnoreCase))
            ?? candidates.FirstOrDefault(c => c.Contains("targetsize-32", StringComparison.OrdinalIgnoreCase))
            ?? candidates.FirstOrDefault();
    }

    private static bool IsJunk(string name) =>
        JunkWords.Any(w => name.Contains(w, StringComparison.CurrentCultureIgnoreCase));

    private static bool IsSystemPath(string path) =>
        path.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.Windows), StringComparison.OrdinalIgnoreCase);
}
