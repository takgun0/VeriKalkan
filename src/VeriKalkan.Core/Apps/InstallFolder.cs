using System.Text.RegularExpressions;

namespace VeriKalkan.Core.Apps;

/// <summary>
/// Bir uygulamanın kurulum klasörünü ve içindeki yardımcı programları bulur.
/// Örnek: Steam'in mağaza sayfası steamwebhelper.exe ile, Discord ise sürüm
/// numaralı bir klasördeki Discord.exe ile internete çıkar. Sadece ana .exe'ye izin
/// vermek bu uygulamaları bozar; bu yüzden kurulum klasöründeki .exe'lerin hepsine izin verilir.
/// </summary>
public static partial class InstallFolder
{
    public const int MaxDepth = 4;
    public const int MaxExecutables = 60;

    /// <summary>İçine girilmeyecek içerik klasörleri (ör. Steam oyunları).</summary>
    private static readonly HashSet<string> SkippedFolders = new(StringComparer.OrdinalIgnoreCase)
    {
        "steamapps", "workshop", "packages", "temp", "tmp", "logs", "cache",
    };

    [GeneratedRegex(@"^(app-)?\d+(\.\d+)+$", RegexOptions.IgnoreCase)]
    private static partial Regex VersionFolder();

    /// <summary>
    /// Kurulum klasörü. Klasör çok genel bir yer ise (Program Files, Masaüstü vb.) null döner;
    /// bu durumda yalnızca .exe'nin kendisine izin verilmelidir.
    /// </summary>
    public static string? RootOf(string exePath)
    {
        var dir = Path.GetDirectoryName(Path.GetFullPath(exePath));
        if (dir is null)
            return null;

        // "...\Discord\app-1.0.9" ya da "...\Application\120.0.1" → bir üst klasör.
        var name = Path.GetFileName(dir);
        if (VersionFolder().IsMatch(name) || name.Equals("bin", StringComparison.OrdinalIgnoreCase))
            dir = Path.GetDirectoryName(dir) ?? dir;

        return IsTooBroad(dir) ? null : dir;
    }

    /// <summary>Kurulum klasöründeki .exe dosyaları (ana .exe her zaman dahil).</summary>
    public static IReadOnlyList<string> ExecutablesFor(string exePath)
    {
        var full = Path.GetFullPath(exePath);
        var result = new List<string> { full };
        var root = RootOf(full);
        if (root is null || !Directory.Exists(root))
            return result;

        Collect(root, 0, result);
        return result.Distinct(StringComparer.OrdinalIgnoreCase).Take(MaxExecutables).ToList();
    }

    public static IReadOnlyList<string> ExecutablesIn(string folder)
    {
        var result = new List<string>();
        if (Directory.Exists(folder))
            Collect(folder, 0, result);
        return result.Take(MaxExecutables).ToList();
    }

    private static void Collect(string dir, int depth, List<string> result)
    {
        if (result.Count >= MaxExecutables * 2)
            return;
        try
        {
            result.AddRange(Directory.EnumerateFiles(dir, "*.exe"));
            if (depth >= MaxDepth)
                return;
            foreach (var sub in Directory.EnumerateDirectories(dir))
            {
                if (!SkippedFolders.Contains(Path.GetFileName(sub)))
                    Collect(sub, depth + 1, result);
            }
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
        {
        }
    }

    private static bool IsTooBroad(string dir)
    {
        var d = Path.TrimEndingDirectorySeparator(dir);
        if (Path.GetPathRoot(d)?.TrimEnd('\\') == d.TrimEnd('\\'))
            return true;

        string[] broad =
        [
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
            Environment.GetFolderPath(Environment.SpecialFolder.Windows),
            Environment.GetFolderPath(Environment.SpecialFolder.System),
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            Environment.GetFolderPath(Environment.SpecialFolder.Desktop),
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs"),
            Path.GetTempPath(),
        ];
        return broad.Any(b => !string.IsNullOrEmpty(b)
            && string.Equals(Path.TrimEndingDirectorySeparator(b), d, StringComparison.OrdinalIgnoreCase));
    }
}
