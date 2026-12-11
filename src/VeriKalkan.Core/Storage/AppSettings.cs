namespace VeriKalkan.Core.Storage;

public enum ThemeChoice
{
    System,
    Light,
    Dark,
}

/// <summary>Kullanıcının ayarları (settings.json).</summary>
public sealed class AppSettings
{
    public ThemeChoice Theme { get; set; } = ThemeChoice.System;

    /// <summary>"Hotspot ağım" olarak işaretlenen Wi-Fi adları.</summary>
    public List<string> HotspotNetworks { get; set; } = [];

    /// <summary>"Hotspot gibi görünüyor" önerisine "Hayır" denen ağlar; bir daha sorulmaz.</summary>
    public List<string> IgnoredNetworks { get; set; } = [];

    /// <summary>Aylık kota (GB). 0 ise kota yok.</summary>
    public double MonthlyQuotaGb { get; set; }

    public bool StartWithWindows { get; set; }

    /// <summary>%80 kota uyarısının gösterildiği ay ("yyyy-MM"); ayda bir kez uyarılır.</summary>
    public string? QuotaWarnedMonth { get; set; }

    public bool WizardCompleted { get; set; }

    /// <summary>Tasarruf Modu açıkken Chrome ve Edge'e de veri tasarrufu ayarları uygulansın mı.</summary>
    public bool BrowserSaver { get; set; }

    public bool IsHotspot(string? network) =>
        network is not null && HotspotNetworks.Contains(network, StringComparer.OrdinalIgnoreCase);

    public AppSettings Clone() => new()
    {
        Theme = Theme,
        HotspotNetworks = [.. HotspotNetworks],
        IgnoredNetworks = [.. IgnoredNetworks],
        MonthlyQuotaGb = MonthlyQuotaGb,
        StartWithWindows = StartWithWindows,
        QuotaWarnedMonth = QuotaWarnedMonth,
        WizardCompleted = WizardCompleted,
        BrowserSaver = BrowserSaver,
    };
}
