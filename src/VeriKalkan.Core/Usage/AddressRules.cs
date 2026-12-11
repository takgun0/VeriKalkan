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

/// <summary>
/// Wi-Fi bağdaştırıcısının o anki IP adresleri. Ağ değişince kendini yeniler.
/// Wi-Fi açıkken bağlı bir VPN varsa VPN bağdaştırıcısının adresleri de sayılır: VPN'den geçen
/// uygulamaların bağlantıları VPN adresinden çıkar, ama veri sonuçta Wi-Fi'dan harcanır.
/// </summary>
public sealed class WifiAddresses : IDisposable
{
    private static readonly string[] VpnHints =
        ["TAP-Windows", "TAP-", "Wintun", "WireGuard", "OpenVPN", "Data Channel Offload", "VPN", "Tunnel"];

    private static readonly string[] NotVpn = ["Teredo", "ISATAP", "6to4", "IP-HTTPS", "Loopback"];

    private volatile HashSet<IPAddress> _addresses = [];

    public WifiAddresses()
    {
        Refresh();
        NetworkChange.NetworkAddressChanged += OnChanged;
    }

    /// <summary>Şu an bağlı bir VPN bağdaştırıcısı var mı (Wi-Fi açıkken).</summary>
    public bool VpnActive { get; private set; }

    public bool Contains(IPAddress address) => _addresses.Contains(AddressRules.Normalize(address));

    public void Dispose() => NetworkChange.NetworkAddressChanged -= OnChanged;

    /// <summary>Bağdaştırıcı bir VPN tüneli mi? (PPP/tünel türü ya da bilinen VPN sürücüsü)</summary>
    public static bool IsVpnAdapter(NetworkInterfaceType type, string description)
    {
        if (NotVpn.Any(n => description.Contains(n, StringComparison.OrdinalIgnoreCase)))
            return false;
        return type is NetworkInterfaceType.Ppp or NetworkInterfaceType.Tunnel
            || VpnHints.Any(h => description.Contains(h, StringComparison.OrdinalIgnoreCase));
    }

    private void OnChanged(object? sender, EventArgs e) => Refresh();

    private void Refresh()
    {
        var wifi = new HashSet<IPAddress>();
        var vpn = new HashSet<IPAddress>();
        try
        {
            foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (nic.OperationalStatus != OperationalStatus.Up)
                    continue;
                var target = nic.NetworkInterfaceType == NetworkInterfaceType.Wireless80211 ? wifi
                    : IsVpnAdapter(nic.NetworkInterfaceType, nic.Description) ? vpn
                    : null;
                if (target is null)
                    continue;
                foreach (var a in nic.GetIPProperties().UnicastAddresses)
                    target.Add(AddressRules.Normalize(a.Address));
            }
        }
        catch (NetworkInformationException)
        {
        }
        // Wi-Fi yoksa VPN kablo üzerinden çalışıyordur: sayılmaz.
        VpnActive = wifi.Count > 0 && vpn.Count > 0;
        if (VpnActive)
            wifi.UnionWith(vpn);
        _addresses = wifi;
    }
}
