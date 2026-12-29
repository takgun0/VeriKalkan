using System.Windows.Controls;
using VeriKalkan.App.ViewModels;

namespace VeriKalkan.App.Views.Pages;

public partial class AppsPage : Page
{
    public AppsPage(AppsViewModel viewModel)
    {
        DataContext = viewModel;
        InitializeComponent();
        Loaded += async (_, _) => await viewModel.EnsureLoadedAsync();
        IsVisibleChanged += (_, _) => viewModel.SetVisible(IsVisible);
    }
}
