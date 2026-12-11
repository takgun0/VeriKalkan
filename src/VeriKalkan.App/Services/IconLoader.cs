using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using VeriKalkan.Core.Apps;
using VeriKalkan.Core.Storage;

namespace VeriKalkan.App.Services;

/// <summary>
/// Uygulama ikonlarını yükler ve %AppData%\VeriKalkan\icons altında önbellekler;
/// böylece liste her açılışta hızlı dolar. Arka plan iş parçacığında çağrılabilir (sonuç dondurulur).
/// </summary>
public static class IconLoader
{
    private static readonly string CacheDir = Path.Combine(JsonStore.DefaultDirectory, "icons");

    public static ImageSource? Load(AppInfo app)
    {
        try
        {
            var cached = Path.Combine(CacheDir, Key(app) + ".png");
            if (File.Exists(cached))
                return FromFile(cached);

            var source = app.Kind == AppKind.Store ? FromFile(app.LogoPath) : FromExe(app.ExePath);
            if (source is not null)
                SavePng(source, cached);
            return source;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or COMException)
        {
            return null;
        }
    }

    public static void ClearCache()
    {
        try
        {
            if (Directory.Exists(CacheDir))
                Directory.Delete(CacheDir, recursive: true);
        }
        catch (IOException)
        {
        }
    }

    private static BitmapSource? FromFile(string? path)
    {
        if (path is null || !File.Exists(path))
            return null;
        var image = new BitmapImage();
        image.BeginInit();
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.DecodePixelWidth = 64;
        image.UriSource = new Uri(path);
        image.EndInit();
        image.Freeze();
        return image;
    }

    private static BitmapSource? FromExe(string? exe)
    {
        if (exe is null || !File.Exists(exe))
            return null;
        var info = new ShFileInfo();
        if (SHGetFileInfoW(exe, 0, ref info, (uint)Marshal.SizeOf<ShFileInfo>(), ShgfiIcon | ShgfiLargeIcon) == IntPtr.Zero
            || info.hIcon == IntPtr.Zero)
            return null;
        try
        {
            var source = Imaging.CreateBitmapSourceFromHIcon(info.hIcon, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
            source.Freeze();
            return source;
        }
        finally
        {
            DestroyIcon(info.hIcon);
        }
    }

    private static void SavePng(BitmapSource source, string path)
    {
        Directory.CreateDirectory(CacheDir);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(source));
        using var stream = File.Create(path);
        encoder.Save(stream);
    }

    private static string Key(AppInfo app) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(app.Id)))[..16];

    private const uint ShgfiIcon = 0x100;
    private const uint ShgfiLargeIcon = 0x0;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct ShFileInfo
    {
        public IntPtr hIcon;
        public int iIcon;
        public uint dwAttributes;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
        public string szDisplayName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)]
        public string szTypeName;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr SHGetFileInfoW(string path, uint attributes, ref ShFileInfo info, uint size, uint flags);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyIcon(IntPtr icon);
}
