using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using VeriKalkan.App.Services;
using VeriKalkan.Core.Protection;
using VeriKalkan.Core.Storage;
using Wpf.Ui;
using Wpf.Ui.Controls;

namespace VeriKalkan.App.ViewModels;

public sealed record ThemeOption(ThemeChoice Value, string Label);

public sealed partial class SettingsViewModel : ObservableObject
{
    private readonly SettingsStore _settings;
    private readonly AppThemeService _theme;
    private readonly IContentDialogService _dialogs;
    private readonly ProtectionManager _protection;
    private readonly UserMessages _messages;
    private bool _loading;

    public SettingsViewModel(
        SettingsStore settings,
        AppThemeService theme,
        IContentDialogService dialogs,
        ProtectionManager protection,
        UserMessages messages)
    {
        _settings = settings;
        _theme = theme;
        _dialogs = dialogs;
        _protection = protection;
        _messages = messages;
        Load();
    }

    public IReadOnlyList<ThemeOption> ThemeOptions { get; } =
    [
        new(ThemeChoice.System, Strings.ThemeSystem),
        new(ThemeChoice.Light, Strings.ThemeLight),
        new(ThemeChoice.Dark, Strings.ThemeDark),
    ];

    public ObservableCollection<string> HotspotNetworks { get; } = [];

    public bool HasNoHotspots => HotspotNetworks.Count == 0;

    [ObservableProperty]
    public partial ThemeChoice SelectedTheme { get; set; }

    [ObservableProperty]
    public partial double? MonthlyQuotaGb { get; set; }

    [ObservableProperty]
    public partial bool StartWithWindows { get; set; }

    // Aşama 3'te şu anki ağa uygulanacak.
    [ObservableProperty]
    public partial bool IsMetered { get; set; }

    partial void OnSelectedThemeChanged(ThemeChoice value)
    {
        if (_loading)
            return;
        _settings.Update(s => s.Theme = value);
        _theme.Apply(value);
    }

    partial void OnMonthlyQuotaGbChanged(double? value)
    {
        if (_loading)
            return;
        var quota = Math.Max(0, value ?? 0);
        _settings.Update(s => s.MonthlyQuotaGb = quota);
    }

    partial void OnStartWithWindowsChanged(bool value)
    {
        if (_loading)
            return;
        // Görev Zamanlayıcı kaydı Aşama 3'te eklenecek.
        _settings.Update(s => s.StartWithWindows = value);
    }

    [RelayCommand]
    private void AddCurrentNetwork()
    {
        // Aşama 3'te bağlı Wi-Fi adı okunacak.
    }

    [RelayCommand]
    private void RemoveNetwork(string name)
    {
        _settings.Update(s => s.HotspotNetworks.RemoveAll(n => n == name));
        HotspotNetworks.Remove(name);
        OnPropertyChanged(nameof(HasNoHotspots));
    }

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
        _settings.Reset();
        Load();
        _theme.Apply(SelectedTheme);

        await _dialogs.ShowAsync(
            new ContentDialog { Title = Strings.ResetDoneTitle, Content = Strings.ResetDoneText, CloseButtonText = Strings.Ok },
            CancellationToken.None);
    }

    private void Load()
    {
        _loading = true;
        try
        {
            var s = _settings.Current;
            SelectedTheme = s.Theme;
            MonthlyQuotaGb = s.MonthlyQuotaGb;
            StartWithWindows = s.StartWithWindows;
            HotspotNetworks.Clear();
            foreach (var n in s.HotspotNetworks)
                HotspotNetworks.Add(n);
            OnPropertyChanged(nameof(HasNoHotspots));
        }
        finally
        {
            _loading = false;
        }
    }
}
