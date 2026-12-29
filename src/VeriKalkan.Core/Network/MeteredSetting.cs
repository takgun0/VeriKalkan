using System.Diagnostics;
using Windows.Networking.Connectivity;

namespace VeriKalkan.Core.Network;

/// <summary>Windows'ta kayıtlı bir Wi-Fi profili.</summary>
/// <param name="Name">Profilin tam adı. Başında ya da sonunda boşluk olabilir ("Telefonum " gibi).</param>
public sealed record WifiProfile(string Name, bool IsMetered);

/// <summary>Bir Wi-Fi ağını Windows'ta ölçülü bağlantı yapar ya da bunu geri alır.</summary>
public interface IMeteredSetting
{
    /// <summary>
    /// Bu ada sahip kayıtlı profiller. Uygulama adları kenar boşlukları olmadan gösterir ama Windows
    /// "Telefonum" ile "Telefonum " ağlarını ayrı tutar; ayar doğru profile yazılsın diye tam adlar gerekir.
    /// </summary>
    IReadOnlyList<WifiProfile> Find(string network);

    /// <param name="profile">Profilin tam adı (<see cref="Find"/> sonucundan).</param>
    /// <returns>Başarılıysa true.</returns>
    Task<bool> SetAsync(string profile, bool metered);
}

/// <summary><c>netsh wlan set profileparameter name="…" cost=Fixed|Unrestricted</c> (yönetici gerekir).</summary>
public sealed class NetshMeteredSetting : IMeteredSetting
{
    public IReadOnlyList<WifiProfile> Find(string network)
    {
        try
        {
            return NetworkInformation.GetConnectionProfiles()
                .Where(p => p.IsWlanConnectionProfile && WifiName.Same(p.ProfileName, network))
                .Select(p => new WifiProfile(p.ProfileName, p.GetConnectionCost().NetworkCostType is NetworkCostType.Fixed or NetworkCostType.Variable))
                .DistinctBy(p => p.Name, StringComparer.Ordinal)
                .ToList();
        }
        catch (Exception)
        {
            return [];
        }
    }

    public async Task<bool> SetAsync(string profile, bool metered)
    {
        var psi = new ProcessStartInfo("netsh")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        foreach (var a in new[] { "wlan", "set", "profileparameter", $"name={profile}", metered ? "cost=Fixed" : "cost=Unrestricted" })
            psi.ArgumentList.Add(a);
        using var process = Process.Start(psi);
        if (process is null)
            return false;
        await process.StandardOutput.ReadToEndAsync();
        await process.WaitForExitAsync();
        return process.ExitCode == 0;
    }
}

/// <summary>Deneme modu: yalnızca hatırlar, Windows'a dokunmaz.</summary>
public sealed class FakeMeteredSetting : IMeteredSetting
{
    public Dictionary<string, bool> Values { get; } = [];

    public IReadOnlyList<WifiProfile> Find(string network)
    {
        var known = Values.Where(v => WifiName.Same(v.Key, network)).Select(v => new WifiProfile(v.Key, v.Value)).ToList();
        return known.Count > 0 ? known : [new WifiProfile(network, false)];
    }

    public Task<bool> SetAsync(string profile, bool metered)
    {
        Values[profile] = metered;
        return Task.FromResult(true);
    }
}
