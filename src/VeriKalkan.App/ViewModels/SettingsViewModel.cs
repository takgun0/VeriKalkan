using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.Windows;
using VeriKalkan.App.Services;
using VeriKalkan.Core.Network;
using VeriKalkan.Core.Protection;
using VeriKalkan.Core.Startup;
using VeriKalkan.Core.Storage;
using Wpf.Ui;
using Wpf.Ui.Controls;

namespace VeriKalkan.App.ViewModels;

public sealed record ThemeOption(ThemeChoice Value, string Label);

/// <summary>Ayarlar'daki hotspot satırı: ağın adı ve aylık sınırı.</summary>
public sealed partial class HotspotItem : ObservableObject
{
    private readonly Action<HotspotItem> _quotaChanged;
    internal bool Loading;

    public HotspotItem(string name, double quotaGb, Action<HotspotItem> quotaChanged)
    {
        Name = name;
        _quotaChanged = quotaChanged;
        Loading = true;
        QuotaGb = quotaGb;
        Loading = false;
    }

    public string Name { get; }

    public string QuotaLabel => $"{Name} · {Strings.NetworkQuota}";

    [ObservableProperty]
    public partial double? QuotaGb { get; set; }

    partial void OnQuotaGbChanged(double? value)
    {
        if (!Loading)
            _quotaChanged(this);
    }
}

public sealed partial class SettingsViewModel : ObservableObject
{
    private readonly SettingsStore _settings;
    private readonly AppThemeService _theme;
    private readonly IContentDialogService _dialogs;
    private readonly ProtectionManager _protection;
    private readonly UserMessages _messages;
    private readonly HotspotAutomation _automation;
    private readonly IMeteredSetting _metered;
    private readonly IStartupTask _startup;
    private readonly INetworkMonitor _network;
    private bool _loading;

    public SettingsViewModel(
        SettingsStore settings,
        AppThemeService theme,
        IContentDialogService dialogs,
        ProtectionManager protection,
        UserMessages messages,
        HotspotAutomation automation,
        IMeteredSetting metered,
        IStartupTask startup,
        INetworkMonitor network)
    {
        _network = network;
        _settings = settings;
        _theme = theme;
        _dialogs = dialogs;
        _protection = protection;
        _messages = messages;
        _automation = automation;
        _metered = metered;
        _startup = startup;
        Load();
        // Hotspot listesi bildirimden de değişebilir; ağ değişince ölçülü bilgisi yenilenir.
        _settings.Changed += (_, _) => OnUi(LoadHotspots);
        _automation.StateChanged += (_, _) => OnUi(RefreshNetwork);
    }

    public IReadOnlyList<ThemeOption> ThemeOptions { get; } =
    [
        new(ThemeChoice.System, Strings.ThemeSystem),
        new(ThemeChoice.Light, Strings.ThemeLight),
        new(ThemeChoice.Dark, Strings.ThemeDark),
    ];

    public ObservableCollection<HotspotItem> HotspotNetworks { get; } = [];

    public bool HasNoHotspots => HotspotNetworks.Count == 0;

    [ObservableProperty]
    public partial ThemeChoice SelectedTheme { get; set; }

    [ObservableProperty]
    public partial bool StartWithWindows { get; set; }

    [ObservableProperty]
    public partial bool BrowserSaver { get; set; }

    // Uygulama ve geri alma App tarafında yapılır (ayar değişince); burada yalnızca kaydedilir.
    partial void OnBrowserSaverChanged(bool value)
    {
        if (!_loading)
            _settings.Update(s => s.BrowserSaver = value);
    }

    /// <summary>Şu anki Wi-Fi ağı Windows'ta ölçülü mü.</summary>
    [ObservableProperty]
    public partial bool IsMetered { get; set; }

    [ObservableProperty]
    public partial bool HasNetwork { get; set; }

    [ObservableProperty]
    public partial string MeteredHint { get; set; } = Strings.MeteredConnectionHint;

    private void RefreshNetwork()
    {
        var name = _automation.Network.Name;
        var wasLoading = _loading;
        _loading = true;
        try
        {
            HasNetwork = name is not null;
            IsMetered = _automation.Network.IsMetered;
            MeteredHint = name is null ? Strings.NotOnWifi : $"{name} · {Strings.MeteredConnectionHint}";
        }
        finally
        {
            _loading = wasLoading;
        }
    }

    partial void OnIsMeteredChanged(bool value)
    {
        if (_loading || _automation.Network.Name is not { } name)
            return;
        _ = SetMeteredAsync(name, value);
    }

    private async Task SetMeteredAsync(string name, bool value)
    {
        bool ok;
        try
        {
            ok = await _metered.SetAsync(name, value);
        }
        catch (Exception ex)
        {
            ErrorLog.Write(ex);
            ok = false;
        }
        if (!ok)
        {
            RefreshNetwork();
            await _messages.ShowAsync(Strings.ErrorTitle, Strings.MeteredFailed);
        }
    }

    partial void OnSelectedThemeChanged(ThemeChoice value)
    {
        if (_loading)
            return;
        _settings.Update(s => s.Theme = value);
        _theme.Apply(value);
    }

    private void OnQuotaChanged(HotspotItem item)
    {
        var quota = Math.Max(0, item.QuotaGb ?? 0);
        _settings.Update(s => s.SetQuota(item.Name, quota));
    }

    partial void OnStartWithWindowsChanged(bool value)
    {
        if (_loading)
            return;
        _ = ApplyStartupAsync(value);
    }

    private async Task ApplyStartupAsync(bool value)
    {
        try
        {
            await Task.Run(() =>
            {
                if (value)
                    _startup.Enable(Environment.ProcessPath!);
                else
                    _startup.Disable();
            });
            _settings.Update(s => s.StartWithWindows = value);
        }
        catch (Exception ex)
        {
            ErrorLog.Write(ex);
            _loading = true;
            StartWithWindows = !value;
            _loading = false;
            await _messages.ShowAsync(Strings.ErrorTitle, Strings.StartupFailed);
        }
    }

    [RelayCommand]
    private async Task AddCurrentNetwork()
    {
        var network = _automation.Network;
        if (network.Name is not { } name)
        {
            await _messages.ShowAsync(
                network.NameHidden ? Strings.NetworkNameHiddenTitle : Strings.AddCurrentNetwork,
                network.NameHidden ? Strings.NetworkNameHiddenText : Strings.NotOnWifi);
            return;
        }
        _settings.Update(s =>
        {
            if (!s.IsHotspot(name))
                s.HotspotNetworks.Add(name);
            s.IgnoredNetworks.RemoveAll(n => string.Equals(n, name, StringComparison.OrdinalIgnoreCase));
        });
    }

    /// <summary>Bağlı olmadığın bir ağı (kayıtlı Wi-Fi'lardan ya da adını yazarak) hotspot olarak ekler.</summary>
    [RelayCommand]
    private async Task AddOtherNetworkAsync()
    {
        var current = _settings.Current;
        var names = _network.KnownWifiNames().Where(n => !current.IsHotspot(n)).ToList();
        var box = new System.Windows.Controls.ComboBox
        {
            IsEditable = true,
            ItemsSource = names,
            MinWidth = 340,
            Margin = new Thickness(0, 12, 0, 0),
        };
        System.Windows.Automation.AutomationProperties.SetName(box, Strings.AddOtherNetworkName);
        var dialog = new ContentDialog
        {
            Title = Strings.AddOtherNetworkTitle,
            Content = new System.Windows.Controls.StackPanel
            {
                Children =
                {
                    new System.Windows.Controls.TextBlock { Text = Strings.AddOtherNetworkText, TextWrapping = TextWrapping.Wrap },
                    box,
                },
            },
            PrimaryButtonText = Strings.Add,
            CloseButtonText = Strings.Cancel,
            DefaultButton = ContentDialogButton.Primary,
        };
        box.Loaded += (_, _) => box.Focus();

        if (await _dialogs.ShowAsync(dialog, CancellationToken.None) != ContentDialogResult.Primary)
            return;
        var name = box.Text?.Trim();
        if (string.IsNullOrEmpty(name))
            return;
        _settings.Update(s =>
        {
            if (!s.IsHotspot(name))
                s.HotspotNetworks.Add(name);
            s.IgnoredNetworks.RemoveAll(n => string.Equals(n, name, StringComparison.OrdinalIgnoreCase));
        });
    }

    [RelayCommand]
    private void RemoveNetwork(HotspotItem item) =>
        _settings.Update(s => s.RemoveHotspot(item.Name));

    /// <summary>
    /// Ad listesi değişmediyse satırlar yeniden oluşturulmaz (sınır yazılırken kutu odağını kaybetmesin);
    /// yalnızca sınırlar tazelenir.
    /// </summary>
    private void LoadHotspots()
    {
        var s = _settings.Current;
        if (s.HotspotNetworks.SequenceEqual(HotspotNetworks.Select(h => h.Name)))
        {
            foreach (var item in HotspotNetworks)
            {
                var quota = s.QuotaFor(item.Name);
                if (Math.Abs((item.QuotaGb ?? 0) - quota) > 0.0001)
                {
                    item.Loading = true;
                    item.QuotaGb = quota;
                    item.Loading = false;
                }
            }
            return;
        }
        HotspotNetworks.Clear();
        foreach (var n in s.HotspotNetworks)
            HotspotNetworks.Add(new HotspotItem(n, s.QuotaFor(n), OnQuotaChanged));
        OnPropertyChanged(nameof(HasNoHotspots));
    }

    private static void OnUi(Action action) => Application.Current?.Dispatcher.BeginInvoke(action);

    [RelayCommand]
    private async Task ResetAllAsync()
    {
        var confirm = new ContentDialog
        {
            Title = Strings.ResetConfirmTitle,
            Content = Strings.ResetConfirmText,
            PrimaryButtonText = Strings.ResetConfirmYes,
            PrimaryButtonAppearance = ControlAppearance.Danger,
            CloseButtonText = Strings.Cancel,
            DefaultButton = ContentDialogButton.Close,
        };

        if (await _dialogs.ShowAsync(confirm, CancellationToken.None) != ContentDialogResult.Primary)
            return;

        try
        {
            // Tasarruf Modu'nu kapatır, tüm VeriKalkan kurallarını siler, Windows ayarlarını geri yükler
            // ve izin listesini temizler.
            await _protection.ResetAsync();
        }
        catch (Exception ex)
        {
            await _messages.ShowErrorAsync(ex);
            return;
        }

        IconLoader.ClearCache();
        try
        {
            await Task.Run(_startup.Disable);
        }
        catch (Exception ex)
        {
            ErrorLog.Write(ex);
        }
        _settings.Reset();
        Load();
        _theme.Apply(SelectedTheme);

        await _dialogs.ShowAsync(
            new ContentDialog { Title = Strings.ResetDoneTitle, Content = Strings.ResetDoneText, CloseButtonText = Strings.Ok },
            CancellationToken.None);
    }

    /// <summary>Gerçek durum Görev Zamanlayıcı'dadır (kullanıcı görevi elle silmiş olabilir).</summary>
    private bool StartupEnabled()
    {
        try
        {
            return _startup.IsEnabled();
        }
        catch (Exception)
        {
            return _settings.Current.StartWithWindows;
        }
    }

    private void Load()
    {
        _loading = true;
        try
        {
            var s = _settings.Current;
            SelectedTheme = s.Theme;
            StartWithWindows = StartupEnabled();
            BrowserSaver = s.BrowserSaver;
            LoadHotspots();
            RefreshNetwork();
        }
        finally
        {
            _loading = false;
        }
    }
}
