using System.Diagnostics;

namespace VeriKalkan.Core.Network;

/// <summary>Bir Wi-Fi ağını Windows'ta ölçülü bağlantı yapar ya da bunu geri alır.</summary>
public interface IMeteredSetting
{
    /// <returns>Başarılıysa true.</returns>
    Task<bool> SetAsync(string network, bool metered);
}

/// <summary><c>netsh wlan set profileparameter name="…" cost=Fixed|Unrestricted</c> (yönetici gerekir).</summary>
public sealed class NetshMeteredSetting : IMeteredSetting
{
    public async Task<bool> SetAsync(string network, bool metered)
    {
        var psi = new ProcessStartInfo("netsh")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        foreach (var a in new[] { "wlan", "set", "profileparameter", $"name={network}", metered ? "cost=Fixed" : "cost=Unrestricted" })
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

    public Task<bool> SetAsync(string network, bool metered)
    {
        Values[network] = metered;
        return Task.FromResult(true);
    }
}
