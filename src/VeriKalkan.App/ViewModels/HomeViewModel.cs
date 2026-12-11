using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using VeriKalkan.Core.Storage;
using VeriKalkan.Core.Usage;

namespace VeriKalkan.App.ViewModels;

public sealed partial class HomeViewModel : ObservableObject
{
    private readonly AppsViewModel _apps;
    private readonly SettingsStore _settings;

    public HomeViewModel(AppsViewModel apps, SettingsStore settings)
    {
        _apps = apps;
        _settings = settings;
        _apps.PropertyChanged += OnAppsChanged;
        _settings.Changed += (_, _) => RefreshQuota();
        RefreshQuota();
    }

    // Aşama 2'de gerçek Tasarruf Modu servisine bağlanacak.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StatusText))]
    public partial bool IsProtectionOn { get; set; }

    public string StatusText => !IsProtectionOn
        ? Strings.SaverOffStatus
        : _apps.AllowedCount == 0
            ? Strings.SaverOnNoApps
            : string.Format(Strings.SaverOnStatusFormat, _apps.AllowedCount);

    // Aşama 3'te gerçek ağ bilgisiyle dolacak.
    [ObservableProperty]
    public partial string NetworkName { get; set; } = Strings.NotConnected;

    [ObservableProperty]
    public partial bool IsHotspot { get; set; }

    // Aşama 4'te gerçek veri sayacıyla dolacak.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TodayText))]
    public partial long TodayBytes { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MonthText))]
    public partial long MonthBytes { get; set; }

    public string TodayText => ByteFormatter.Format(TodayBytes);

    public string MonthText => ByteFormatter.Format(MonthBytes);

    [ObservableProperty]
    public partial bool HasQuota { get; set; }

    [ObservableProperty]
    public partial double QuotaPercent { get; set; }

    [ObservableProperty]
    public partial string QuotaText { get; set; } = string.Empty;

    partial void OnMonthBytesChanged(long value) => RefreshQuota();

    private void RefreshQuota()
    {
        var quotaGb = _settings.Current.MonthlyQuotaGb;
        HasQuota = quotaGb > 0;
        if (!HasQuota)
        {
            QuotaPercent = 0;
            QuotaText = Strings.NoQuota;
            return;
        }

        var quotaBytes = ByteFormatter.FromGigabytes(quotaGb);
        QuotaPercent = Math.Clamp(MonthBytes * 100.0 / quotaBytes, 0, 100);
        QuotaText = string.Format(Strings.QuotaFormat, ByteFormatter.Format(quotaBytes), Math.Round(QuotaPercent));
    }

    private void OnAppsChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(AppsViewModel.AllowedCount))
            OnPropertyChanged(nameof(StatusText));
    }
}
