namespace VeriKalkan.Core.Network;

/// <summary>
/// Wi-Fi adı karşılaştırması. Bazı telefonların hotspot adı boşlukla biter; ekranda aynı görünen
/// "Telefonum" ve "Telefonum " kullanıcı için aynı ağdır.
/// </summary>
public static class WifiName
{
    public static bool Same(string? a, string? b) =>
        a is not null && b is not null && a.AsSpan().Trim().Equals(b.AsSpan().Trim(), StringComparison.OrdinalIgnoreCase);
}
