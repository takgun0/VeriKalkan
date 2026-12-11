using System.Collections.ObjectModel;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using VeriKalkan.App.Services;
using VeriKalkan.Core.Apps;
using VeriKalkan.Core.Network;
using VeriKalkan.Core.Protection;
using VeriKalkan.Core.Storage;

namespace VeriKalkan.App.ViewModels;

/// <summary>Sihirbazdaki bir tarayıcı satırı.</summary>
public sealed partial class WizardAppItem(AppInfo app, ImageSource? icon) : ObservableObject
{
    public AppInfo App { get; } = app;

    public string Name => App.Name;

    public ImageSource? Icon { get; } = icon;

    public bool HasIcon => Icon is not null;

    [ObservableProperty]
    public partial bool IsSelected { get; set; } = true;
}

/// <summary>
/// İlk açılış: hoş geldin, "şu anki ağ hotspot mu?", tarayıcılar. Seçimler en sonda birlikte
/// uygulanır; böylece hotspot eklenince açılan Tasarruf Modu tarayıcıları kesmez.
/// </summary>
public sealed partial class WizardViewModel : ObservableObject
{
    private readonly SettingsStore _settings;
    private readonly AllowListStore _allowList;
    private readonly ProtectionManager _protection;
    private readonly HotspotAutomation _automation;
    private readonly AppCatalogService _catalog;
    private bool _browsersLoaded;

    public WizardViewModel(
        SettingsStore settings,
        AllowListStore allowList,
        ProtectionManager protection,
        HotspotAutomation automation,
        AppCatalogService catalog)
    {
        _settings = settings;
        _allowList = allowList;
        _protection = protection;
        _automation = automation;
        _catalog = catalog;
        IsOpen = !settings.Current.WizardCompleted;
    }

    /// <summary>Sihirbaz bitti; pencere normal görünümüne döner.</summary>
    public event EventHandler? Completed;

    [ObservableProperty]
    public partial bool IsOpen { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StepText), nameof(IsWelcome), nameof(IsHotspotStep), nameof(IsBrowsersStep))]
    public partial int Step { get; set; } = 1;

    public string StepText => string.Format(Strings.WizardStepFormat, Step);

    public bool IsWelcome => Step == 1;

    public bool IsHotspotStep => Step == 2;

    public bool IsBrowsersStep => Step == 3;

    [ObservableProperty]
    public partial string HotspotText { get; set; } = string.Empty;

    /// <summary>Bağlı ve adı okunabilen bir Wi-Fi var: Evet/Hayır sorulur, yoksa yalnızca Devam.</summary>
    [ObservableProperty]
    public partial bool CanAskHotspot { get; set; }

    private string? _hotspotToAdd;

    public ObservableCollection<WizardAppItem> Browsers { get; } = [];

    [ObservableProperty]
    public partial bool IsLoadingBrowsers { get; set; }

    [ObservableProperty]
    public partial bool HasNoBrowsers { get; set; }

    [RelayCommand]
    private void Start()
    {
        var network = _automation.Network;
        CanAskHotspot = network.Name is not null;
        HotspotText = network.Name is { } name
            ? string.Format(Strings.WizardHotspotTextFormat, name)
            : network.NameHidden ? Strings.WizardHotspotHidden : Strings.WizardHotspotNoNetwork;
        Step = 2;
    }

    [RelayCommand]
    private async Task AnswerHotspot(bool isHotspot)
    {
        _hotspotToAdd = isHotspot ? _automation.Network.Name : null;
        Step = 3;
        await LoadBrowsersAsync();
    }

    [RelayCommand]
    private void Back() => Step = Math.Max(1, Step - 1);

    private async Task LoadBrowsersAsync()
    {
        if (_browsersLoaded)
            return;
        _browsersLoaded = true;
        IsLoadingBrowsers = true;
        try
        {
            var apps = await _catalog.GetAsync();
            var browsers = apps.Where(Core.Apps.Browsers.IsBrowser)
                .GroupBy(a => a.Id)
                .Select(g => g.First())
                .OrderBy(a => a.Name, StringComparer.CurrentCulture)
                .ToList();
            var icons = await Task.Run(() => browsers.Select(IconLoader.Load).ToList());
            for (var i = 0; i < browsers.Count; i++)
                Browsers.Add(new WizardAppItem(browsers[i], icons[i]));
        }
        catch (Exception ex)
        {
            ErrorLog.Write(ex);
        }
        finally
        {
            IsLoadingBrowsers = false;
            HasNoBrowsers = Browsers.Count == 0;
        }
    }

    [RelayCommand]
    private async Task Finish()
    {
        foreach (var b in Browsers)
        {
            if (b.IsSelected)
                _allowList.SetAllowed(b.App, true);
        }

        var hotspot = _hotspotToAdd;
        _settings.Update(s =>
        {
            s.WizardCompleted = true;
            if (hotspot is not null && !s.IsHotspot(hotspot))
                s.HotspotNetworks.Add(hotspot);
        });

        IsOpen = false;
        Completed?.Invoke(this, EventArgs.Empty);
        try
        {
            if (_protection.IsOn)
                await _protection.SyncAsync();
        }
        catch (Exception ex)
        {
            ErrorLog.Write(ex);
        }
    }
}
