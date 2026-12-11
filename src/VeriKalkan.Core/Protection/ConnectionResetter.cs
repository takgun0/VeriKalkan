using System.Net;
using System.Runtime.InteropServices;
using VeriKalkan.Core.Apps;
using VeriKalkan.Core.Usage;
using VeriKalkan.Core.Usage.Interop;

namespace VeriKalkan.Core.Protection;

/// <summary>Hangi bağlantıların kesileceği.</summary>
/// <param name="BlockAllExceptAllowed">
/// true: Tasarruf Modu açık, izinliler dışındaki her şey kesilir.
/// false: mod kapalı, yalnızca "her zaman engelli" uygulamalar kesilir.
/// </param>
public sealed record ConnectionPolicy(
    bool BlockAllExceptAllowed,
    IReadOnlyList<AppInfo> Allowed,
    IReadOnlyList<AppInfo> Blocked);

/// <summary>
/// Güvenlik duvarı yalnızca yeni bağlantıları engeller; mod açılmadan önce kurulmuş bağlantılar
/// sürer. Bu servis izinsiz uygulamaların açık bağlantılarını sıfırlar, uygulama yeniden
/// bağlanmaya çalışınca güvenlik duvarına takılır.
/// </summary>
public interface IConnectionResetter
{
    /// <returns>Sıfırlanan bağlantı sayısı.</returns>
    int Reset(ConnectionPolicy policy);
}

/// <summary>Bir sürecin bağlantı kararı için gereken bilgileri.</summary>
internal sealed record ProcessFacts(string? ExePath, string? PackageFamily, IReadOnlyList<string> Services, bool IsSvcHost);

/// <summary>
/// Windows'un SetTcpEntry API'siyle IPv4 TCP bağlantılarını sıfırlar (yönetici gerekir).
/// Sınır: Windows IPv6 ve UDP (QUIC) bağlantıları için böyle bir API sunmuyor; onlar uygulama
/// kendi yeniden bağlanana kadar sürebilir.
/// </summary>
public sealed class ConnectionResetter(RuleBuilder rules) : IConnectionResetter
{
    private const int AfInet = 2;
    private const int TcpTableOwnerPidConnections = 4;
    private const uint StateEstablished = 5;
    private const uint StateDeleteTcb = 12;
    private const ushort DnsPortNetworkOrder = 53 << 8;

    public int Reset(ConnectionPolicy policy)
    {
        var allowed = AppSets.From(rules.Build(policy.Allowed));
        var blocked = AppSets.From(rules.BuildBlocks(policy.Blocked));
        var facts = new Dictionary<int, ProcessFacts>();
        Dictionary<int, List<string>>? services = null;
        var reset = 0;

        foreach (var (row, pid) in EstablishedIpv4())
        {
            if (pid <= 4 || pid == Environment.ProcessId || row.RemotePort == DnsPortNetworkOrder)
                continue;
            if (!AddressRules.IsInternet(new IPAddress(row.RemoteAddr)))
                continue;

            if (!facts.TryGetValue(pid, out var f))
            {
                var path = ProcessPaths.TryGet(pid);
                var isSvcHost = string.Equals(path, Path.Combine(Environment.SystemDirectory, "svchost.exe"), StringComparison.OrdinalIgnoreCase);
                if (isSvcHost)
                    services ??= ServiceMap.Snapshot();
                facts[pid] = f = new ProcessFacts(
                    path,
                    ProcessPaths.TryGetPackageFamily(pid),
                    isSvcHost ? services!.GetValueOrDefault(pid) ?? [] : [],
                    isSvcHost);
            }

            if (!ShouldReset(f, policy.BlockAllExceptAllowed, allowed, blocked))
                continue;

            var entry = row;
            entry.State = StateDeleteTcb;
            if (SetTcpEntry(ref entry) == 0)
                reset++;
        }
        return reset;
    }

    internal static bool ShouldReset(ProcessFacts f, bool blockAllExceptAllowed, AppSets allowed, AppSets blocked)
    {
        if (f.ExePath is null)
            return false; // korumalı sistem süreci

        if (f.IsSvcHost)
        {
            // Ortak svchost süreçlerine dokunulmaz; yalnızca tamamı bilinen (Windows Update)
            // hizmetlerden oluşan süreçler kesilebilir.
            var onlyKnown = f.Services.Count > 0
                && f.Services.All(s => AppInfo.WindowsUpdate.ServiceNames!.Contains(s, StringComparer.OrdinalIgnoreCase));
            if (!onlyKnown)
                return false;
        }

        return blockAllExceptAllowed ? !allowed.Matches(f) : blocked.Matches(f);
    }

    private static List<(MibTcpRow Row, int Pid)> EstablishedIpv4()
    {
        var size = 0;
        GetExtendedTcpTable(IntPtr.Zero, ref size, false, AfInet, TcpTableOwnerPidConnections, 0);
        for (var attempt = 0; attempt < 3 && size > 0; attempt++)
        {
            var buffer = Marshal.AllocHGlobal(size);
            try
            {
                if (GetExtendedTcpTable(buffer, ref size, false, AfInet, TcpTableOwnerPidConnections, 0) != 0)
                    continue;
                var count = Marshal.ReadInt32(buffer);
                var rows = new List<(MibTcpRow, int)>(count);
                var rowSize = Marshal.SizeOf<TcpRowOwnerPid>();
                for (var i = 0; i < count; i++)
                {
                    var r = Marshal.PtrToStructure<TcpRowOwnerPid>(buffer + 4 + i * rowSize);
                    if (r.State == StateEstablished)
                        rows.Add((new MibTcpRow { State = r.State, LocalAddr = r.LocalAddr, LocalPort = r.LocalPort, RemoteAddr = r.RemoteAddr, RemotePort = r.RemotePort }, (int)r.OwningPid));
                }
                return rows;
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
        }
        return [];
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct TcpRowOwnerPid
    {
        public uint State;
        public uint LocalAddr;
        public uint LocalPort;
        public uint RemoteAddr;
        public uint RemotePort;
        public uint OwningPid;
    }

    /// <summary>MIB_TCPROW (SetTcpEntry için). Adres ve portlar ağ bayt sırasındadır.</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct MibTcpRow
    {
        public uint State;
        public uint LocalAddr;
        public uint LocalPort;
        public uint RemoteAddr;
        public uint RemotePort;
    }

    [DllImport("iphlpapi.dll", SetLastError = true)]
    private static extern uint GetExtendedTcpTable(IntPtr table, ref int size, bool order, int family, int tableClass, uint reserved);

    [DllImport("iphlpapi.dll")]
    private static extern uint SetTcpEntry(ref MibTcpRow row);
}

/// <summary>Kurallardan çıkarılan exe yolları, paketler ve hizmetler.</summary>
internal sealed class AppSets
{
    private readonly HashSet<string> _exes = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _packageSids = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _services = new(StringComparer.OrdinalIgnoreCase);

    public static AppSets From(IEnumerable<Firewall.FirewallRule> rules)
    {
        var sets = new AppSets();
        foreach (var r in rules)
        {
            if (r.ServiceName is not null)
                sets._services.Add(r.ServiceName);
            else if (r.ApplicationName is not null && r.RemotePorts is null)
                sets._exes.Add(r.ApplicationName);
            if (r.PackageSid is not null)
                sets._packageSids.Add(r.PackageSid);
        }
        return sets;
    }

    /// <summary>Paket SID'i paket ailesinden türetildiği için aileler SID'e çevrilerek karşılaştırılır.</summary>
    public bool Matches(ProcessFacts f) =>
        (f.ExePath is not null && _exes.Contains(f.ExePath))
        || (f.PackageFamily is not null && _packageSids.Contains(PackageLocator.SidFor(f.PackageFamily) ?? string.Empty))
        || (f.IsSvcHost && f.Services.Count > 0 && f.Services.All(_services.Contains));
}
