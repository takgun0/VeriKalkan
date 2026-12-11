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

    /// <summary>Her hotspot ağının aylık sınırı (GB). Listede yoksa ya da 0 ise sınır yok.</summary>
    public Dictionary<string, double> HotspotQuotasGb { get; set; } = [];

    /// <summary>
    /// Eski sürümdeki tek, ortak kota (GB). Yalnızca taşıma için okunur: <see cref="SettingsStore"/>
    /// açılışta bunu her hotspot'a ayrı sınır olarak aktarır ve sıfırlar.
    /// </summary>
    public double MonthlyQuotaGb { get; set; }

    public bool StartWithWindows { get; set; }

    /// <summary>Gösterilen sınır uyarıları: "ağ|yyyy-MM|80" ya da "ağ|yyyy-MM|100". Her biri ayda bir kez.</summary>
    public List<string> QuotaWarnings { get; set; } = [];

    public bool WizardCompleted { get; set; }

    /// <summary>Tasarruf Modu açıkken Chrome ve Edge'e de veri tasarrufu ayarları uygulansın mı.</summary>
    public bool BrowserSaver { get; set; }

    public bool IsHotspot(string? network) =>
        network is not null && HotspotNetworks.Contains(network, StringComparer.OrdinalIgnoreCase);

    /// <summary>Ağın aylık sınırı (GB); yoksa 0. Büyük/küçük harf fark etmez.</summary>
    public double QuotaFor(string network) =>
        HotspotQuotasGb.FirstOrDefault(q => string.Equals(q.Key, network, StringComparison.OrdinalIgnoreCase)).Value;

    public void SetQuota(string network, double gigabytes)
    {
        foreach (var key in HotspotQuotasGb.Keys.Where(k => string.Equals(k, network, StringComparison.OrdinalIgnoreCase)).ToList())
            HotspotQuotasGb.Remove(key);
        if (gigabytes > 0)
            HotspotQuotasGb[network] = gigabytes;
    }

    /// <summary>Hotspot listesinden çıkarır; sınırı da silinir.</summary>
    public void RemoveHotspot(string network)
    {
        HotspotNetworks.RemoveAll(n => string.Equals(n, network, StringComparison.OrdinalIgnoreCase));
        SetQuota(network, 0);
    }

    public AppSettings Clone() => new()
    {
        Theme = Theme,
        HotspotNetworks = [.. HotspotNetworks],
        IgnoredNetworks = [.. IgnoredNetworks],
        HotspotQuotasGb = new(HotspotQuotasGb),
        MonthlyQuotaGb = MonthlyQuotaGb,
        StartWithWindows = StartWithWindows,
        QuotaWarnings = [.. QuotaWarnings],
        WizardCompleted = WizardCompleted,
        BrowserSaver = BrowserSaver,
    };
}
