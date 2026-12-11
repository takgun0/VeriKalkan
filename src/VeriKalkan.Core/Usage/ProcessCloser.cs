using System.Diagnostics;

namespace VeriKalkan.Core.Usage;

/// <summary>Bir uygulamanın tüm süreçlerini bulup sonlandırır.</summary>
public static class ProcessCloser
{
    /// <summary>
    /// Anahtarı <paramref name="key"/> olan uygulamanın çalışan süreçleri. Her süreç önbellek
    /// kullanılmadan yeniden çözülür ki yeniden kullanılmış bir PID yüzünden yanlış süreç kapanmasın.
    /// </summary>
    public static IReadOnlyList<int> FindProcesses(string key, IProcessResolver resolver) =>
        Process.GetProcesses()
            .Select(p => p.Id)
            .Where(pid => resolver.Resolve(pid, fresh: true) is { CanClose: true } id && id.Key == key)
            .ToList();

    /// <returns>Kapatılamayan süreç sayısı.</returns>
    public static int Close(string key, IProcessResolver resolver)
    {
        var failed = 0;
        foreach (var pid in FindProcesses(key, resolver))
        {
            try
            {
                using var process = Process.GetProcessById(pid);
                process.Kill();
            }
            catch (ArgumentException)
            {
                // Bu arada kendiliğinden kapandı.
            }
            catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception)
            {
                failed++;
            }
        }
        return failed;
    }
}
