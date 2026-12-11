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

    /// <summary>Aylık kota (GB). 0 ise kota yok.</summary>
    public double MonthlyQuotaGb { get; set; }

    public bool StartWithWindows { get; set; }

    public bool WizardCompleted { get; set; }

    public AppSettings Clone() => new()
    {
        Theme = Theme,
        HotspotNetworks = [.. HotspotNetworks],
        MonthlyQuotaGb = MonthlyQuotaGb,
        StartWithWindows = StartWithWindows,
        WizardCompleted = WizardCompleted,
    };
}
