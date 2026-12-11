namespace VeriKalkan.Tests;

public class VpnAdapterTests
{
    [Theory]
    [InlineData(System.Net.NetworkInformation.NetworkInterfaceType.Ethernet, "TAP-Windows Adapter V9 for OpenVPN Connect", true)]
    [InlineData(System.Net.NetworkInformation.NetworkInterfaceType.Unknown, "OpenVPN Data Channel Offload", true)]
    [InlineData(System.Net.NetworkInformation.NetworkInterfaceType.Unknown, "WireGuard Tunnel", true)]
    [InlineData(System.Net.NetworkInformation.NetworkInterfaceType.Ppp, "WAN Miniport (IKEv2)", true)]
    [InlineData(System.Net.NetworkInformation.NetworkInterfaceType.Tunnel, "Teredo Tunneling Pseudo-Interface", false)]
    [InlineData(System.Net.NetworkInformation.NetworkInterfaceType.Ethernet, "Realtek PCIe GbE Family Controller", false)]
    [InlineData(System.Net.NetworkInformation.NetworkInterfaceType.Ethernet, "Hyper-V Virtual Ethernet Adapter", false)]
    public void Vpn_bagdastiricisi_tanınır(System.Net.NetworkInformation.NetworkInterfaceType type, string description, bool expected) =>
        Assert.Equal(expected, VeriKalkan.Core.Usage.WifiAddresses.IsVpnAdapter(type, description));
}
