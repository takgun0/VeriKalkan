using System.Diagnostics;
using VeriKalkan.App.Views;
using VeriKalkan.Core.History;
using VeriKalkan.Core.Network;
using VeriKalkan.Core.Protection;
using VeriKalkan.Core.Storage;
using VeriKalkan.Core.Usage;

namespace VeriKalkan.App.Services;

/// <summary>Hotspot ve arka plan kullanım olaylarını bildirime çevirir.</summary>
public sealed class EventNotifier(
    NotificationService notifications,
    HotspotAutomation automation,
    BackgroundUsageWatcher watcher,
    SettingsStore settings,
    AppActions actions,
    QuotaWatcher quota)
{
    public const string LocationSettingsUri = "ms-settings:privacy-location";

    public void Start()
    {
        automation.Notify += (_, e) => OnHotspotEvent(e);
        watcher.Alert += (_, a) => OnBackgroundAlert(a);
        quota.Warning += (_, q) => notifications.Show(
            string.Format(q.Reached ? Strings.QuotaReachedTitleFormat : Strings.QuotaWarningTitleFormat, q.Network),
            string.Format(q.Reached ? Strings.QuotaReachedTextFormat : Strings.QuotaWarningTextFormat, ByteFormatter.Format(q.Used), ByteFormatter.Format(q.Quota)),
            warning: true);
    }

    private void OnHotspotEvent(HotspotEvent e)
    {
        switch (e.Kind)
        {
            case HotspotEventKind.AutoEnabled:
                notifications.Show(Strings.AutoEnabledTitle, string.Format(Strings.AutoEnabledTextFormat, e.Network));
                break;
            case HotspotEventKind.AutoDisabled:
                notifications.Show(Strings.AutoDisabledTitle, Strings.AutoDisabledText);
                break;
            case HotspotEventKind.SuggestHotspot when e.Network is { } network:
                notifications.Show(
                    string.Format(Strings.SuggestHotspotTitleFormat, network),
                    Strings.SuggestHotspotText,
                    [
                        new NotificationAction(Strings.SuggestHotspotYes, () =>
                        {
                            settings.Update(s =>
                            {
                                if (!s.IsHotspot(network))
                                    s.HotspotNetworks.Add(network);
                            });
                            return Task.CompletedTask;
                        }, IsPrimary: true),
                        new NotificationAction(Strings.SuggestHotspotNo, () =>
                        {
                            settings.Update(s => s.IgnoredNetworks.Add(network));
                            return Task.CompletedTask;
                        }),
                    ]);
                break;
            case HotspotEventKind.NameHidden:
                notifications.Show(
                    Strings.NetworkNameHiddenTitle,
                    Strings.NetworkNameHiddenText,
                    [new NotificationAction(Strings.OpenLocationSettings, () => OpenUri(LocationSettingsUri), IsPrimary: true)],
                    warning: true);
                break;
            case HotspotEventKind.Failed:
                ErrorLog.Write(e.Error ?? new InvalidOperationException("Hotspot otomasyonu başarısız."));
                notifications.Show(Strings.ErrorTitle, ErrorText(e.Error), warning: true);
                break;
        }
    }

    private void OnBackgroundAlert(BackgroundAlert a)
    {
        var buttons = new List<NotificationAction>();
        if (a.CanClose)
        {
            buttons.Add(new NotificationAction(Strings.Close, async () =>
            {
                var failed = await actions.CloseAsync(a.Key);
                notifications.Show(
                    failed > 0 ? Strings.ErrorTitle : string.Format(Strings.ClosedDoneFormat, a.Name),
                    failed > 0 ? string.Format(Strings.CloseFailedFormat, a.Name) : string.Empty,
                    warning: failed > 0);
            }, IsPrimary: true));
        }
        if (a.CanBlock && a.App is { } app)
        {
            buttons.Add(new NotificationAction(Strings.Block, async () =>
            {
                await actions.BlockAsync(app);
                notifications.Show(Strings.AppName, string.Format(Strings.BlockedDoneFormat, a.Name));
            }, IsPrimary: !a.CanClose));
        }

        notifications.Show(
            string.Format(Strings.BackgroundAlertTitleFormat, a.Name, ByteFormatter.Format(a.Bytes)),
            Strings.BackgroundAlertText,
            buttons,
            warning: true);
    }

    private static string ErrorText(Exception? ex) => ex is ProtectionException pe
        ? pe.Error switch
        {
            ProtectionError.ManagedByPolicy => Strings.ErrorManagedByPolicy,
            ProtectionError.AccessDenied => Strings.ErrorAccessDenied,
            ProtectionError.FirewallUnavailable => Strings.ErrorFirewallUnavailable,
            _ => Strings.ErrorUnknown,
        }
        : Strings.ErrorUnknown;

    public static Task OpenUri(string uri)
    {
        Process.Start(new ProcessStartInfo(uri) { UseShellExecute = true })?.Dispose();
        return Task.CompletedTask;
    }
}
