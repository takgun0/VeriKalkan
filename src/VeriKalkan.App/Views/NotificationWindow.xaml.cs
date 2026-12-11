using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Wpf.Ui.Controls;

namespace VeriKalkan.App.Views;

/// <summary>Bildirimdeki bir düğme.</summary>
public sealed record NotificationAction(string Text, Func<Task> Run, bool IsPrimary = false);

/// <summary>Ekranın sağ altında beliren, kendiliğinden kaybolan bildirim penceresi.</summary>
public partial class NotificationWindow : Window
{
    private readonly DispatcherTimer _timer;
    private readonly Action? _onClick;
    private bool _closing;

    public NotificationWindow(string title, string message, IReadOnlyList<NotificationAction> actions, bool warning, Action? onClick)
    {
        InitializeComponent();
        TitleText.Text = title;
        MessageText.Text = message;
        _onClick = onClick;
        KindIcon.Symbol = warning ? SymbolRegular.Warning24 : SymbolRegular.ShieldCheckmark24;
        KindIcon.Foreground = warning
            ? new SolidColorBrush(Color.FromRgb(0xE3, 0x8B, 0x00))
            : (Brush)FindResource("SaverOnBrush");

        foreach (var action in actions)
        {
            var button = new Wpf.Ui.Controls.Button
            {
                Content = action.Text,
                Margin = new Thickness(0, 0, 8, 0),
                Padding = new Thickness(14, 6, 14, 6),
                Appearance = action.IsPrimary ? ControlAppearance.Primary : ControlAppearance.Secondary,
            };
            button.Click += async (_, e) =>
            {
                e.Handled = true;
                CloseAnimated();
                try
                {
                    await action.Run();
                }
                catch (Exception ex)
                {
                    Services.ErrorLog.Write(ex);
                }
            };
            Actions.Children.Add(button);
        }
        Actions.Visibility = actions.Count > 0 ? Visibility.Visible : Visibility.Collapsed;

        // Düğmeli bildirimler kullanıcıya karar vermesi için daha uzun kalır.
        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(actions.Count > 0 ? 25 : 8) };
        _timer.Tick += (_, _) => CloseAnimated();
        MouseEnter += (_, _) => _timer.Stop();
        MouseLeave += (_, _) => _timer.Start();
        Root.MouseLeftButtonUp += OnBodyClick;
        Loaded += (_, _) =>
        {
            BeginAnimation(OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(180)));
            _timer.Start();
        };
    }

    public event EventHandler? Dismissed;

    private void OnBodyClick(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is DependencyObject d && FindParent<System.Windows.Controls.Button>(d) is not null)
            return;
        CloseAnimated();
        _onClick?.Invoke();
    }

    private void OnDismiss(object sender, RoutedEventArgs e) => CloseAnimated();

    public void CloseAnimated()
    {
        if (_closing)
            return;
        _closing = true;
        _timer.Stop();
        var fade = new DoubleAnimation(0, TimeSpan.FromMilliseconds(150));
        fade.Completed += (_, _) =>
        {
            Close();
            Dismissed?.Invoke(this, EventArgs.Empty);
        };
        BeginAnimation(OpacityProperty, fade);
    }

    private static T? FindParent<T>(DependencyObject child)
        where T : DependencyObject
    {
        for (var d = child; d is not null; d = VisualTreeHelper.GetParent(d))
        {
            if (d is T t)
                return t;
        }
        return null;
    }
}
