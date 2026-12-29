using System.Windows.Controls;
using VeriKalkan.App.ViewModels;

namespace VeriKalkan.App.Views.Pages;

public partial class UsagePage : Page
{
    public UsagePage(UsageViewModel viewModel)
    {
        DataContext = viewModel;
        InitializeComponent();
        IsVisibleChanged += (_, _) => viewModel.SetVisible(IsVisible);
    }
}
