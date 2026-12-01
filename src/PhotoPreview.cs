using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using PixelFormats = System.Windows.Media.PixelFormats;
using System.Windows.Media.Imaging;

namespace SimpleFileRenamer;

internal static class PhotoPreview
{
    // WIC selects the codec from the file contents, even after an extension change.
    internal static Bitmap? Read(string path, Size bounds)
    {
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete);
            var decoder = BitmapDecoder.Create(stream, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None);
            var frame = decoder.Frames[0];
            int orientation = ReadOrientation(frame);
            bool portraitRotation = orientation >= 5;
            int width = portraitRotation ? bounds.Height : bounds.Width;
            int height = portraitRotation ? bounds.Width : bounds.Height;
            double scale = Math.Min(1, Math.Min((double)width / frame.PixelWidth, (double)height / frame.PixelHeight));

            // Ask the codec for the display resolution before copying any pixels.
            stream.Position = 0;
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.StreamSource = stream;
            image.DecodePixelWidth = Math.Max(1, (int)Math.Round(frame.PixelWidth * scale));
            image.DecodePixelHeight = Math.Max(1, (int)Math.Round(frame.PixelHeight * scale));
            image.EndInit();
            var pixels = new FormatConvertedBitmap(image, PixelFormats.Pbgra32, null, 0);
            var bitmap = new Bitmap(pixels.PixelWidth, pixels.PixelHeight, PixelFormat.Format32bppPArgb);
            try
            {
                var rect = new Rectangle(Point.Empty, bitmap.Size);
                var data = bitmap.LockBits(rect, ImageLockMode.WriteOnly, bitmap.PixelFormat);
                try { pixels.CopyPixels(System.Windows.Int32Rect.Empty, data.Scan0, data.Stride * data.Height, data.Stride); }
                finally { bitmap.UnlockBits(data); }
                bitmap.RotateFlip(orientation switch
                {
                    2 => RotateFlipType.RotateNoneFlipX, 3 => RotateFlipType.Rotate180FlipNone,
                    4 => RotateFlipType.RotateNoneFlipY, 5 => RotateFlipType.Rotate90FlipX,
                    6 => RotateFlipType.Rotate90FlipNone, 7 => RotateFlipType.Rotate270FlipX,
                    8 => RotateFlipType.Rotate270FlipNone, _ => RotateFlipType.RotateNoneFlipNone
                });
                return bitmap;
            }
            catch { bitmap.Dispose(); throw; }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or FormatException or
            NotSupportedException or COMException or ArgumentException or InvalidOperationException or OverflowException or OutOfMemoryException)
        {
            return null;
        }
    }

    private static int ReadOrientation(BitmapFrame frame)
    {
        try
        {
            if (frame.Metadata is BitmapMetadata meta)
            {
                foreach (string key in new[] { "/app1/ifd/{ushort=274}", "/ifd/{ushort=274}" })
                    if (meta.GetQuery(key) is ushort value && value is >= 1 and <= 8) return value;
            }
        }
        catch (Exception ex) when (ex is NotSupportedException or FormatException or COMException or ArgumentException) { }
        return 1;
    }
}

internal sealed class PhotoWindow : Form
{
    private readonly PictureBox picture = new() { Dock = DockStyle.Fill, SizeMode = PictureBoxSizeMode.Zoom };
    private readonly Label message = new() { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter,
        Text = UiText.LoadingImage.Value, ForeColor = Color.White, BackColor = Color.Transparent };

    internal PhotoWindow(string path)
    {
        Text = UiText.PhotoTitle.Format(Path.GetFileName(path));
        StartPosition = FormStartPosition.CenterParent;
        Size area = Screen.FromPoint(Cursor.Position).WorkingArea.Size;
        Size = new Size(Math.Min(1000, area.Width * 9 / 10), Math.Min(780, area.Height * 9 / 10));
        BackColor = Color.FromArgb(32, 33, 36);
        KeyPreview = true;
        Controls.Add(picture);
        picture.Controls.Add(message);
        KeyDown += (_, e) => { if (e.KeyCode == Keys.Escape) Close(); };
        Shown += async (_, _) =>
        {
            var bounds = new Size(Math.Clamp(area.Width, 300, 3840), Math.Clamp(area.Height, 300, 3840));
            var image = await Task.Run(() => PhotoPreview.Read(path, bounds));
            if (IsDisposed || Disposing) { image?.Dispose(); return; }
            picture.Image = image;
            if (image is null) message.Text = UiText.NoImage.Value;
            else
            {
                message.Visible = false;
                picture.AccessibleName = UiText.ImageDescription.Format(Path.GetFileName(path));
            }
        };
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { picture.Image?.Dispose(); picture.Image = null; }
        base.Dispose(disposing);
    }
}
