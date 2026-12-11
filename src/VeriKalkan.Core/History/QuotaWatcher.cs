using VeriKalkan.Core.Storage;

namespace VeriKalkan.Core.History;

/// <summary>
/// Aylık kota hotspot ağlarında bu ay harcanan veriye uygulanır. %80'e gelince ayda bir kez haber verir.
/// </summary>
public sealed class QuotaWatcher(NetworkUsageCounter counter, SettingsStore settings)
{
    public const double WarnAt = 0.8;

    /// <summary>Kotanın %80'i geçildi: (harcanan, kota). Arka plan iş parçacığından gelir.</summary>
    public event EventHandler<(long Used, long Quota)>? Warning;

    public void Start()
    {
        counter.Changed += (_, _) => Check(DateOnly.FromDateTime(DateTime.Now));
        settings.Changed += (_, _) => Check(DateOnly.FromDateTime(DateTime.Now));
    }

    /// <summary>Hotspot ağlarında bu ay harcanan.</summary>
    public long UsedThisMonth(DateOnly today)
    {
        var (from, to) = UsageDays.Range(UsagePeriod.Month, today);
        return settings.Current.HotspotNetworks.Sum(n => counter.Total(n, from, to));
    }

    public static long QuotaBytes(double gigabytes) => Usage.ByteFormatter.FromGigabytes(gigabytes);

    internal void Check(DateOnly today)
    {
        var s = settings.Current;
        if (s.MonthlyQuotaGb <= 0)
            return;
        var month = today.ToString("yyyy-MM", System.Globalization.CultureInfo.InvariantCulture);
        if (s.QuotaWarnedMonth == month)
            return;
        var quota = QuotaBytes(s.MonthlyQuotaGb);
        var used = UsedThisMonth(today);
        if (used < quota * WarnAt)
            return;
        settings.Update(x => x.QuotaWarnedMonth = month);
        Warning?.Invoke(this, (used, quota));
    }
}
