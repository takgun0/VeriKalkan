using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;

namespace VeriKalkan.App.ViewModels;

/// <summary>Uygulamalar listesindeki bir satır.</summary>
public sealed partial class AppItemViewModel : ObservableObject
{
    public AppItemViewModel(string name, string detail, bool isAllowed, ImageSource? icon = null)
    {
        Name = name;
        Detail = detail;
        Icon = icon;
        IsAllowed = isAllowed;
    }

    public string Name { get; }

    public string Detail { get; }

    public ImageSource? Icon { get; }

    public bool HasIcon => Icon is not null;

    [ObservableProperty]
    public partial bool IsAllowed { get; set; }
}
