using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace VeriKalkan.Core.Usage;

/// <summary>Hangi trafiğin "internet" sayılacağına karar verir.</summary>
public static class AddressRules
{
    /// <summary>
    /// Adres internette mi? Yerel ağ, bağlantı yerel, döngü, çok noktaya yayın ve
    /// operatör içi (CGNAT) adresleri hariç tutulur.
    /// </summary>
    public static bool IsInternet(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6)
            address = address.MapToIPv4();

        if (IPAddress.IsLoopback(address))
            return false;

        var b = address.GetAddressBytes();
        if (address.AddressFamily == AddressFamily.InterNetwork)
        {
            return !(b[0] == 0
                || b[0] == 10
                || (b[0] == 100 && (b[1] & 0xC0) == 64)   // 100.64.0.0/10
                || (b[0] == 169 && b[1] == 254)
                || (b[0] == 172 && (b[1] & 0xF0) == 16)   // 172.16.0.0/12
                || (b[0] == 192 && b[1] == 168)
                || b[0] >= 224);                           // çok noktaya yayın ve yayın
        }

        if (address.AddressFamily == AddressFamily.InterNetworkV6)
        {
            return !(address.Equals(IPAddress.IPv6Any)
                || address.IsIPv6LinkLocal
                || address.IsIPv6SiteLocal
                || address.IsIPv6Multicast
                || (b[0] & 0xFE) == 0xFC);                 // fc00::/7 benzersiz yerel
        }

        return false;
    }

    /// <summary>Kapsam kimliği olmadan karşılaştırılabilir hale getirir.</summary>
    public static IPAddress Normalize(IPAddress address) =>
        address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : new IPAddress(address.GetAddressBytes());
}

/// <summary>Wi-Fi bağdaştırıcısının o anki IP adresleri. Ağ değişince kendini yeniler.</summary>
public sealed class WifiAddresses : IDisposable
{
    private volatile HashSet<IPAddress> _addresses = [];

    public WifiAddresses()
    {
        Refresh();
        NetworkChange.NetworkAddressChanged += OnChanged;
    }

    public bool Contains(IPAddress address) => _addresses.Contains(AddressRules.Normalize(address));

    public void Dispose() => NetworkChange.NetworkAddressChanged -= OnChanged;

    private void OnChanged(object? sender, EventArgs e) => Refresh();

    private void Refresh()
    {
        var set = new HashSet<IPAddress>();
        try
        {
            foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (nic.NetworkInterfaceType != NetworkInterfaceType.Wireless80211 || nic.OperationalStatus != OperationalStatus.Up)
                    continue;
                foreach (var a in nic.GetIPProperties().UnicastAddresses)
                    set.Add(AddressRules.Normalize(a.Address));
            }
        }
        catch (NetworkInformationException)
        {
        }
        _addresses = set;
    }
}
