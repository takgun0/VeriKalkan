using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;
using VeriKalkan.App.Services;
using VeriKalkan.Core.Apps;
using VeriKalkan.Core.Protection;
using VeriKalkan.Core.Usage;

namespace VeriKalkan.App.ViewModels;

public sealed partial class AppsViewModel : ObservableObject
{
    private readonly AllowListStore _allowList;
    private readonly ProtectionManager _protection;
    private readonly UserMessages _messages;
    private readonly AppCatalogService _catalog;
    private readonly IProcessResolver _resolver;
    private readonly Dictionary<string, ImageSource?> _liveIcons = [];
    private readonly LiveUsageMonitor _monitor;
    private volatile bool _visible;
    private Task? _loading;
    private bool _refreshingFlags;
    private CancellationTokenSource? _syncDelay;

    public AppsViewModel(
        AllowListStore allowList,
        ProtectionManager protection,
        UserMessages messages,
        AppCatalogService catalog,
        LiveUsageMonitor monitor,
        IProcessResolver resolver)
    {
        _allowList = allowList;
        _protection = protection;
        _messages = messages;
        _catalog = catalog;
        _resolver = resolver;

        AppsView = CollectionViewSource.GetDefaultView(Apps);
        AppsView.Filter = Matches;
        ActiveApps.CollectionChanged += (_, _) => OnPropertyChanged(nameof(HasActiveApps));

        _allowList.Changed += (_, _) => OnUi(RefreshFlags);
        _protection.Changed += (_, _) => OnUi(RefreshFlags);
        _monitor = monitor;
        monitor.Updated += (_, list) =>
        {
            if (_visible)
                OnUi(() => ApplyLive(list));
        };
    }

    /// <summary>Sayfa görünmezken (başka sayfa ya da tepside) canlı liste yenilenmez.</summary>
    public void SetVisible(bool visible)
    {
        _visible = visible;
        if (visible)
            ApplyLive(_monitor.Current);
    }

    public ObservableCollection<AppItemViewModel> Apps { get; } = [];

    public ICollectionView AppsView { get; }

    /// <summary>Şu an internete bağlı (ya da bağlanmaya çalışan) uygulamalar.</summary>
    public ObservableCollection<LiveAppViewModel> ActiveApps { get; } = [];

    public bool HasActiveApps => ActiveApps.Count > 0;

    public bool HasNoResults => !IsLoading && AppsView.IsEmpty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNoResults))]
    public partial bool IsLoading { get; set; }

    [ObservableProperty]
    public partial string SearchText { get; set; } = string.Empty;

    partial void OnSearchTextChanged(string value)
    {
        AppsView.Refresh();
        OnPropertyChanged(nameof(HasNoResults));
    }

    // ---- Tüm uygulamalar ----

    /// <summary>Liste ilk kez gösterilirken bir kez doldurulur.</summary>
    public Task EnsureLoadedAsync() => _loading ??= LoadAsync();

    private async Task LoadAsync()
    {
        IsLoading = true;
        try
        {
            var scanned = await _catalog.GetAsync();
            var extra = _allowList.Custom.Concat(_allowList.Allowed).Concat(_allowList.Blocked).ToList();
            var items = await UserMessages.RunSta(() =>
            {
                var apps = scanned.ToDictionary(a => a.Id, StringComparer.OrdinalIgnoreCase);
                // Kullanıcının eklediği ya da izin/engel verdiği ama artık bulunamayan uygulamalar da görünsün.
                foreach (var app in extra)
                    apps.TryAdd(app.Id, app);
                return apps.Values.Select(a => (App: a, Icon: IconLoader.Load(a))).ToList();
            });

            Apps.Clear();
            foreach (var (app, icon) in items)
                Add(app, icon);
            AppsView.SortDescriptions.Clear();
            AppsView.SortDescriptions.Add(new SortDescription(nameof(AppItemViewModel.Name), ListSortDirection.Ascending));
        }
        catch (Exception ex)
        {
            await _messages.ShowErrorAsync(ex);
        }
        finally
        {
            IsLoading = false;
        }
    }

    [RelayCommand]
    private async Task AddApp()
    {
        var dialog = new OpenFileDialog
        {
            Title = Strings.AddAppDialogTitle,
            Filter = Strings.AddAppFilter,
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
        };
        if (dialog.ShowDialog() != true)
            return;

        var app = AppCatalog.FromExe(dialog.FileName);
        var existing = Find(app.Id);
        if (existing is not null)
        {
            existing.IsAllowed = true;
            return;
        }

        _allowList.AddCustom(app);
        var icon = await UserMessages.RunSta(() => IconLoader.Load(app));
        Add(app, icon).IsAllowed = true;
        SearchText = string.Empty;
        await _catalog.RefreshDirectoryAsync();
    }

    private AppItemViewModel Add(AppInfo app, ImageSource? icon)
    {
        var item = new AppItemViewModel(app, icon, _allowList.IsAllowed(app.Id))
        {
            IsAlwaysBlocked = _allowList.IsBlocked(app.Id),
        };
        item.PropertyChanged += OnItemChanged;
        Apps.Add(item);
        return item;
    }

    private AppItemViewModel? Find(string id) =>
        Apps.FirstOrDefault(a => string.Equals(a.App.Id, id, StringComparison.OrdinalIgnoreCase));

    private void OnItemChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (_refreshingFlags || e.PropertyName != nameof(AppItemViewModel.IsAllowed) || sender is not AppItemViewModel item)
            return;

        _allowList.SetAllowed(item.App, item.IsAllowed);
        ScheduleSync();
    }

    // ---- Şu an internet kullananlar ----

    private void ApplyLive(IReadOnlyList<LiveAppUsage> list)
    {
        var keys = list.Select(u => u.Key).ToHashSet();
        for (var i = ActiveApps.Count - 1; i >= 0; i--)
        {
            if (!keys.Contains(ActiveApps[i].Key))
            {
                ActiveApps[i].PropertyChanged -= OnLiveChanged;
                ActiveApps.RemoveAt(i);
            }
        }

        _refreshingFlags = true;
        try
        {
            for (var index = 0; index < list.Count; index++)
            {
                var usage = list[index];
                var current = ActiveApps.FirstOrDefault(a => a.Key == usage.Key);
                if (current is null)
                {
                    current = new LiveAppViewModel(usage, LiveIcon(usage));
                    current.PropertyChanged += OnLiveChanged;
                    ActiveApps.Insert(index, current);
                }
                else
                {
                    current.Update(usage);
                    var from = ActiveApps.IndexOf(current);
                    if (from != index)
                        ActiveApps.Move(from, index);
                }
                current.IsBlocked = IsBlocked(current.App);
            }
        }
        finally
        {
            _refreshingFlags = false;
        }
    }

    private ImageSource? LiveIcon(LiveAppUsage usage)
    {
        if (!_liveIcons.TryGetValue(usage.Key, out var icon))
            _liveIcons[usage.Key] = icon = usage.App is null ? null : IconLoader.Load(usage.App);
        return icon;
    }

    /// <summary>
    /// Mod açıkken "engelli" = izin listesinde değil; kapalıyken = her zaman engelle listesinde.
    /// </summary>
    private bool IsBlocked(AppInfo? app)
    {
        if (app is null)
            return false;
        return _protection.IsOn ? !_allowList.IsAllowed(app.Id) : _allowList.IsBlocked(app.Id);
    }

    private void OnLiveChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (_refreshingFlags || e.PropertyName != nameof(LiveAppViewModel.IsBlocked) || sender is not LiveAppViewModel { App: { } app } item)
            return;

        if (_protection.IsOn)
            _allowList.SetAllowed(app, !item.IsBlocked);
        else
            _allowList.SetBlocked(app, item.IsBlocked);
        ScheduleSync();
    }

    [RelayCommand]
    private async Task CloseApp(LiveAppViewModel item)
    {
        var confirmed = await _messages.ConfirmAsync(
            string.Format(Strings.CloseConfirmTitleFormat, item.Name),
            Strings.CloseConfirmText,
            Strings.Close);
        if (!confirmed)
            return;

        var failed = await Task.Run(() => ProcessCloser.Close(item.Key, _resolver));
        if (failed > 0)
            await _messages.ShowAsync(Strings.ErrorTitle, string.Format(Strings.CloseFailedFormat, item.Name));
    }

    // ---- Ortak ----

    /// <summary>Peş peşe yapılan değişiklikleri toplayıp güvenlik duvarına tek seferde uygular.</summary>
    private async void ScheduleSync()
    {
        _syncDelay?.Cancel();
        var cts = _syncDelay = new CancellationTokenSource();
        try
        {
            await Task.Delay(600, cts.Token);
            await _protection.SyncAsync();
        }
        catch (TaskCanceledException)
        {
        }
        catch (Exception ex)
        {
            await _messages.ShowErrorAsync(ex);
        }
    }

    /// <summary>İzin/engel listesi ya da mod değişince anahtarları günceller.</summary>
    private void RefreshFlags()
    {
        _refreshingFlags = true;
        try
        {
            foreach (var item in Apps)
            {
                item.IsAllowed = _allowList.IsAllowed(item.App.Id);
                item.IsAlwaysBlocked = _allowList.IsBlocked(item.App.Id);
            }
            foreach (var live in ActiveApps)
                live.IsBlocked = IsBlocked(live.App);
        }
        finally
        {
            _refreshingFlags = false;
        }

        // Canlı listeden izin/engel verilen ama tüm uygulamalar listesinde olmayanları ekle.
        if (_loading is { IsCompleted: true })
        {
            foreach (var app in _allowList.Allowed.Concat(_allowList.Blocked))
            {
                if (Find(app.Id) is null)
                    Add(app, _liveIcons.GetValueOrDefault(app.Id) ?? IconLoader.Load(app));
            }
        }
    }

    private bool Matches(object obj) =>
        string.IsNullOrWhiteSpace(SearchText)
        || (obj is AppItemViewModel app && app.Name.Contains(SearchText.Trim(), StringComparison.CurrentCultureIgnoreCase));

    private static void OnUi(Action action) => Application.Current?.Dispatcher.BeginInvoke(action);
}
