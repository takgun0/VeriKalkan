using System.Globalization;
using VeriKalkan.Core.Storage;

namespace VeriKalkan.Core.History;

/// <summary>Bir hotspot'un bu ayki durumu.</summary>
public sealed record QuotaStatus(string Network, long Used, long Quota)
{
    public double Percent => Quota <= 0 ? 0 : Used * 100.0 / Quota;
}

/// <summary>Sınır uyarısı: %80'e gelindi ya da sınır aşıldı.</summary>
public sealed record QuotaAlert(string Network, long Used, long Quota, bool Reached);

/// <summary>
/// Her hotspot ağının kendi aylık sınırı vardır. Bu ay o ağda harcanan %80'e gelince ve sınıra
/// ulaşınca, her biri için ayda bir kez haber verir.
/// </summary>
public sealed class QuotaWatcher(NetworkUsageCounter counter, SettingsStore settings)
{
    public const double WarnAt = 0.8;

    /// <summary>Arka plan iş parçacığından gelebilir.</summary>
    public event EventHandler<QuotaAlert>? Warning;

    public void Start()
    {
        counter.Changed += (_, _) => Check(DateOnly.FromDateTime(DateTime.Now));
        settings.Changed += (_, _) => Check(DateOnly.FromDateTime(DateTime.Now));
    }

    public long UsedThisMonth(string network, DateOnly today)
    {
        var (from, to) = UsageDays.Range(UsagePeriod.Month, today);
        return counter.Total(network, from, to);
    }

    /// <summary>Sınırı olan hotspot'ların bu ayki durumu.</summary>
    public IReadOnlyList<QuotaStatus> Statuses(DateOnly today)
    {
        var s = settings.Current;
        return s.HotspotNetworks
            .Select(n => (Network: n, Gb: s.QuotaFor(n)))
            .Where(x => x.Gb > 0)
            .Select(x => new QuotaStatus(x.Network, UsedThisMonth(x.Network, today), QuotaBytes(x.Gb)))
            .ToList();
    }

    public QuotaStatus? StatusOf(string network, DateOnly today)
    {
        var gb = settings.Current.QuotaFor(network);
        return gb > 0 && settings.Current.IsHotspot(network)
            ? new QuotaStatus(network, UsedThisMonth(network, today), QuotaBytes(gb))
            : null;
    }

    public static long QuotaBytes(double gigabytes) => Usage.ByteFormatter.FromGigabytes(gigabytes);

    private readonly object _gate = new();

    internal void Check(DateOnly today)
    {
        var alerts = new List<QuotaAlert>();
        lock (_gate)
        {
            var month = today.ToString("yyyy-MM", CultureInfo.InvariantCulture);
            var warned = settings.Current.QuotaWarnings;
            var added = new List<string>();
            foreach (var st in Statuses(today))
            {
                var reached = st.Used >= st.Quota;
                if (!reached && st.Used < st.Quota * WarnAt)
                    continue;
                var key80 = Key(st.Network, month, 80);
                var key100 = Key(st.Network, month, 100);
                if (reached ? Has(warned, key100) : Has(warned, key80))
                    continue;
                // Sınır doğrudan aşıldıysa ayrıca %80 uyarısı gösterilmez.
                added.Add(key80);
                if (reached)
                    added.Add(key100);
                alerts.Add(new QuotaAlert(st.Network, st.Used, st.Quota, reached));
            }
            if (added.Count == 0)
                return;
            settings.Update(x =>
            {
                // Eski ayların kayıtları temizlenir.
                x.QuotaWarnings.RemoveAll(k => !k.Contains($"|{month}|", StringComparison.Ordinal));
                foreach (var k in added.Where(k => !Has(x.QuotaWarnings, k)))
                    x.QuotaWarnings.Add(k);
            });
        }
        foreach (var a in alerts)
            Warning?.Invoke(this, a);
    }

    private static string Key(string network, string month, int level) => $"{network}|{month}|{level}";

    private static bool Has(List<string> list, string key) => list.Contains(key, StringComparer.OrdinalIgnoreCase);
}
