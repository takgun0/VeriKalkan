namespace VeriKalkan.Core.Apps;

public enum AppKind
{
    Desktop,
    Store,
}

/// <summary>Listede görünen bir uygulama.</summary>
public sealed record AppInfo
{
    /// <summary>"exe:c:\...\app.exe" ya da "pkg:PaketAilesiAdı".</summary>
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required AppKind Kind { get; init; }

    /// <summary>Masaüstü uygulamasının çalıştırılabilir dosyası.</summary>
    public string? ExePath { get; init; }

    /// <summary>Store uygulamasının paket ailesi adı.</summary>
    public string? PackageFamilyName { get; init; }

    /// <summary>Store uygulamasının logosu (varsa).</summary>
    public string? LogoPath { get; init; }

    /// <summary>Kullanıcı .exe seçerek mi ekledi?</summary>
    public bool UserAdded { get; init; }

    public static string DesktopId(string exePath) => "exe:" + Path.GetFullPath(exePath).ToLowerInvariant();

    public static string StoreId(string familyName) => "pkg:" + familyName.ToLowerInvariant();
}
