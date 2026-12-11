using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace VeriKalkan.App.Services;

/// <summary>Tepsi simgesini çizer: mod açıkken yeşil, kapalıyken gri kalkan.</summary>
public static class TrayIconFactory
{
    private const int Size = 32;

    // Fluent "ShieldCheckmark" benzeri kalkan ve tik.
    private static readonly Geometry Shield = Geometry.Parse(
        "M16,2.5 C12.2,5.3 8.4,6.6 4.5,6.9 L4.5,15 C4.5,22 9.2,26.8 16,29.5 C22.8,26.8 27.5,22 27.5,15 L27.5,6.9 C23.6,6.6 19.8,5.3 16,2.5 Z");

    private static readonly Geometry Check = Geometry.Parse("M10.5,16.2 L14.3,20 L21.8,12.3");

    public static System.Drawing.Icon Create(bool on)
    {
        var color = on ? Color.FromRgb(0x16, 0xA3, 0x4A) : Color.FromRgb(0x8A, 0x8A, 0x8A);
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            var fill = new SolidColorBrush(color);
            dc.DrawGeometry(fill, new Pen(Brushes.White, 1.2), Shield);
            var pen = new Pen(Brushes.White, 3) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
            dc.DrawGeometry(null, pen, Check);
        }

        var bitmap = new RenderTargetBitmap(Size, Size, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var png = new MemoryStream();
        encoder.Save(png);
        return new System.Drawing.Icon(new MemoryStream(WrapPngInIco(png.ToArray())));
    }

    /// <summary>PNG'yi tek görüntülü bir ICO dosyasına sarar (Windows Vista'dan beri desteklenir).</summary>
    private static byte[] WrapPngInIco(byte[] png)
    {
        using var ms = new MemoryStream();
        using var w = new BinaryWriter(ms);
        w.Write((short)0); // ayrılmış
        w.Write((short)1); // simge
        w.Write((short)1); // görüntü sayısı
        w.Write((byte)Size);
        w.Write((byte)Size);
        w.Write((byte)0); // renk paleti yok
        w.Write((byte)0);
        w.Write((short)1); // düzlem
        w.Write((short)32); // bit derinliği
        w.Write(png.Length);
        w.Write(6 + 16); // verinin başladığı yer
        w.Write(png);
        w.Flush();
        return ms.ToArray();
    }
}
