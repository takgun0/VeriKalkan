using System.Net;
using System.Runtime.InteropServices;

namespace VeriKalkan.Core.Usage.Interop;

/// <summary>
/// Henüz kurulamamış (SYN_SENT) TCP bağlantıları. Tasarruf Modu açıkken bunlar genellikle
/// internete çıkmaya çalışıp engellenen uygulamalardır.
/// </summary>
public static class TcpConnections
{
    private const int AfInet = 2;
    private const int AfInet6 = 23;
    private const int TcpTableOwnerPidAll = 5;
    private const uint SynSent = 3;

    public static IReadOnlyCollection<int> PendingInternetConnections()
    {
        var pids = new HashSet<int>();
        Read(AfInet, 24, (row) =>
        {
            var state = (uint)Marshal.ReadInt32(row, 0);
            var remote = new IPAddress((uint)Marshal.ReadInt32(row, 12));
            var pid = Marshal.ReadInt32(row, 20);
            if (state == SynSent && AddressRules.IsInternet(remote))
                pids.Add(pid);
        });
        Read(AfInet6, 56, (row) =>
        {
            var remoteBytes = new byte[16];
            Marshal.Copy(row + 24, remoteBytes, 0, 16);
            var state = (uint)Marshal.ReadInt32(row, 48);
            var pid = Marshal.ReadInt32(row, 52);
            if (state == SynSent && AddressRules.IsInternet(new IPAddress(remoteBytes)))
                pids.Add(pid);
        });
        return pids;
    }

    private static void Read(int family, int rowSize, Action<IntPtr> onRow)
    {
        var size = 0;
        GetExtendedTcpTable(IntPtr.Zero, ref size, false, family, TcpTableOwnerPidAll, 0);
        for (var attempt = 0; attempt < 3 && size > 0; attempt++)
        {
            var buffer = Marshal.AllocHGlobal(size);
            try
            {
                if (GetExtendedTcpTable(buffer, ref size, false, family, TcpTableOwnerPidAll, 0) != 0)
                    continue; // tablo büyüdü, yeni boyutla tekrar dene
                var count = Marshal.ReadInt32(buffer);
                for (var i = 0; i < count; i++)
                    onRow(buffer + 4 + i * rowSize);
                return;
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
        }
    }

    [DllImport("iphlpapi.dll", SetLastError = true)]
    private static extern uint GetExtendedTcpTable(IntPtr table, ref int size, bool order, int family, int tableClass, uint reserved);
}
