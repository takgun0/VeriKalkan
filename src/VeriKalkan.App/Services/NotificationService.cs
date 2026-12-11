using System.Windows;
using VeriKalkan.App.Views;

namespace VeriKalkan.App.Services;

/// <summary>Sağ altta üst üste dizilen bildirimleri yönetir. Her iş parçacığından çağrılabilir.</summary>
public sealed class NotificationService
{
    private const int MaxVisible = 3;
    private readonly List<NotificationWindow> _open = [];

    /// <summary>Bildirimin gövdesine tıklanınca çalışır (ana pencereyi açmak için).</summary>
    public Action? OnBodyClick { get; set; }

    public void Show(string title, string message, IReadOnlyList<NotificationAction>? actions = null, bool warning = false)
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is null)
            return;
        dispatcher.BeginInvoke(() =>
        {
            while (_open.Count >= MaxVisible)
            {
                var oldest = _open[0];
                _open.RemoveAt(0);
                oldest.CloseAnimated();
            }

            var window = new NotificationWindow(title, message, actions ?? [], warning, OnBodyClick);
            window.Dismissed += (_, _) =>
            {
                _open.Remove(window);
                Layout();
            };
            window.ContentRendered += (_, _) => Layout();
            _open.Add(window);
            window.Left = -10000;
            window.Show();
            Layout();
        });
    }

    /// <summary>En yenisi en altta olacak şekilde çalışma alanının sağ altına dizer.</summary>
    private void Layout()
    {
        var area = SystemParameters.WorkArea;
        var bottom = area.Bottom;
        for (var i = _open.Count - 1; i >= 0; i--)
        {
            var w = _open[i];
            var height = double.IsNaN(w.ActualHeight) || w.ActualHeight == 0 ? 140 : w.ActualHeight;
            bottom -= height;
            w.Left = area.Right - w.Width;
            w.Top = bottom;
        }
    }
}
