using Windows.Networking.Connectivity;

namespace VeriKalkan.Core.Network;

/// <summary>Bağlı Wi-Fi ağının durumu.</summary>
/// <param name="Name">Wi-Fi ağının adı. Wi-Fi'ye bağlı değilse ya da ad okunamıyorsa null.</param>
/// <param name="IsMetered">Windows bu ağı ölçülü (kotalı) sayıyor mu.</param>
/// <param name="NameHidden">Wi-Fi'ye bağlı ama Windows ağın adını vermiyor (konum izni kapalı olabilir).</param>
public sealed record NetworkSnapshot(string? Name, bool IsMetered, bool NameHidden)
{
    public static readonly NetworkSnapshot None = new(null, false, false);
}

/// <summary>Bağlı Wi-Fi ağını izler.</summary>
public interface INetworkMonitor
{
    NetworkSnapshot Current { get; }

    /// <summary>Ağ değişince tetiklenir (arka plan iş parçacığından gelebilir).</summary>
    event EventHandler? Changed;

    void Start();

    /// <summary>Bu bilgisayarın kayıtlı Wi-Fi ağlarının adları.</summary>
    IReadOnlyList<string> KnownWifiNames();
}

/// <summary>Windows'un ağ bilgisinden bağlı Wi-Fi ağını okur. Yönetici gerektirmez.</summary>
public sealed class WindowsNetworkMonitor : INetworkMonitor, IDisposable
{
    private volatile NetworkSnapshot _current = NetworkSnapshot.None;
    private bool _started;

    public NetworkSnapshot Current => _current;

    public event EventHandler? Changed;

    public void Start()
    {
        if (_started)
            return;
        _started = true;
        _current = Read();
        NetworkInformation.NetworkStatusChanged += OnStatusChanged;
    }

    public void Dispose() => NetworkInformation.NetworkStatusChanged -= OnStatusChanged;

    private void OnStatusChanged(object sender)
    {
        var next = Read();
        if (next == _current)
            return;
        _current = next;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public IReadOnlyList<string> KnownWifiNames()
    {
        try
        {
            return NetworkInformation.GetConnectionProfiles()
                .Where(p => p.IsWlanConnectionProfile && !string.IsNullOrWhiteSpace(p.ProfileName))
                .Select(p => p.ProfileName.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Order(StringComparer.CurrentCultureIgnoreCase)
                .ToList();
        }
        catch (Exception)
        {
            return [];
        }
    }

    internal static NetworkSnapshot Read()
    {
        try
        {
            // Önce internete çıkılan bağlantı; o Wi-Fi değilse (ör. kablo) bağlı herhangi bir Wi-Fi.
            var internet = NetworkInformation.GetInternetConnectionProfile();
            var profile = internet is { IsWlanConnectionProfile: true }
                ? internet
                : NetworkInformation.GetConnectionProfiles().FirstOrDefault(p =>
                    p.IsWlanConnectionProfile && p.GetNetworkConnectivityLevel() != NetworkConnectivityLevel.None);
            if (profile is null)
                return NetworkSnapshot.None;

            var name = profile.ProfileName;
            if (string.IsNullOrWhiteSpace(name))
            {
                try
                {
                    name = profile.WlanConnectionProfileDetails?.GetConnectedSsid();
                }
                catch (Exception)
                {
                    name = null;
                }
            }

            var cost = profile.GetConnectionCost().NetworkCostType;
            var metered = cost is NetworkCostType.Fixed or NetworkCostType.Variable;
            return string.IsNullOrWhiteSpace(name)
                ? new NetworkSnapshot(null, metered, NameHidden: true)
                : new NetworkSnapshot(name.Trim(), metered, NameHidden: false);
        }
        catch (Exception)
        {
            return NetworkSnapshot.None;
        }
    }
}
