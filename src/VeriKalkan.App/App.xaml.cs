using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using VeriKalkan.App.Services;
using VeriKalkan.App.ViewModels;
using VeriKalkan.App.Views;
using VeriKalkan.App.Views.Pages;
using VeriKalkan.Core.Apps;
using VeriKalkan.Core.Firewall;
using VeriKalkan.Core.History;
using VeriKalkan.Core.Network;
using VeriKalkan.Core.Protection;
using VeriKalkan.Core.Startup;
using VeriKalkan.Core.Storage;
using VeriKalkan.Core.Usage;
using Wpf.Ui;

namespace VeriKalkan.App;

public partial class App : Application
{
    private IHost? _host;
    private SingleInstance? _singleInstance;
    private bool _exiting;
    private bool _trayHintShown;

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
        // Pencere kapatılınca uygulama kapanmaz, tepside çalışmaya devam eder.
        ShutdownMode = ShutdownMode.OnExplicitShutdown;
        window.Closing += (_, args) =>
        {
            if (_exiting)
                return;
            args.Cancel = true;
            window.Hide();
            _ = ReleaseMemoryAsync();
            if (!_trayHintShown)
            {
                _trayHintShown = true;
                services.GetRequiredService<NotificationService>().Show(Strings.TrayHintTitle, Strings.TrayHintText);
            }
        };

        // Windows ile başlatıldıysa pencere açılmaz, tepside beklenir.
        if (!e.Args.Contains(ScheduledStartupTask.TrayArgument))
            window.Show();

        var notifications = services.GetRequiredService<NotificationService>();
        notifications.OnBodyClick = window.BringToFront;
        var tray = services.GetRequiredService<TrayService>();
        tray.OpenRequested += (_, _) => window.BringToFront();
        tray.ExitRequested += async (_, _) => await ExitAsync(services);
        tray.Start();

        _singleInstance.OnShowRequested(() => Dispatcher.BeginInvoke(window.BringToFront));
        StartUsageMonitor(services);
        _ = StartProtectionAsync(services);
    }

    /// <summary>Pencere gizlenince arayüzden kalan bellek Windows'a geri verilir.</summary>
    private static async Task ReleaseMemoryAsync()
    {
        await Task.Delay(TimeSpan.FromSeconds(3));
        await Task.Run(() => GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, blocking: true, compacting: true));
    }

    /// <summary>Tepsideki "Çıkış". Mod açıksa koruma açık mı kalsın diye sorar.</summary>
    private async Task ExitAsync(IServiceProvider services)
    {
        var protection = services.GetRequiredService<ProtectionManager>();
        if (protection.IsOn)
        {
            var messages = services.GetRequiredService<UserMessages>();
            var choice = await messages.ChooseAsync(Strings.ExitConfirmTitle, Strings.ExitConfirmText, Strings.ExitKeepOn, Strings.ExitTurnOff);
            if (choice == Wpf.Ui.Controls.ContentDialogResult.None)
                return;
            if (choice == Wpf.Ui.Controls.ContentDialogResult.Secondary)
            {
                try
                {
                    await protection.DisableAsync();
                }
                catch (Exception ex)
                {
                    await messages.ShowErrorAsync(ex);
                    return;
                }
            }
        }

        _exiting = true;
        Shutdown();
    }

    /// <summary>Kurtarma bittikten sonra hotspot otomasyonu başlar (yarım kalmış durumla çakışmasın).</summary>
    private async Task StartProtectionAsync(IServiceProvider services)
    {
        await RecoverAndWatchAsync(services);
        try
        {
            services.GetRequiredService<EventNotifier>().Start();
            services.GetRequiredService<HotspotAutomation>().Start();
            services.GetRequiredService<NetworkUsageCounter>().Start();
            services.GetRequiredService<QuotaWatcher>().Start();
        }
        catch (Exception ex)
        {
            ErrorLog.Write(ex);
        }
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
            // Mesaj beklenmez: kullanıcı kapatana kadar sayaç ve hotspot otomasyonu durmasın.
            var result = await protection.RecoverAsync();
            if (result == RecoveryResult.RestoredOff)
                _ = messages.ShowAsync(Strings.RecoveredTitle, Strings.RecoveredOff);
            else if (result == RecoveryResult.ResyncedOn)
                _ = messages.ShowAsync(Strings.RecoveredTitle, Strings.RecoveredOn);
        }
        catch (Exception ex)
        {
            await messages.ShowErrorAsync(ex);
        }

        StartSyncTimer(protection);
        WatchMeteredSaver(services);
    }

    /// <summary>
    /// Hotspot ağları her zaman, diğer ağlar mod açıkken ölçülü yapılır (Windows güncellemeleri
    /// kendiliğinden bekletir). Açılışta da çalışır; önceki oturum çöktüyse kalanı düzeltir.
    /// </summary>
    private static void WatchMeteredSaver(IServiceProvider services)
    {
        var saver = services.GetRequiredService<MeteredSaver>();
        var protection = services.GetRequiredService<ProtectionManager>();
        var network = services.GetRequiredService<INetworkMonitor>();

        async void Reconcile()
        {
            try
            {
                await Task.Run(() => saver.ReconcileAsync(protection.IsOn));
            }
            catch (Exception ex)
            {
                ErrorLog.Write(ex);
            }
        }

        protection.Changed += (_, _) => Reconcile();
        network.Changed += (_, _) => Reconcile();
        services.GetRequiredService<SettingsStore>().Changed += (_, _) => Reconcile();
        Reconcile();
    }

    private static void StartSyncTimer(ProtectionManager protection)
    {
        var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMinutes(2) };
        timer.Tick += async (_, _) =>
        {
            // Mod kapalıyken denetlenecek bir şey yok.
            if (!protection.IsOn)
                return;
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

    /// <summary>Uygulama kataloğunu arka planda tarar ve anlık kullanım ölçümünü başlatır.</summary>
    private static void StartUsageMonitor(IServiceProvider services)
    {
        _ = services.GetRequiredService<AppCatalogService>().GetAsync();
        try
        {
            services.GetRequiredService<AppUsageHistory>().Start();
            services.GetRequiredService<LiveUsageMonitor>().Start();
            _ = services.GetRequiredService<BackgroundUsageWatcher>();
        }
        catch (Exception ex)
        {
            // Ölçüm başlamazsa liste boş kalır; Tasarruf Modu etkilenmez.
            ErrorLog.Write(ex);
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        // Tasarruf Modu burada kapatılmaz: kullanıcı "Açık kalsın" dediyse ya da Windows
        // kapanıyorsa koruma sürer; bir sonraki açılışta durum kontrol edilir.
        _host?.Services.GetService<TrayService>()?.Dispose();
        // Son dakikanın uygulama kullanımı kaybolmasın.
        try
        {
            _host?.Services.GetService<AppUsageHistory>()?.Flush();
        }
        catch (Exception ex)
        {
            ErrorLog.Write(ex);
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
#if !FAKE_FIREWALL
        s.AddSingleton<IConnectionResetter, ConnectionResetter>();
#endif
        s.AddSingleton(sp => new ProtectionManager(
            sp.GetRequiredService<IFirewallService>(),
            sp.GetRequiredService<JsonStore>(),
            sp.GetRequiredService<AllowListStore>(),
            sp.GetRequiredService<RuleBuilder>(),
            sp.GetService<IConnectionResetter>()));

        // Anlık kullanım
        s.AddSingleton<AppDirectory>();
        s.AddSingleton<IProcessResolver, ProcessResolver>();
#if FAKE_FIREWALL
        s.AddSingleton<IUsageSource, FakeUsageSource>();
#else
        s.AddSingleton<IUsageSource>(_ => new EtwUsageSource());
#endif
        s.AddSingleton<LiveUsageMonitor>();
        s.AddSingleton<IWindowedApps, WindowedApps>();
        s.AddSingleton(sp => new BackgroundUsageWatcher(
            sp.GetRequiredService<LiveUsageMonitor>(),
            () => sp.GetRequiredService<HotspotAutomation>().IsOnHotspot,
            sp.GetRequiredService<IWindowedApps>()));

        // Ağ, hotspot ve başlangıç
        s.AddSingleton<INetworkMonitor, WindowsNetworkMonitor>();
        s.AddSingleton<MeteredSaver>();
        s.AddSingleton(sp => new HotspotAutomation(
            sp.GetRequiredService<INetworkMonitor>(),
            sp.GetRequiredService<SettingsStore>(),
            sp.GetRequiredService<ProtectionManager>(),
            meteredByUs: sp.GetRequiredService<MeteredSaver>().ChangedByUs));
        // Geçmiş: Windows'un ağ ölçümü yalnızca okunur, deneme modunda da gerçek veri kullanılır.
        s.AddSingleton<INetworkUsageReader, WindowsNetworkUsageReader>();
        s.AddSingleton(sp => new NetworkUsageCounter(
            sp.GetRequiredService<JsonStore>(),
            sp.GetRequiredService<INetworkUsageReader>(),
            sp.GetRequiredService<INetworkMonitor>(),
            NetworkUsageCounter.WifiAdapterBytes));
        s.AddSingleton(sp => new AppUsageHistory(
            sp.GetRequiredService<JsonStore>(),
            sp.GetRequiredService<LiveUsageMonitor>(),
            sp.GetRequiredService<INetworkMonitor>()));
        s.AddSingleton<QuotaWatcher>();
#if FAKE_FIREWALL
        s.AddSingleton<IMeteredSetting, FakeMeteredSetting>();
        s.AddSingleton<IStartupTask, FakeStartupTask>();
#else
        s.AddSingleton<IMeteredSetting, NetshMeteredSetting>();
        s.AddSingleton<IStartupTask>(new ScheduledStartupTask());
#endif

        // Arayüz servisleri
        s.AddSingleton<AppThemeService>();
        s.AddSingleton<IContentDialogService, ContentDialogService>();
        s.AddSingleton<UserMessages>();
        s.AddSingleton<AppCatalogService>();
        s.AddSingleton<AppActions>();
        s.AddSingleton<NotificationService>();
        s.AddSingleton<EventNotifier>();
        s.AddSingleton<TrayService>();

        // Pencere ve sayfalar
        s.AddSingleton<MainWindow>();
        s.AddSingleton<HomePage>();
        s.AddSingleton<HomeViewModel>();
        s.AddSingleton<AppsPage>();
        s.AddSingleton<AppsViewModel>();
        s.AddSingleton<WizardViewModel>();
        s.AddSingleton<UsagePage>();
        s.AddSingleton<UsageViewModel>();
        s.AddSingleton<SettingsPage>();
        s.AddSingleton<SettingsViewModel>();

        return builder.Build();
    }
}
