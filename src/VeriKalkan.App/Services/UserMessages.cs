using VeriKalkan.Core.Protection;
using Wpf.Ui;
using Wpf.Ui.Controls;

namespace VeriKalkan.App.Services;

/// <summary>Kullanıcıya sade mesajlar gösterir.</summary>
public sealed class UserMessages(IContentDialogService dialogs)
{
    public async Task ShowAsync(string title, string text)
    {
        await dialogs.ShowAsync(
            new ContentDialog { Title = title, Content = text, CloseButtonText = Strings.Ok },
            CancellationToken.None);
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
