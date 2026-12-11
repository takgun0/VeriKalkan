using System.Windows.Controls;
using VeriKalkan.App.ViewModels;

namespace VeriKalkan.App.Views.Pages;

public partial class HomePage : Page
{
    public HomePage(HomeViewModel viewModel)
    {
        DataContext = viewModel;
        InitializeComponent();
    }
}
