using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using VeriKalkan.App.Services;
using VeriKalkan.App.ViewModels;
using VeriKalkan.App.Views;
using VeriKalkan.App.Views.Pages;
using VeriKalkan.Core.Apps;
using VeriKalkan.Core.Firewall;
using VeriKalkan.Core.Protection;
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
        _ = RecoverAndWatchAsync(services);
    }

    /// <summary>
    /// Açılışta önceki oturumdan kalan yarım işleri düzeltir; mod açıkken de
    /// birkaç dakikada bir her şeyin yerinde olduğunu kontrol eder (ör. yeni kurulan
    /// bir programın eklediği izin kuralı engeli delmesin diye).
    /// </summary>
    private async Task RecoverAndWatchAsync(IServiceProvider services)
    {
        var protection = services.GetRequiredService<ProtectionManager>();
        var messages = services.GetRequiredService<UserMessages>();
        try
        {
            var result = await protection.RecoverAsync();
            if (result == RecoveryResult.RestoredOff)
                await messages.ShowAsync(Strings.RecoveredTitle, Strings.RecoveredOff);
            else if (result == RecoveryResult.ResyncedOn)
                await messages.ShowAsync(Strings.RecoveredTitle, Strings.RecoveredOn);
        }
        catch (Exception ex)
        {
            await messages.ShowErrorAsync(ex);
        }

        var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMinutes(2) };
        timer.Tick += async (_, _) =>
        {
            try
            {
                await protection.SyncAsync();
            }
            catch (Exception ex)
            {
                ErrorLog.Write(ex);
            }
        };
        timer.Start();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        // Aşama 4'e kadar (tepsi ikonu gelene kadar) çıkışta Tasarruf Modu kapatılır.
        // Arka plan iş parçacığında beklenir ki arayüz iş parçacığı kilitlenmesin.
        if (_host?.Services.GetService<ProtectionManager>() is { IsOn: true } protection)
        {
            try
            {
                Task.Run(protection.DisableAsync).Wait(TimeSpan.FromSeconds(20));
            }
            catch (Exception ex)
            {
                ErrorLog.Write(ex);
            }
        }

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
#if FAKE_FIREWALL
        // Deneme modu: sahte güvenlik duvarı ve ayrı veri klasörü. Gerçek sürümün
        // durum dosyasıyla asla karışmaz.
        s.AddSingleton(new JsonStore(JsonStore.DefaultDirectory + "-Deneme"));
        s.AddSingleton<IFirewallService>(new FakeFirewallService());
#else
        s.AddSingleton(new JsonStore(JsonStore.DefaultDirectory));
        s.AddSingleton<IFirewallService, ComFirewallService>();
#endif
        s.AddSingleton<SettingsStore>();
        s.AddSingleton<AllowListStore>();
        s.AddSingleton<IPackageLocator, PackageLocator>();
        s.AddSingleton(sp => new RuleBuilder(sp.GetRequiredService<IPackageLocator>()));
        s.AddSingleton<ProtectionManager>();

        // Arayüz servisleri
        s.AddSingleton<AppThemeService>();
        s.AddSingleton<IContentDialogService, ContentDialogService>();
        s.AddSingleton<UserMessages>();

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
