using System.Globalization;

namespace VeriKalkan.Core.Usage;

/// <summary>Byte değerlerini "850 KB", "12,4 MB", "1,25 GB" gibi okunur metne çevirir.</summary>
public static class ByteFormatter
{
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    public const long KB = 1024;
    public const long MB = KB * 1024;
    public const long GB = MB * 1024;

    public static string Format(long bytes)
    {
        if (bytes < 0)
            bytes = 0;

        return bytes switch
        {
            < KB => $"{bytes} B",
            < MB => $"{Math.Round(bytes / (double)KB)} KB",
            < 10 * MB => (bytes / (double)MB).ToString("0.#", Turkish) + " MB",
            < GB => $"{Math.Round(bytes / (double)MB)} MB",
            _ => (bytes / (double)GB).ToString("0.##", Turkish) + " GB",
        };
    }

    public static long FromGigabytes(double gb) => (long)(gb * GB);
}
