using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using VeriKalkan.App.Services;
using VeriKalkan.App.ViewModels;
using VeriKalkan.App.Views;
using VeriKalkan.App.Views.Pages;
using VeriKalkan.Core.Storage;
using Wpf.Ui;

namespace VeriKalkan.App;

public partial class App : Application
{
    private IHost? _host;
    private SingleInstance? _singleInstance;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        DispatcherUnhandledException += (_, args) =>
        {
            ErrorLog.Write(args.Exception);
            System.Windows.MessageBox.Show(Strings.UnexpectedError, Strings.AppName, MessageBoxButton.OK, MessageBoxImage.Warning);
            args.Handled = true;
        };
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
        {
            if (args.ExceptionObject is Exception ex)
                ErrorLog.Write(ex);
        };

        _singleInstance = SingleInstance.TryAcquire();
        if (_singleInstance is null)
        {
            SingleInstance.SignalFirstInstance();
            Shutdown();
            return;
        }

        _host = BuildHost();
        _host.Start();

        var services = _host.Services;
        var window = services.GetRequiredService<MainWindow>();
        var theme = services.GetRequiredService<AppThemeService>();
        theme.Attach(window);
        theme.Apply(services.GetRequiredService<SettingsStore>().Current.Theme);

        MainWindow = window;
        window.Show();

        _singleInstance.OnShowRequested(() => Dispatcher.BeginInvoke(window.BringToFront));
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _host?.StopAsync(TimeSpan.FromSeconds(2)).GetAwaiter().GetResult();
        _host?.Dispose();
        _singleInstance?.Dispose();
        base.OnExit(e);
    }

    private static IHost BuildHost()
    {
        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings { DisableDefaults = true });
        var s = builder.Services;

        // Çekirdek
        s.AddSingleton(new JsonStore(JsonStore.DefaultDirectory));
        s.AddSingleton<SettingsStore>();

        // Arayüz servisleri
        s.AddSingleton<AppThemeService>();
        s.AddSingleton<IContentDialogService, ContentDialogService>();

        // Pencere ve sayfalar
        s.AddSingleton<MainWindow>();
        s.AddSingleton<HomePage>();
        s.AddSingleton<HomeViewModel>();
        s.AddSingleton<AppsPage>();
        s.AddSingleton<AppsViewModel>();
        s.AddSingleton<SettingsPage>();
        s.AddSingleton<SettingsViewModel>();

        return builder.Build();
    }
}
