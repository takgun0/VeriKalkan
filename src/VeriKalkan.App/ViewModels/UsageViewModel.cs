using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using VeriKalkan.App.Services;
using VeriKalkan.Core.History;
using VeriKalkan.Core.Storage;
using VeriKalkan.Core.Usage;

namespace VeriKalkan.App.ViewModels;

public sealed partial class PeriodOption(UsagePeriod value, string label) : ObservableObject
{
    public UsagePeriod Value { get; } = value;

    public string Label { get; } = label;

    [ObservableProperty]
    public partial bool IsSelected { get; set; }
}

/// <summary>Kullanım sayfasında bir ağ satırı.</summary>
public sealed partial class NetworkUsageItem : ObservableObject
{
    public required string Name { get; init; }

    public bool IsHotspot { get; init; }

    public long Bytes { get; init; }

    /// <summary>Bu ay görünümünde, sınırı olan hotspot için sınır (bayt); yoksa 0.</summary>
    public long LimitBytes { get; init; }

    public string BytesText => LimitBytes > 0
        ? $"{ByteFormatter.Format(Bytes)} / {ByteFormatter.Format(LimitBytes)}"
        : ByteFormatter.Format(Bytes);

    /// <summary>En çok harcayana göre oran (0–100).</summary>
    public double Percent { get; init; }

    public ObservableCollection<AppUsageItem> Apps { get; } = [];

    [ObservableProperty]
    public partial bool IsExpanded { get; set; }

    [ObservableProperty]
    public partial bool HasNoApps { get; set; }
}

/// <summary>"Bu ağda en çok harcayan uygulamalar" satırı.</summary>
public sealed class AppUsageItem
{
    public required string Name { get; init; }

    public ImageSource? Icon { get; init; }

    public bool HasIcon => Icon is not null;

    public required string BytesText { get; init; }

    public double Percent { get; init; }
}

public sealed partial class UsageViewModel : ObservableObject
{
    private const int TopAppCount = 8;

    private readonly NetworkUsageCounter _counter;
    private readonly AppUsageHistory _history;
    private readonly SettingsStore _settings;
    private readonly Dictionary<string, ImageSource?> _icons = [];
    private bool _refreshQueued;
    private volatile bool _visible;

    public UsageViewModel(NetworkUsageCounter counter, AppUsageHistory history, SettingsStore settings)
    {
        _counter = counter;
        _history = history;
        _settings = settings;
        _counter.Changed += (_, _) => QueueRefresh();
        _history.Changed += (_, _) => QueueRefresh();
        _settings.Changed += (_, _) => QueueRefresh();
        Periods[0].IsSelected = true;
    }

    /// <summary>Sayfa görünmezken (başka sayfa ya da tepside) liste yenilenmez.</summary>
    public void SetVisible(bool visible)
    {
        _visible = visible;
        if (visible)
            Refresh();
    }

    public IReadOnlyList<PeriodOption> Periods { get; } =
    [
        new(UsagePeriod.Day, Strings.PeriodDay),
        new(UsagePeriod.Week, Strings.PeriodWeek),
        new(UsagePeriod.Month, Strings.PeriodMonth),
    ];

    [ObservableProperty]
    public partial UsagePeriod SelectedPeriod { get; set; } = UsagePeriod.Day;

    public ObservableCollection<NetworkUsageItem> Networks { get; } = [];

    [ObservableProperty]
    public partial bool IsEmpty { get; set; }

    partial void OnSelectedPeriodChanged(UsagePeriod value)
    {
        foreach (var p in Periods)
            p.IsSelected = p.Value == value;
        Refresh();
    }

    [RelayCommand]
    private void SelectPeriod(UsagePeriod period) => SelectedPeriod = period;

    [RelayCommand]
    private void ToggleNetwork(NetworkUsageItem item)
    {
        item.IsExpanded = !item.IsExpanded;
        if (item.IsExpanded)
            LoadApps(item);
    }

    /// <summary>Sayaçlar sık değişir: peş peşe gelen değişiklikler tek yenilemede toplanır.</summary>
    private void QueueRefresh()
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is null || _refreshQueued || !_visible)
            return;
        _refreshQueued = true;
        dispatcher.BeginInvoke(() =>
        {
            _refreshQueued = false;
            Refresh();
        }, System.Windows.Threading.DispatcherPriority.Background);
    }

    private void Refresh()
    {
        var (from, to) = UsageDays.Range(SelectedPeriod, DateOnly.FromDateTime(DateTime.Now));
        var settings = _settings.Current;
        var expanded = Networks.Where(n => n.IsExpanded).Select(n => n.Name).ToHashSet();
        var rows = _counter.ByNetwork(from, to);
        var max = rows.Count > 0 ? rows[0].Bytes : 1;

        Networks.Clear();
        foreach (var (name, bytes) in rows)
        {
            var item = new NetworkUsageItem
            {
                Name = name,
                IsHotspot = settings.IsHotspot(name),
                Bytes = bytes,
                LimitBytes = SelectedPeriod == UsagePeriod.Month && settings.IsHotspot(name) && settings.QuotaFor(name) > 0
                    ? QuotaWatcher.QuotaBytes(settings.QuotaFor(name))
                    : 0,
                Percent = Math.Max(2, bytes * 100.0 / max),
                IsExpanded = expanded.Contains(name),
            };
            if (item.IsExpanded)
                LoadApps(item, from, to);
            Networks.Add(item);
        }
        IsEmpty = Networks.Count == 0;
    }

    private void LoadApps(NetworkUsageItem item)
    {
        var (from, to) = UsageDays.Range(SelectedPeriod, DateOnly.FromDateTime(DateTime.Now));
        LoadApps(item, from, to);
    }

    private void LoadApps(NetworkUsageItem item, DateOnly from, DateOnly to)
    {
        var apps = _history.TopApps(item.Name, from, to).Take(TopAppCount).ToList();
        var max = apps.Count > 0 ? apps[0].Bytes : 1;
        item.Apps.Clear();
        foreach (var a in apps)
        {
            item.Apps.Add(new AppUsageItem
            {
                Name = a.Name,
                Icon = IconFor(a),
                BytesText = ByteFormatter.Format(a.Bytes),
                Percent = Math.Max(2, a.Bytes * 100.0 / max),
            });
        }
        item.HasNoApps = item.Apps.Count == 0;
    }

    private ImageSource? IconFor(AppTotal a)
    {
        if (!_icons.TryGetValue(a.Key, out var icon))
            _icons[a.Key] = icon = a.App is null ? null : IconLoader.Load(a.App);
        return icon;
    }
}
