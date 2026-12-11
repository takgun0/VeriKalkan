using VeriKalkan.Core.Protection;
using Wpf.Ui;
using Wpf.Ui.Controls;

namespace VeriKalkan.App.Services;

/// <summary>Kullanıcıya sade mesajlar gösterir.</summary>
public sealed class UserMessages(IContentDialogService dialogs)
{
    public async Task ShowAsync(string title, string text)
    {
        BringWindowToFront();
        await dialogs.ShowAsync(
            new ContentDialog { Title = title, Content = text, CloseButtonText = Strings.Ok },
            CancellationToken.None);
    }

    /// <summary>İki seçenek ve "Vazgeç" sunar.</summary>
    public async Task<ContentDialogResult> ChooseAsync(string title, string text, string primary, string secondary)
    {
        BringWindowToFront();
        var dialog = new ContentDialog
        {
            Title = title,
            Content = text,
            PrimaryButtonText = primary,
            PrimaryButtonAppearance = ControlAppearance.Primary,
            SecondaryButtonText = secondary,
            CloseButtonText = Strings.Cancel,
            DefaultButton = ContentDialogButton.Primary,
        };
        return await dialogs.ShowAsync(dialog, CancellationToken.None);
    }

    /// <summary>Pencere tepsideyse mesaj görünsün diye öne getirir.</summary>
    private static void BringWindowToFront()
    {
        if (System.Windows.Application.Current?.MainWindow is Views.MainWindow { IsVisible: false } window)
            window.BringToFront();
    }

    /// <summary>Tehlikeli bir işlem için onay ister (kırmızı düğme).</summary>
    public async Task<bool> ConfirmAsync(string title, string text, string confirmText)
    {
        BringWindowToFront();
        var dialog = new ContentDialog
        {
            Title = title,
            Content = text,
            PrimaryButtonText = confirmText,
            PrimaryButtonAppearance = ControlAppearance.Danger,
            CloseButtonText = Strings.Cancel,
            DefaultButton = ContentDialogButton.Close,
        };
        return await dialogs.ShowAsync(dialog, CancellationToken.None) == ContentDialogResult.Primary;
    }

    public Task ShowErrorAsync(Exception ex)
    {
        ErrorLog.Write(ex);
        var text = ex is ProtectionException pe
            ? pe.Error switch
            {
                ProtectionError.ManagedByPolicy => Strings.ErrorManagedByPolicy,
                ProtectionError.AccessDenied => Strings.ErrorAccessDenied,
                ProtectionError.FirewallUnavailable => Strings.ErrorFirewallUnavailable,
                _ => Strings.ErrorUnknown,
            }
            : Strings.ErrorUnknown;
        return ShowAsync(Strings.ErrorTitle, text);
    }

    /// <summary>İşi ayrı bir STA iş parçacığında çalıştırır (kısayol ve ikon okumak için gerekir).</summary>
    public static Task<T> RunSta<T>(Func<T> work)
    {
        var tcs = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try
            {
                tcs.SetResult(work());
            }
            catch (Exception ex)
            {
                tcs.SetException(ex);
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.IsBackground = true;
        thread.Start();
        return tcs.Task;
    }
}
