using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;

namespace SimpleFileRenamer;

internal static class PhotoPreview
{
    private static readonly SemaphoreSlim Workers = new(3);

    internal static async Task<Bitmap?> ReadAsync(string path, int size, CancellationToken token)
    {
        await Workers.WaitAsync(token);
        try
        {
            return await Task.Run(() =>
            {
                token.ThrowIfCancellationRequested();
                try
                {
#if WINDOWS
                    return WindowsPhoto.Read(path, size);
#else
                    if (OperatingSystem.IsLinux())
                    {
                        try { return LinuxPhoto.Read(path, size); }
                        catch (DllNotFoundException) { /* Minimal desktops may only have Skia's built-in codecs. */ }
                    }
                    using var stream = File.OpenRead(path);
                    return Bitmap.DecodeToWidth(stream, size);
#endif
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or
                    FormatException or NotSupportedException or COMException or InvalidOperationException or OverflowException or OutOfMemoryException)
                {
                    return null;
                }
            }, token);
        }
        finally { Workers.Release(); }
    }
}

public sealed class PhotoImage : Image
{
    public static readonly StyledProperty<string?> FilePathProperty =
        AvaloniaProperty.Register<PhotoImage, string?>(nameof(FilePath));
    public string? FilePath { get => GetValue(FilePathProperty); set => SetValue(FilePathProperty, value); }
    private CancellationTokenSource? loading;
    private bool attached;

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        attached = true;
        Reload();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        attached = false;
        Reload();
        base.OnDetachedFromVisualTree(e);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == FilePathProperty && attached) Reload();
    }

    private async void Reload()
    {
        loading?.Cancel();
        var previous = Source as Bitmap;
        Source = null;
        previous?.Dispose();
        if (!attached || FilePath is not { } path) return;
        using var request = new CancellationTokenSource();
        loading = request;
        try
        {
            var photo = await PhotoPreview.ReadAsync(path, 320, request.Token);
            if (request.IsCancellationRequested) photo?.Dispose();
            else Source = photo;
        }
        catch (OperationCanceledException) when (request.IsCancellationRequested) { }
        finally { if (loading == request) loading = null; }
    }
}
