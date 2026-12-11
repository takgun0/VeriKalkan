using VeriKalkan.Core.Apps;

namespace VeriKalkan.Tests;

public class InstallFolderTests
{
    private static string Touch(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, string.Empty);
        return path;
    }

    [Fact]
    public void Surum_klasorundeki_exe_icin_bir_ust_klasor_kullanilir()
    {
        using var dir = new TempDirectory();
        var exe = Touch(Path.Combine(dir.Path, "Discord", "app-1.0.9", "Discord.exe"));

        Assert.Equal(Path.Combine(dir.Path, "Discord"), InstallFolder.RootOf(exe));
    }

    [Fact]
    public void Yardimci_programlar_dahil_edilir_oyun_klasorleri_haric_tutulur()
    {
        using var dir = new TempDirectory();
        var steam = Touch(Path.Combine(dir.Path, "Steam", "steam.exe"));
        Touch(Path.Combine(dir.Path, "Steam", "bin", "cef", "steamwebhelper.exe"));
        Touch(Path.Combine(dir.Path, "Steam", "steamapps", "common", "Oyun", "oyun.exe"));

        var exes = InstallFolder.ExecutablesFor(steam).Select(Path.GetFileName).ToList();

        Assert.Contains("steam.exe", exes);
        Assert.Contains("steamwebhelper.exe", exes);
        Assert.DoesNotContain("oyun.exe", exes);
    }

    [Fact]
    public void Genel_klasordeki_exe_icin_sadece_kendisine_izin_verilir()
    {
        var desktopExe = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Desktop), "kurulum.exe");

        Assert.Null(InstallFolder.RootOf(desktopExe));
        Assert.Equal([Path.GetFullPath(desktopExe)], InstallFolder.ExecutablesFor(desktopExe));
    }

    [Fact]
    public void Squirrel_kisayolu_gercek_exeye_cozulur()
    {
        using var dir = new TempDirectory();
        var update = Touch(Path.Combine(dir.Path, "Slack", "Update.exe"));
        Touch(Path.Combine(dir.Path, "Slack", "app-4.0.0", "slack.exe"));
        var newest = Touch(Path.Combine(dir.Path, "Slack", "app-4.1.0", "slack.exe"));

        Assert.Equal(newest, AppCatalog.ResolveTarget(update, "--processStart \"slack.exe\""));
    }
}
