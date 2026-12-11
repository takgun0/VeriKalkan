using System.Windows;
using VeriKalkan.App.Services;
using VeriKalkan.App.Views.Pages;
using VeriKalkan.Core.Firewall;
using Wpf.Ui;
using Wpf.Ui.Controls;

namespace VeriKalkan.App.Views;

public partial class MainWindow : FluentWindow
{
    public MainWindow(IServiceProvider services, IContentDialogService dialogs, IFirewallService firewall)
    {
        InitializeComponent();
        WindowBackdropType = AppThemeService.Backdrop;
        if (firewall.IsFake)
        {
            Title += Strings.FakeModeSuffix;
            AppTitleBar.Title = Title;
        }

        dialogs.SetDialogHost(DialogHost);
        RootNavigation.SetServiceProvider(services);
        Loaded += (_, _) => RootNavigation.Navigate(StartPage());
    }

    private static Type StartPage()
    {
#if DEBUG
        // Geliştirme kolaylığı: VeriKalkan.exe --sayfa uygulamalar|ayarlar
        var args = Environment.GetCommandLineArgs();
        var i = Array.IndexOf(args, "--sayfa");
        if (i >= 0 && i + 1 < args.Length)
        {
            return args[i + 1] switch
            {
                "uygulamalar" => typeof(AppsPage),
                "ayarlar" => typeof(SettingsPage),
                "kullanim" => typeof(UsagePage),
                _ => typeof(HomePage),
            };
        }
#endif
        return typeof(HomePage);
    }

    /// <summary>Pencereyi küçültülmüş ya da gizliyse geri getirip öne alır.</summary>
    public void BringToFront()
    {
        if (!IsVisible)
            Show();
        if (WindowState == WindowState.Minimized)
            WindowState = WindowState.Normal;

        Activate();
        Topmost = true;
        Topmost = false;
        Focus();
    }
}
