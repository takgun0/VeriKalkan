using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;
using VeriKalkan.App.Services;
using VeriKalkan.Core.Apps;
using VeriKalkan.Core.Protection;

namespace VeriKalkan.App.ViewModels;

public sealed partial class AppsViewModel : ObservableObject
{
    private readonly AllowListStore _allowList;
    private readonly ProtectionManager _protection;
    private readonly UserMessages _messages;
    private Task? _loading;
    private bool _refreshingFlags;
    private CancellationTokenSource? _syncDelay;

    public AppsViewModel(AllowListStore allowList, ProtectionManager protection, UserMessages messages)
    {
        _allowList = allowList;
        _protection = protection;
        _messages = messages;

        AppsView = CollectionViewSource.GetDefaultView(Apps);
        AppsView.Filter = Matches;
        ActiveApps.CollectionChanged += (_, _) => OnPropertyChanged(nameof(HasActiveApps));
        _allowList.Changed += (_, _) => Application.Current.Dispatcher.BeginInvoke(RefreshFlags);
    }

    public ObservableCollection<AppItemViewModel> Apps { get; } = [];

    public ICollectionView AppsView { get; }

    /// <summary>Şu an internete bağlı uygulamalar (Aşama 3'te dolacak).</summary>
    public ObservableCollection<AppItemViewModel> ActiveApps { get; } = [];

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

    /// <summary>Liste ilk kez gösterilirken bir kez taranır.</summary>
    public Task EnsureLoadedAsync() => _loading ??= LoadAsync();

    private async Task LoadAsync()
    {
        IsLoading = true;
        try
        {
            var allowed = _allowList.Allowed;
            var custom = _allowList.Custom;
            var items = await UserMessages.RunSta(() =>
            {
                var apps = AppCatalog.Scan().ToDictionary(a => a.Id, StringComparer.OrdinalIgnoreCase);
                // Kullanıcının eklediği ve izin verilmiş ama artık bulunamayan uygulamalar da görünsün.
                foreach (var app in custom.Concat(allowed))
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
        var existing = Apps.FirstOrDefault(a => string.Equals(a.App.Id, app.Id, StringComparison.OrdinalIgnoreCase));
        if (existing is not null)
        {
            existing.IsAllowed = true;
            return;
        }

        _allowList.AddCustom(app);
        var icon = await UserMessages.RunSta(() => IconLoader.Load(app));
        Add(app, icon).IsAllowed = true;
        SearchText = string.Empty;
    }

    private AppItemViewModel Add(AppInfo app, ImageSource? icon)
    {
        var item = new AppItemViewModel(app, icon, _allowList.IsAllowed(app.Id));
        item.PropertyChanged += OnItemChanged;
        Apps.Add(item);
        return item;
    }

    private void OnItemChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (_refreshingFlags || e.PropertyName != nameof(AppItemViewModel.IsAllowed) || sender is not AppItemViewModel item)
            return;

        _allowList.SetAllowed(item.App, item.IsAllowed);
        ScheduleSync();
    }

    /// <summary>Peş peşe yapılan değişiklikleri toplayıp güvenlik duvarına tek seferde uygular.</summary>
    private async void ScheduleSync()
    {
        _syncDelay?.Cancel();
        var cts = _syncDelay = new CancellationTokenSource();
        try
        {
            await Task.Delay(600, cts.Token);
            if (_protection.IsOn)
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

    /// <summary>İzin listesi başka yerden değişince (ör. sıfırlama) anahtarları günceller.</summary>
    private void RefreshFlags()
    {
        _refreshingFlags = true;
        try
        {
            foreach (var item in Apps)
                item.IsAllowed = _allowList.IsAllowed(item.App.Id);
        }
        finally
        {
            _refreshingFlags = false;
        }
    }

    private bool Matches(object obj) =>
        string.IsNullOrWhiteSpace(SearchText)
        || (obj is AppItemViewModel app && app.Name.Contains(SearchText.Trim(), StringComparison.CurrentCultureIgnoreCase));
}
