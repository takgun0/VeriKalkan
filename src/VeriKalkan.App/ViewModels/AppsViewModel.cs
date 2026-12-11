using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.IO;
using System.Windows.Data;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;

namespace VeriKalkan.App.ViewModels;

public sealed partial class AppsViewModel : ObservableObject
{
    public AppsViewModel()
    {
        // Aşama 1: Görünümü denemek için örnek liste. Aşama 2'de gerçek uygulama listesiyle değişecek.
        AddRange(
        [
            new("Google Chrome", Strings.DesktopApp, isAllowed: true),
            new("Microsoft Edge", Strings.DesktopApp, isAllowed: true),
            new("WhatsApp", Strings.StoreApp, isAllowed: true),
            new("OneDrive", Strings.DesktopApp, isAllowed: false),
            new("Steam", Strings.DesktopApp, isAllowed: false),
            new("Spotify", Strings.StoreApp, isAllowed: false),
        ]);

        AppsView = CollectionViewSource.GetDefaultView(Apps);
        AppsView.Filter = Matches;
        AppsView.SortDescriptions.Add(new SortDescription(nameof(AppItemViewModel.Name), ListSortDirection.Ascending));
        Apps.CollectionChanged += OnAppsChanged;
        ActiveApps.CollectionChanged += (_, _) => OnPropertyChanged(nameof(HasActiveApps));
    }

    public ObservableCollection<AppItemViewModel> Apps { get; } = [];

    public ICollectionView AppsView { get; }

    /// <summary>Şu an internete bağlı uygulamalar (Aşama 2'de dolacak).</summary>
    public ObservableCollection<AppItemViewModel> ActiveApps { get; } = [];

    public bool HasActiveApps => ActiveApps.Count > 0;

    public int AllowedCount => Apps.Count(a => a.IsAllowed);

    public bool HasNoResults => AppsView.IsEmpty;

    [ObservableProperty]
    public partial string SearchText { get; set; } = string.Empty;

    partial void OnSearchTextChanged(string value)
    {
        AppsView.Refresh();
        OnPropertyChanged(nameof(HasNoResults));
    }

    [RelayCommand]
    private void AddApp()
    {
        var dialog = new OpenFileDialog
        {
            Title = Strings.AddAppDialogTitle,
            Filter = Strings.AddAppFilter,
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
        };
        if (dialog.ShowDialog() != true)
            return;

        var name = Path.GetFileNameWithoutExtension(dialog.FileName);
        var existing = Apps.FirstOrDefault(a => string.Equals(a.Name, name, StringComparison.OrdinalIgnoreCase));
        if (existing is not null)
        {
            existing.IsAllowed = true;
            return;
        }

        Apps.Add(new AppItemViewModel(name, Strings.DesktopApp, isAllowed: true));
    }

    private void AddRange(IEnumerable<AppItemViewModel> items)
    {
        foreach (var item in items)
        {
            item.PropertyChanged += OnItemChanged;
            Apps.Add(item);
        }
    }

    private void OnAppsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        foreach (AppItemViewModel item in e.NewItems ?? Array.Empty<AppItemViewModel>())
            item.PropertyChanged += OnItemChanged;
        OnPropertyChanged(nameof(AllowedCount));
        OnPropertyChanged(nameof(HasNoResults));
    }

    private void OnItemChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(AppItemViewModel.IsAllowed))
            OnPropertyChanged(nameof(AllowedCount));
    }

    private bool Matches(object obj) =>
        string.IsNullOrWhiteSpace(SearchText)
        || (obj is AppItemViewModel app && app.Name.Contains(SearchText.Trim(), StringComparison.CurrentCultureIgnoreCase));
}
