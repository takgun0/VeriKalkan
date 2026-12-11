namespace VeriKalkan.Core.History;

public enum UsagePeriod
{
    Day,
    Week,
    Month,
}

/// <summary>Gün anahtarları ve dönem aralıkları.</summary>
public static class UsageDays
{
    /// <summary>Bu kadar günden eski kayıtlar silinir.</summary>
    public const int KeepDays = 90;

    public static string Key(DateOnly day) => day.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

    public static bool TryParse(string key, out DateOnly day) =>
        DateOnly.TryParseExact(key, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out day);

    /// <summary>Bugün; bu hafta (pazartesiden beri); bu ay (ayın 1'inden beri).</summary>
    public static (DateOnly From, DateOnly To) Range(UsagePeriod period, DateOnly today) => period switch
    {
        UsagePeriod.Day => (today, today),
        UsagePeriod.Week => (today.AddDays(-(((int)today.DayOfWeek + 6) % 7)), today),
        _ => (new DateOnly(today.Year, today.Month, 1), today),
    };

    public static DateOnly Oldest(DateOnly today) => today.AddDays(-KeepDays);
}
