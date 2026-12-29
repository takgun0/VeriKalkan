using System.Buffers.Binary;
using System.Net;

namespace VeriKalkan.Core.Usage;

/// <summary>
/// Bellek ayırmadan karşılaştırılabilen IP adresi. İndirme sırasında saniyede binlerce ağ olayı
/// geldiği için olay başına <see cref="IPAddress"/> oluşturulmaz. IPv4 adresleri ::ffff:a.b.c.d olarak tutulur.
/// </summary>
public readonly record struct RawAddress(ulong High, ulong Low)
{
    private const ulong MappedPrefix = 0x0000_FFFF_0000_0000;

    /// <param name="bytes">Ağ bayt sırasıyla 4 (IPv4) ya da 16 (IPv6) bayt.</param>
    public static RawAddress From(ReadOnlySpan<byte> bytes) => bytes.Length == 4
        ? new(0, MappedPrefix | BinaryPrimitives.ReadUInt32BigEndian(bytes))
        : new(BinaryPrimitives.ReadUInt64BigEndian(bytes), BinaryPrimitives.ReadUInt64BigEndian(bytes[8..]));

    public static RawAddress From(IPAddress address)
    {
        Span<byte> bytes = stackalloc byte[16];
        address.TryWriteBytes(bytes, out var written);
        return From(bytes[..written]);
    }

    /// <summary><see cref="AddressRules.IsInternet(IPAddress)"/> ile aynı kurallar.</summary>
    public bool IsInternet
    {
        get
        {
            if (High == 0 && (Low & 0xFFFF_FFFF_0000_0000) == MappedPrefix)
            {
                var ip = (uint)Low;
                var first = ip >> 24;
                return !(first is 0 or 10 or 127 or >= 224
                    || (ip & 0xFFC0_0000) == 0x6440_0000    // 100.64.0.0/10
                    || (ip & 0xFFFF_0000) == 0xA9FE_0000    // 169.254.0.0/16
                    || (ip & 0xFFF0_0000) == 0xAC10_0000    // 172.16.0.0/12
                    || (ip & 0xFFFF_0000) == 0xC0A8_0000);  // 192.168.0.0/16
            }

            var top = (ushort)(High >> 48);
            return !((High == 0 && Low <= 1)                // :: ve ::1
                || (top & 0xFFC0) is 0xFE80 or 0xFEC0       // bağlantı yerel, site yerel
                || (top & 0xFF00) == 0xFF00                 // çok noktaya yayın
                || (top & 0xFE00) == 0xFC00);               // fc00::/7 benzersiz yerel
        }
    }
}
