using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using VeriKalkan.App.Services;
using VeriKalkan.Core.Apps;
using VeriKalkan.Core.Network;
using VeriKalkan.Core.Protection;
using VeriKalkan.Core.Storage;
using VeriKalkan.Core.Usage;

namespace VeriKalkan.App.ViewModels;

public sealed partial class HomeViewModel : ObservableObject
{
    private readonly ProtectionManager _protection;
    private readonly AllowListStore _allowList;
    private readonly SettingsStore _settings;
    private readonly UserMessages _messages;
    private readonly HotspotAutomation _automation;
    private bool _syncingFromManager;

    public HomeViewModel(
        ProtectionManager protection,
        AllowListStore allowList,
        SettingsStore settings,
        UserMessages messages,
        HotspotAutomation automation)
    {
        _protection = protection;
        _allowList = allowList;
        _settings = settings;
        _messages = messages;
        _automation = automation;
        _automation.StateChanged += (_, _) => OnUi(RefreshNetwork);

        _protection.Changed += (_, _) => OnUi(SyncFromManager);
        _allowList.Changed += (_, _) => OnUi(() => OnPropertyChanged(nameof(StatusText)));
        _settings.Changed += (_, _) => OnUi(RefreshQuota);

        SyncFromManager();
        RefreshQuota();
        RefreshNetwork();
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StatusText))]
    public partial bool IsProtectionOn { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StatusText))]
    [NotifyPropertyChangedFor(nameof(CanToggle))]
    public partial bool IsBusy { get; set; }

    public bool CanToggle => !IsBusy;

    public string StatusText
    {
        get
        {
            if (IsBusy)
                return IsProtectionOn ? Strings.SaverTurningOn : Strings.SaverTurningOff;
            if (!IsProtectionOn)
                return Strings.SaverOffStatus;
            var count = _allowList.AllowedCount;
            return count == 0 ? Strings.SaverOnNoApps : string.Format(Strings.SaverOnStatusFormat, count);
        }
    }

    partial void OnIsProtectionOnChanged(bool value)
    {
        if (!_syncingFromManager)
            _ = ApplyAsync(value);
    }

    private async Task ApplyAsync(bool turnOn)
    {
        IsBusy = true;
        try
        {
            if (turnOn)
                await _protection.EnableAsync();
            else
                await _protection.DisableAsync();
        }
        catch (Exception ex)
        {
            await _messages.ShowErrorAsync(ex);
        }
        finally
        {
            IsBusy = false;
            SyncFromManager();
        }
    }

    private void SyncFromManager()
    {
        if (IsBusy)
            return;
        _syncingFromManager = true;
        try
        {
            IsProtectionOn = _protection.IsOn;
        }
        finally
        {
            _syncingFromManager = false;
        }
        OnPropertyChanged(nameof(StatusText));
    }

    [ObservableProperty]
    public partial string NetworkName { get; set; } = Strings.NotConnected;

    [ObservableProperty]
    public partial bool IsHotspot { get; set; }

    /// <summary>Wi-Fi'ye bağlı ama ad okunamıyor: konum izni bağlantısı gösterilir.</summary>
    [ObservableProperty]
    public partial bool IsNameHidden { get; set; }

    public void RefreshNetwork()
    {
        var network = _automation.Network;
        IsNameHidden = network.NameHidden;
        NetworkName = network.Name ?? (network.NameHidden ? Strings.NetworkNameHidden : Strings.NotConnected);
        IsHotspot = _settings.Current.IsHotspot(network.Name);
    }

    [RelayCommand]
    private static Task OpenLocationSettings() => EventNotifier.OpenUri(EventNotifier.LocationSettingsUri);

    // Aşama 5'te gerçek veri sayacıyla dolacak.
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

    private static void OnUi(Action action) => Application.Current?.Dispatcher.BeginInvoke(action);
}
