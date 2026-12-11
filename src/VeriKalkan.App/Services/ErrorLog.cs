using System.IO;
using VeriKalkan.Core.Storage;

namespace VeriKalkan.App.Services;

/// <summary>
/// Beklenmeyen hataları %AppData%\VeriKalkan\hata.log dosyasına yazar.
/// Kullanıcıya gösterilmez; sorun bildirirken bu dosya paylaşılabilir.
/// </summary>
internal static class ErrorLog
{
    private const long MaxSize = 512 * 1024;

    public static void Write(Exception ex)
    {
        try
        {
            var path = Path.Combine(JsonStore.DefaultDirectory, "hata.log");
            Directory.CreateDirectory(JsonStore.DefaultDirectory);
            if (File.Exists(path) && new FileInfo(path).Length > MaxSize)
                File.Delete(path);
            File.AppendAllText(path, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {ex}{Environment.NewLine}{Environment.NewLine}");
        }
        catch
        {
            // Hata kaydı yazılamazsa yapacak bir şey yok; uygulamayı düşürme.
        }
    }
}
