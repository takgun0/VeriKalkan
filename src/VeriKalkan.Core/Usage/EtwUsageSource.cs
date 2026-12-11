using System.Collections.Concurrent;
using System.Net;
using Microsoft.Diagnostics.Tracing;
using Microsoft.Diagnostics.Tracing.Parsers;
using Microsoft.Diagnostics.Tracing.Session;

namespace VeriKalkan.Core.Usage;

/// <summary>
/// "Microsoft-Windows-Kernel-Network" ETW sağlayıcısından TCP ve UDP (QUIC dahil) gönderme/alma
/// olaylarını dinler. Yalnızca Wi-Fi adresinden internete giden/gelen trafik sayılır.
/// Ayrıca "Microsoft-Windows-TCPIP" sağlayıcısından yalnızca "bağlantı kurulamadı" olayını alır:
/// güvenlik duvarı bir bağlantıyı reddettiğinde durum kodu ERİŞİM REDDEDİLDİ olur.
/// Yönetici yetkisi gerekir.
/// </summary>
public sealed class EtwUsageSource : IUsageSource
{
    public const string SessionName = "VeriKalkan-Ag";
    private static readonly Guid KernelNetwork = new("7DD42A49-5329-4832-8DFD-43D979153A88");
    private const ulong Ipv4AndIpv6 = 0x10 | 0x20;
    private static readonly Guid TcpIp = new("2F07E2EE-15DB-40F1-90EF-9D7BA282188A");
    private const int TcpConnectTcbFailure = 1034;
    private const long StatusAccessDenied = 0xC0000022;

    // TCPv4 gönder/al, TCPv6 gönder/al, UDPv4 gönder/al, UDPv6 gönder/al
    private static readonly HashSet<int> CountedEvents = [10, 11, 26, 27, 42, 43, 58, 59];

    private readonly ConcurrentDictionary<int, long> _bytes = new();
    private readonly ConcurrentDictionary<int, byte> _blocked = new();
    private readonly WifiAddresses _local = new();
    private readonly string _sessionName;
    private TraceEventSession? _session;
    private Thread? _thread;
    private int _disposed;

    public EtwUsageSource()
        : this(SessionName)
    {
    }

    /// <param name="sessionName">Farklı ad, uygulamayla aynı anda çalışan denemeler içindir.</param>
    public EtwUsageSource(string sessionName) => _sessionName = sessionName;

    public bool IsFake => false;

    /// <summary>Oturum beklenmedik şekilde durursa.</summary>
    public event EventHandler<Exception>? Failed;

    public static bool CanRun => TraceEventSession.IsElevated() == true;

    public void Start()
    {
        // Aynı adlı eski bir oturum (ör. çökme sonrası) varsa durdurulup yeniden açılır.
        _session = new TraceEventSession(_sessionName) { StopOnDispose = true };
        _session.EnableProvider(KernelNetwork, TraceEventLevel.Informational, Ipv4AndIpv6);
        // TCPIP çok olay üretir; Windows tarafında yalnızca tek bir olaya süzülür.
        _session.EnableProvider(TcpIp, TraceEventLevel.Verbose, ulong.MaxValue,
            new TraceEventProviderOptions { EventIDsToEnable = [TcpConnectTcbFailure] });

        var parser = new RegisteredTraceEventParser(_session.Source);
        parser.All += OnEvent;

        _thread = new Thread(() =>
        {
            try
            {
                _session.Source.Process();
            }
            catch (Exception ex)
            {
                Failed?.Invoke(this, ex);
            }
        })
        {
            IsBackground = true,
            Name = "VeriKalkan ağ ölçümü",
        };
        _thread.Start();
    }

    public IReadOnlyDictionary<int, long> Drain()
    {
        var result = new Dictionary<int, long>();
        foreach (var pid in _bytes.Keys)
        {
            if (_bytes.TryRemove(pid, out var bytes) && bytes > 0)
                result[pid] = bytes;
        }
        return result;
    }

    public IReadOnlyCollection<int> DrainBlockedAttempts()
    {
        var result = new List<int>();
        foreach (var pid in _blocked.Keys)
        {
            if (_blocked.TryRemove(pid, out _))
                result.Add(pid);
        }
        return result;
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 1)
            return;
        _session?.Dispose();
        _local.Dispose();
    }

    private void OnEvent(TraceEvent e)
    {
        if (e.ProviderGuid == TcpIp)
        {
            OnConnectFailure(e);
            return;
        }
        if (!CountedEvents.Contains((int)e.ID))
            return;
        try
        {
            var source = ToAddress(e.PayloadByName("saddr"));
            var dest = ToAddress(e.PayloadByName("daddr"));
            if (source is null || dest is null || !Counts(source, dest))
                return;

            var pid = Convert.ToInt32(e.PayloadByName("PID"));
            var size = Convert.ToInt64(e.PayloadByName("size"));
            if (size > 0)
                _bytes.AddOrUpdate(pid, size, (_, total) => total + size);
        }
        catch (Exception ex) when (ex is FormatException or InvalidCastException or OverflowException)
        {
        }
    }

    private void OnConnectFailure(TraceEvent e)
    {
        if ((int)e.ID != TcpConnectTcbFailure)
            return;
        try
        {
            if (Convert.ToInt64(e.PayloadByName("Status")) != StatusAccessDenied)
                return;
            var remote = FromSockAddr(e.PayloadByName("RemoteAddress") as byte[]);
            if (remote is null || !AddressRules.IsInternet(remote))
                return;
            var pid = Convert.ToInt32(e.PayloadByName("ProcessId"));
            if (pid > 4)
                _blocked[pid] = 0;
        }
        catch (Exception ex) when (ex is FormatException or InvalidCastException or OverflowException)
        {
        }
    }

    /// <summary>SOCKADDR_IN / SOCKADDR_IN6 ya da çıplak 4/16 baytlık adres.</summary>
    internal static IPAddress? FromSockAddr(byte[]? data)
    {
        if (data is null)
            return null;
        if (data.Length == 4)
            return new IPAddress(data);
        // Önce adres ailesine bak: SOCKADDR_IN de 16 bayttır, çıplak IPv6 ile karışmasın.
        var family = data.Length >= 8 ? BitConverter.ToUInt16(data, 0) : (ushort)0;
        return family switch
        {
            2 => new IPAddress(data.AsSpan(4, 4)),
            23 when data.Length >= 24 => new IPAddress(data.AsSpan(8, 16)),
            _ when data.Length == 16 => new IPAddress(data),
            _ => null,
        };
    }

    /// <summary>Uçlardan biri Wi-Fi adresimiz, diğeri internette olmalı (yön fark etmez).</summary>
    private bool Counts(IPAddress a, IPAddress b) =>
        (_local.Contains(a) && AddressRules.IsInternet(b)) || (_local.Contains(b) && AddressRules.IsInternet(a));

    internal static IPAddress? ToAddress(object? value) => value switch
    {
        IPAddress ip => ip,
        byte[] { Length: 4 or 16 } bytes => new IPAddress(bytes),
        uint u => new IPAddress(BitConverter.GetBytes(u)),
        int i => new IPAddress(BitConverter.GetBytes(i)),
        long l => new IPAddress(BitConverter.GetBytes((uint)l)),
        string s when IPAddress.TryParse(s, out var parsed) => parsed,
        _ => null,
    };
}
