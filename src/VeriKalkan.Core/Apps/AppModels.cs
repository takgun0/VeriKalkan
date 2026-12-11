namespace VeriKalkan.Core.Apps;

public enum AppKind
{
    Desktop,
    Store,

    /// <summary>Windows hizmetleri (ör. Windows Update); svchost.exe + hizmet adıyla eşleşir.</summary>
    Service,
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

    /// <summary>Hizmet türündeki uygulamanın Windows hizmet adları.</summary>
    public IReadOnlyList<string>? ServiceNames { get; init; }

    /// <summary>Kullanıcı .exe seçerek mi ekledi?</summary>
    public bool UserAdded { get; init; }

    public static string DesktopId(string exePath) => "exe:" + Path.GetFullPath(exePath).ToLowerInvariant();

    public static string StoreId(string familyName) => "pkg:" + familyName.ToLowerInvariant();

    /// <summary>Windows Update'in indirme yapan hizmetleri.</summary>
    public static AppInfo WindowsUpdate { get; } = new()
    {
        Id = "svc:windowsupdate",
        Name = "Windows Update",
        Kind = AppKind.Service,
        ServiceNames = ["wuauserv", "DoSvc", "BITS", "UsoSvc"],
    };
}
