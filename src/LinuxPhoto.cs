#if !WINDOWS
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace SimpleFileRenamer;

internal static class LinuxPhoto
{
    private const string Pixbuf = "libgdk_pixbuf-2.0.so.0";
    [DllImport(Pixbuf)] private static extern nint gdk_pixbuf_new_from_file_at_scale(
        [MarshalAs(UnmanagedType.LPUTF8Str)] string path, int width, int height, int keepAspect, nint error);
    [DllImport(Pixbuf)] private static extern nint gdk_pixbuf_apply_embedded_orientation(nint image);
    [DllImport(Pixbuf)] private static extern int gdk_pixbuf_get_width(nint image);
    [DllImport(Pixbuf)] private static extern int gdk_pixbuf_get_height(nint image);
    [DllImport(Pixbuf)] private static extern int gdk_pixbuf_get_rowstride(nint image);
    [DllImport(Pixbuf)] private static extern int gdk_pixbuf_get_has_alpha(nint image);
    [DllImport(Pixbuf)] private static extern nint gdk_pixbuf_add_alpha(nint image, int substitute, byte red, byte green, byte blue);
    [DllImport(Pixbuf)] private static extern nint gdk_pixbuf_get_pixels(nint image);
    [DllImport("libgobject-2.0.so.0")] private static extern void g_object_unref(nint image);

    internal static Bitmap? Read(string path, int size)
    {
        nint source = gdk_pixbuf_new_from_file_at_scale(path, size, size, 1, 0);
        if (source == 0) return null;
        nint oriented = 0, withAlpha = 0;
        try
        {
            oriented = gdk_pixbuf_apply_embedded_orientation(source);
            if (oriented == 0) return null;
            nint rgba = oriented;
            if (gdk_pixbuf_get_has_alpha(oriented) == 0)
                rgba = withAlpha = gdk_pixbuf_add_alpha(oriented, 0, 0, 0, 0);
            if (rgba == 0) return null;
            var bounds = new PixelSize(gdk_pixbuf_get_width(rgba), gdk_pixbuf_get_height(rgba));
            return new Bitmap(PixelFormat.Rgba8888, AlphaFormat.Unpremul, gdk_pixbuf_get_pixels(rgba),
                bounds, new Vector(96, 96), gdk_pixbuf_get_rowstride(rgba));
        }
        finally
        {
            if (withAlpha != 0) g_object_unref(withAlpha);
            if (oriented != 0) g_object_unref(oriented);
            g_object_unref(source);
        }
    }
}
#endif
