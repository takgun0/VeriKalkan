using System.Windows.Controls;
using VeriKalkan.App.ViewModels;

namespace VeriKalkan.App.Views.Pages;

public partial class SettingsPage : Page
{
    public SettingsPage(SettingsViewModel viewModel)
    {
        DataContext = viewModel;
        InitializeComponent();
    }
}
