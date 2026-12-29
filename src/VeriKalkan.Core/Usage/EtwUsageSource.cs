using System.Buffers.Binary;
using System.Runtime.InteropServices;
using Microsoft.Diagnostics.Tracing;
using Microsoft.Diagnostics.Tracing.Session;

namespace VeriKalkan.Core.Usage;

/// <summary>
/// "Microsoft-Windows-Kernel-Network" ETW sağlayıcısından TCP ve UDP (QUIC dahil) gönderme/alma
/// olaylarını dinler. Yalnızca Wi-Fi adresinden internete giden/gelen trafik sayılır.
/// Ayrıca "Microsoft-Windows-TCPIP" sağlayıcısından yalnızca "bağlantı kurulamadı" olayını alır:
/// güvenlik duvarı bir bağlantıyı reddettiğinde durum kodu ERİŞİM REDDEDİLDİ olur.
/// Yönetici yetkisi gerekir.
///
/// İndirme sırasında her paket için olay gelir; bu yüzden olaylar kütüphanenin genel (yavaş ve bellek
/// harcayan) çözümleyicisiyle değil, doğrudan ham baytlardan okunur.
/// </summary>
public sealed class EtwUsageSource : IUsageSource
{
    public const string SessionName = "VeriKalkan-Ag";
    private static readonly Guid KernelNetwork = new("7DD42A49-5329-4832-8DFD-43D979153A88");
    private const ulong Ipv4AndIpv6 = 0x10 | 0x20;
    private static readonly Guid TcpIp = new("2F07E2EE-15DB-40F1-90EF-9D7BA282188A");
    private const int TcpConnectTcbFailure = 1034;
    private const uint StatusAccessDenied = 0xC0000022;
    private const int BufferSizeMb = 16;

    // TCPv4 gönder/al, TCPv6 gönder/al, UDPv4 gönder/al, UDPv6 gönder/al
    private static readonly int[] CountedEvents = [10, 11, 26, 27, 42, 43, 58, 59];

    private static readonly Dictionary<int, long> Nothing = [];

    private readonly object _gate = new();
    private Dictionary<int, long> _bytes = [];
    private HashSet<int> _blocked = [];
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
        _session = new TraceEventSession(_sessionName) { StopOnDispose = true, BufferSizeMB = BufferSizeMb };
        // Windows tarafında yalnızca gereken olaylara süzülür.
        _session.EnableProvider(KernelNetwork, TraceEventLevel.Informational, Ipv4AndIpv6,
            new TraceEventProviderOptions { EventIDsToEnable = CountedEvents });
        _session.EnableProvider(TcpIp, TraceEventLevel.Verbose, ulong.MaxValue,
            new TraceEventProviderOptions { EventIDsToEnable = [TcpConnectTcbFailure] });

        _session.Source.AllEvents += OnEvent;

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
        lock (_gate)
        {
            if (_bytes.Count == 0)
                return Nothing;
            var result = _bytes;
            _bytes = [];
            return result;
        }
    }

    public IReadOnlyCollection<int> DrainBlockedAttempts()
    {
        lock (_gate)
        {
            if (_blocked.Count == 0)
                return [];
            var result = _blocked;
            _blocked = [];
            return result;
        }
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 1)
            return;
        _session?.Dispose();
        _local.Dispose();
    }

    private unsafe void OnEvent(TraceEvent e)
    {
        var data = new ReadOnlySpan<byte>((void*)e.DataStart, e.EventDataLength);
        if (e.ProviderGuid == KernelNetwork)
        {
            if (!_local.IsEmpty
                && TryDecodeTransfer((int)e.ID, data, out var t)
                && t.Size > 0
                && Counts(t.Source, t.Destination))
            {
                lock (_gate)
                    CollectionsMarshal.GetValueRefOrAddDefault(_bytes, t.Pid, out _) += t.Size;
            }
        }
        else if (e.ProviderGuid == TcpIp
            && (int)e.ID == TcpConnectTcbFailure
            && TryDecodeRefusedConnect(data, out var pid, out var remote)
            && pid > 4
            && remote.IsInternet)
        {
            lock (_gate)
                _blocked.Add(pid);
        }
    }

    internal readonly record struct Transfer(int Pid, long Size, RawAddress Source, RawAddress Destination);

    /// <summary>Olay düzeni: PID (4), boyut (4), hedef adres, kaynak adres (4 ya da 16 bayt), portlar…</summary>
    internal static bool TryDecodeTransfer(int id, ReadOnlySpan<byte> data, out Transfer transfer)
    {
        var length = id switch
        {
            10 or 11 or 42 or 43 => 4,
            26 or 27 or 58 or 59 => 16,
            _ => 0,
        };
        if (length == 0 || data.Length < 8 + 2 * length)
        {
            transfer = default;
            return false;
        }
        transfer = new(
            BinaryPrimitives.ReadInt32LittleEndian(data),
            BinaryPrimitives.ReadUInt32LittleEndian(data[4..]),
            Source: RawAddress.From(data.Slice(8 + length, length)),
            Destination: RawAddress.From(data.Slice(8, length)));
        return true;
    }

    /// <summary>
    /// Olay düzeni: yerel adres uzunluğu (4) + SOCKADDR, uzak adres uzunluğu (4) + SOCKADDR, durum (4), PID (4)…
    /// Yalnızca güvenlik duvarının reddettiği bağlantılar için true döner.
    /// </summary>
    internal static bool TryDecodeRefusedConnect(ReadOnlySpan<byte> data, out int pid, out RawAddress remote)
    {
        pid = 0;
        remote = default;
        if (!TryReadBlock(ref data, out _) || !TryReadBlock(ref data, out var address) || data.Length < 8)
            return false;
        if (BinaryPrimitives.ReadUInt32LittleEndian(data) != StatusAccessDenied || FromSockAddr(address) is not { } parsed)
            return false;
        pid = BinaryPrimitives.ReadInt32LittleEndian(data[4..]);
        remote = parsed;
        return true;
    }

    private static bool TryReadBlock(ref ReadOnlySpan<byte> data, out ReadOnlySpan<byte> block)
    {
        block = default;
        if (data.Length < 4)
            return false;
        var length = BinaryPrimitives.ReadUInt32LittleEndian(data);
        if (length > data.Length - 4)
            return false;
        block = data.Slice(4, (int)length);
        data = data[(4 + (int)length)..];
        return true;
    }

    /// <summary>SOCKADDR_IN / SOCKADDR_IN6 ya da çıplak 4/16 baytlık adres.</summary>
    internal static RawAddress? FromSockAddr(ReadOnlySpan<byte> data)
    {
        if (data.Length == 4)
            return RawAddress.From(data);
        // Önce adres ailesine bak: SOCKADDR_IN de 16 bayttır, çıplak IPv6 ile karışmasın.
        var family = data.Length >= 8 ? BinaryPrimitives.ReadUInt16LittleEndian(data) : (ushort)0;
        return family switch
        {
            2 => RawAddress.From(data.Slice(4, 4)),
            23 when data.Length >= 24 => RawAddress.From(data.Slice(8, 16)),
            _ when data.Length == 16 => RawAddress.From(data),
            _ => null,
        };
    }

    /// <summary>Uçlardan biri Wi-Fi adresimiz, diğeri internette olmalı (yön fark etmez).</summary>
    private bool Counts(RawAddress a, RawAddress b) =>
        (_local.Contains(a) && b.IsInternet) || (_local.Contains(b) && a.IsInternet);
}
