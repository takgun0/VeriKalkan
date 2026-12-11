using System.Windows;
using Microsoft.Win32;
using VeriKalkan.Core.Storage;
using Wpf.Ui.Appearance;
using Wpf.Ui.Controls;

namespace VeriKalkan.App.Services;

/// <summary>Sistem / Açık / Koyu tema seçimini uygular.</summary>
public sealed class AppThemeService
{
    private Window? _window;
    private bool _watching;
    private ThemeChoice _choice = ThemeChoice.System;

    /// <summary>Mica yalnızca Windows 11'de var; Windows 10'da düz arka plan kullanılır.</summary>
    public static WindowBackdropType Backdrop =>
        Environment.OSVersion.Version.Build >= 22000 ? WindowBackdropType.Mica : WindowBackdropType.None;

    public void Attach(Window window)
    {
        _window = window;
        // Sistem temasını izlemek için pencerenin yüklenmiş olması gerekir.
        window.Loaded += (_, _) => UpdateWatcher();
    }

    public void Apply(ThemeChoice choice)
    {
        _choice = choice;

        var theme = choice switch
        {
            ThemeChoice.Light => ApplicationTheme.Light,
            ThemeChoice.Dark => ApplicationTheme.Dark,
            _ => IsSystemDark() ? ApplicationTheme.Dark : ApplicationTheme.Light,
        };
        ApplicationThemeManager.Apply(theme, Backdrop, updateAccent: true);

        UpdateWatcher();
    }

    private void UpdateWatcher()
    {
        if (_window is null || !_window.IsLoaded)
            return;

        var shouldWatch = _choice == ThemeChoice.System;
        if (shouldWatch == _watching)
            return;

        if (shouldWatch)
            SystemThemeWatcher.Watch(_window, Backdrop, updateAccents: true);
        else
            SystemThemeWatcher.UnWatch(_window);
        _watching = shouldWatch;
    }

    private static bool IsSystemDark()
    {
        using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
        return key?.GetValue("AppsUseLightTheme") is int value && value == 0;
    }
}
