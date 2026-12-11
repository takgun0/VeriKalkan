using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using VeriKalkan.Core.Apps;
using VeriKalkan.Core.Usage;

namespace VeriKalkan.App.ViewModels;

/// <summary>"Şu an internet kullananlar" listesindeki bir satır.</summary>
public sealed partial class LiveAppViewModel : ObservableObject
{
    public LiveAppViewModel(LiveAppUsage usage, ImageSource? icon)
    {
        Key = usage.Key;
        Icon = icon;
        Update(usage);
    }

    public string Key { get; }

    public ImageSource? Icon { get; }

    public bool HasIcon => Icon is not null;

    public AppInfo? App { get; private set; }

    [ObservableProperty]
    public partial string Name { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string Detail { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial bool IsBlockedAttempt { get; private set; }

    [ObservableProperty]
    public partial bool CanBlock { get; private set; }

    [ObservableProperty]
    public partial bool CanClose { get; private set; }

    /// <summary>"Engelle" anahtarı. Kullanıcı değiştirince <see cref="AppsViewModel"/> uygular.</summary>
    [ObservableProperty]
    public partial bool IsBlocked { get; set; }

    public void Update(LiveAppUsage usage)
    {
        App = usage.App;
        Name = usage.Name;
        CanBlock = usage.CanBlock && usage.App is not null;
        CanClose = usage.CanClose;
        IsBlockedAttempt = usage.IsBlockedAttempt;
        Detail = usage.IsBlockedAttempt
            ? Strings.LiveBlockedAttempt
            : string.Format(Strings.LiveDetailFormat,
                ByteFormatter.Format(usage.BytesPerSecond),
                ByteFormatter.Format(usage.TodayBytes));
    }
}
