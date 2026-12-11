using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using VeriKalkan.Core.Apps;

namespace VeriKalkan.App.ViewModels;

/// <summary>Uygulamalar listesindeki bir satır.</summary>
public sealed partial class AppItemViewModel : ObservableObject
{
    public AppItemViewModel(AppInfo app, ImageSource? icon, bool isAllowed)
    {
        App = app;
        Icon = icon;
        IsAllowed = isAllowed;
    }

    public AppInfo App { get; }

    public string Name => App.Name;

    public string Detail => IsAlwaysBlocked
        ? Strings.AlwaysBlocked
        : App.UserAdded
            ? Strings.CustomApp
            : App.Kind switch
            {
                AppKind.Store => Strings.StoreApp,
                AppKind.Service => Strings.WindowsServiceApp,
                _ => Strings.DesktopApp,
            };

    /// <summary>Tasarruf Modu kapalıyken de engelli.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Detail))]
    public partial bool IsAlwaysBlocked { get; set; }

    public ImageSource? Icon { get; }

    public bool HasIcon => Icon is not null;

    [ObservableProperty]
    public partial bool IsAllowed { get; set; }
}
