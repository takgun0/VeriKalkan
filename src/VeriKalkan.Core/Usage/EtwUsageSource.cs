using System.Collections.Concurrent;
using System.Net;
using Microsoft.Diagnostics.Tracing;
using Microsoft.Diagnostics.Tracing.Parsers;
using Microsoft.Diagnostics.Tracing.Session;

namespace VeriKalkan.Core.Usage;

/// <summary>
/// "Microsoft-Windows-Kernel-Network" ETW sağlayıcısından TCP ve UDP (QUIC dahil) gönderme/alma
/// olaylarını dinler. Yalnızca Wi-Fi adresinden internete giden/gelen trafik sayılır.
/// Yönetici yetkisi gerekir.
/// </summary>
public sealed class EtwUsageSource : IUsageSource
{
    public const string SessionName = "VeriKalkan-Ag";
    private static readonly Guid KernelNetwork = new("7DD42A49-5329-4832-8DFD-43D979153A88");
    private const ulong Ipv4AndIpv6 = 0x10 | 0x20;

    // TCPv4 gönder/al, TCPv6 gönder/al, UDPv4 gönder/al, UDPv6 gönder/al
    private static readonly HashSet<int> CountedEvents = [10, 11, 26, 27, 42, 43, 58, 59];

    private readonly ConcurrentDictionary<int, long> _bytes = new();
    private readonly WifiAddresses _local = new();
    private TraceEventSession? _session;
    private Thread? _thread;
    private int _disposed;

    public bool IsFake => false;

    /// <summary>Oturum beklenmedik şekilde durursa.</summary>
    public event EventHandler<Exception>? Failed;

    public static bool CanRun => TraceEventSession.IsElevated() == true;

    public void Start()
    {
        // Aynı adlı eski bir oturum (ör. çökme sonrası) varsa durdurulup yeniden açılır.
        _session = new TraceEventSession(SessionName) { StopOnDispose = true };
        _session.EnableProvider(KernelNetwork, TraceEventLevel.Informational, Ipv4AndIpv6);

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

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 1)
            return;
        _session?.Dispose();
        _local.Dispose();
    }

    private void OnEvent(TraceEvent e)
    {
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
