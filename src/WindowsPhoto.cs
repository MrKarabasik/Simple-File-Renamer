#if WINDOWS
using System.Runtime.InteropServices;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Bitmap = Avalonia.Media.Imaging.Bitmap;

namespace SimpleFileRenamer;

internal static class WindowsPhoto
{
    internal static Bitmap Read(string path, int size)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        var decoder = BitmapDecoder.Create(stream, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None);
        var frame = decoder.Frames[0];
        int orientation = 1;
        try
        {
            if (frame.Metadata is BitmapMetadata meta)
                foreach (string key in new[] { "/app1/ifd/{ushort=274}", "/ifd/{ushort=274}" })
                    if (meta.GetQuery(key) is ushort o && o is >= 1 and <= 8) { orientation = o; break; }
        }
        catch (Exception ex) when (ex is COMException or NotSupportedException or FormatException or ArgumentException) { }

        stream.Position = 0;
        var image = new BitmapImage();
        image.BeginInit();
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.StreamSource = stream;
        if (frame.PixelWidth >= frame.PixelHeight) image.DecodePixelWidth = Math.Min(size, frame.PixelWidth);
        else image.DecodePixelHeight = Math.Min(size, frame.PixelHeight);
        image.EndInit();
        var matrix = orientation switch
        {
            2 => new Matrix(-1,0,0,1,0,0), 3 => new Matrix(-1,0,0,-1,0,0),
            4 => new Matrix(1,0,0,-1,0,0), 5 => new Matrix(0,1,1,0,0,0),
            6 => new Matrix(0,1,-1,0,0,0), 7 => new Matrix(0,-1,-1,0,0,0),
            8 => new Matrix(0,-1,1,0,0,0), _ => Matrix.Identity
        };
        BitmapSource output = matrix.IsIdentity ? image : new TransformedBitmap(image, new MatrixTransform(matrix));
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(output));
        using var png = new MemoryStream();
        encoder.Save(png);
        png.Position = 0;
        return new Bitmap(png);
    }
}
#endif
