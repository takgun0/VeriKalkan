using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using H.NotifyIcon;
using H.NotifyIcon.Core;
using VeriKalkan.App.ViewModels;

namespace VeriKalkan.App.Services;

/// <summary>Saatin yanındaki simge ve sağ tık menüsü.</summary>
public sealed class TrayService(HomeViewModel home) : IDisposable
{
    private TaskbarIcon? _icon;
    private System.Drawing.Icon? _onIcon;
    private System.Drawing.Icon? _offIcon;

    public event EventHandler? OpenRequested;

    public event EventHandler? ExitRequested;

    public void Start()
    {
        _onIcon = TrayIconFactory.Create(on: true);
        _offIcon = TrayIconFactory.Create(on: false);

        var toggle = new MenuItem { Header = Strings.SaverMode, IsCheckable = true };
        toggle.SetBinding(MenuItem.IsCheckedProperty, new Binding(nameof(HomeViewModel.IsProtectionOn)) { Mode = BindingMode.TwoWay });
        toggle.SetBinding(UIElement.IsEnabledProperty, new Binding(nameof(HomeViewModel.CanToggle)));
        var open = new MenuItem { Header = Strings.TrayOpenWindow };
        open.Click += (_, _) => OpenRequested?.Invoke(this, EventArgs.Empty);
        var exit = new MenuItem { Header = Strings.TrayExit };
        exit.Click += (_, _) => ExitRequested?.Invoke(this, EventArgs.Empty);

        var menu = new ContextMenu { DataContext = home };
        menu.Items.Add(toggle);
        menu.Items.Add(open);
        menu.Items.Add(new Separator());
        menu.Items.Add(exit);

        _icon = new TaskbarIcon
        {
            ContextMenu = menu,
            MenuActivation = PopupActivationMode.RightClick,
            NoLeftClickDelay = true,
        };
        _icon.TrayLeftMouseUp += (_, _) => OpenRequested?.Invoke(this, EventArgs.Empty);
        Update();
        home.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(HomeViewModel.IsProtectionOn))
                Update();
        };
        // Verimlilik modu kapalı: arka planda ağ ölçümü yavaşlamasın.
        _icon.ForceCreate(enablesEfficiencyMode: false);
    }

    private void Update()
    {
        if (_icon is null)
            return;
        var on = home.IsProtectionOn;
        _icon.Icon = on ? _onIcon : _offIcon;
        _icon.ToolTipText = on ? Strings.TrayToolTipOn : Strings.TrayToolTipOff;
    }

    public void Dispose()
    {
        _icon?.Dispose();
        _onIcon?.Dispose();
        _offIcon?.Dispose();
    }
}
