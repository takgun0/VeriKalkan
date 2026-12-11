using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace VeriKalkan.App.Services;

/// <summary>
/// Tepsi simgesi: uygulama simgesinin kendisi (mod açık) ya da gri hali (mod kapalı).
/// Ekran ölçeğine uygun boyuttaki kare seçilir ki simge bulanık görünmesin.
/// </summary>
public static class TrayIconFactory
{
    private static readonly Uri IconUri = new("pack://application:,,,/Assets/VeriKalkan.ico");

    public static System.Drawing.Icon Create(bool on)
    {
        var size = (int)Math.Round(16 * DpiScale());
        var frame = PickFrame(size);
        var pixels = ToBgra(frame, size);
        if (!on)
            Desaturate(pixels);

        var bitmap = BitmapSource.Create(size, size, 96, 96, PixelFormats.Bgra32, null, pixels, size * 4);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var png = new MemoryStream();
        encoder.Save(png);
        return new System.Drawing.Icon(new MemoryStream(WrapPngInIco(png.ToArray(), size)));
    }

    private static double DpiScale()
    {
        try
        {
            using var g = System.Drawing.Graphics.FromHwnd(IntPtr.Zero);
            return Math.Clamp(g.DpiX / 96.0, 1, 4);
        }
        catch (Exception)
        {
            return 1;
        }
    }

    /// <summary>İstenen boyuta eşit ya da ondan büyük en küçük kare (yoksa en büyüğü).</summary>
    private static BitmapSource PickFrame(int size)
    {
        var stream = Application.GetResourceStream(IconUri)!.Stream;
        var decoder = new IconBitmapDecoder(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
        var frames = decoder.Frames.OrderBy(f => f.PixelWidth).ToList();
        return frames.FirstOrDefault(f => f.PixelWidth >= size) ?? frames[^1];
    }

    private static byte[] ToBgra(BitmapSource source, int size)
    {
        BitmapSource scaled = source.PixelWidth == size
            ? source
            : new TransformedBitmap(source, new ScaleTransform((double)size / source.PixelWidth, (double)size / source.PixelHeight));
        var converted = new FormatConvertedBitmap(scaled, PixelFormats.Bgra32, null, 0);
        var pixels = new byte[size * size * 4];
        converted.CopyPixels(pixels, size * 4, 0);
        return pixels;
    }

    /// <summary>Saydamlığı koruyarak griye çevirir.</summary>
    private static void Desaturate(byte[] bgra)
    {
        for (var i = 0; i < bgra.Length; i += 4)
        {
            var gray = (byte)Math.Clamp(0.30 * bgra[i + 2] + 0.59 * bgra[i + 1] + 0.11 * bgra[i] + 25, 0, 255);
            bgra[i] = bgra[i + 1] = bgra[i + 2] = gray;
        }
    }

    /// <summary>PNG'yi tek görüntülü bir ICO dosyasına sarar (Windows Vista'dan beri desteklenir).</summary>
    private static byte[] WrapPngInIco(byte[] png, int size)
    {
        using var ms = new MemoryStream();
        using var w = new BinaryWriter(ms);
        w.Write((short)0);
        w.Write((short)1);
        w.Write((short)1);
        w.Write((byte)(size >= 256 ? 0 : size));
        w.Write((byte)(size >= 256 ? 0 : size));
        w.Write((byte)0);
        w.Write((byte)0);
        w.Write((short)1);
        w.Write((short)32);
        w.Write(png.Length);
        w.Write(6 + 16);
        w.Write(png);
        w.Flush();
        return ms.ToArray();
    }
}
