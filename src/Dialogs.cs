using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace SimpleFileRenamer;

internal static class Dialogs
{
    private static Window WindowFor(Window owner, string title, int width, int height)
    {
        var window = new Window
        {
            Title = title, Icon = owner.Icon, Width = width, Height = height,
            MinWidth = 320, MinHeight = 180, WindowStartupLocation = WindowStartupLocation.CenterOwner,
            ShowInTaskbar = false
        };
        window.KeyDown += (_, e) => { if (e.Key == Key.Escape) window.Close(); };
        return window;
    }

    private static TextBlock Text(string text, int size = 13) => new()
    { Text = text, FontSize = size, TextWrapping = TextWrapping.Wrap, IsHitTestVisible = true };

    private static StackPanel Body(Window window)
    {
        var content = new StackPanel { Spacing = 12 };
        var close = new Button { Content = UiText.Close.Value, HorizontalAlignment = HorizontalAlignment.Right };
        close.Click += (_, _) => window.Close();
        DockPanel.SetDock(close, Dock.Bottom);
        window.Content = new DockPanel
        {
            Margin = new Thickness(20), LastChildFill = true,
            Children = { close, new ScrollViewer { Content = content, Margin = new Thickness(0,0,0,12) } }
        };
        return content;
    }
    internal static Task Message(Window owner, string title, string message)
    {
        var window = WindowFor(owner, title, 460, 280);
        Body(window).Children.Add(Text(message));
        return window.ShowDialog(owner);
    }
    internal static Task About(Window owner)
    {
        var window = new AboutWindow { Icon = owner.Icon };
        if (owner.Screens.ScreenFromWindow(owner) is { } screen)
            window.MaxHeight = screen.WorkingArea.Height / screen.Scaling * 0.85;
        return window.ShowDialog(owner);
    }
    internal static async Task Photo(Window owner, string path)
    {
        var window = WindowFor(owner, UiText.PhotoTitle.Format(Path.GetFileName(path)), 800, 570);
        var message = Text(UiText.LoadingImage.Value);
        message.HorizontalAlignment = HorizontalAlignment.Center;
        message.VerticalAlignment = VerticalAlignment.Center;
        var image = new Image { Stretch = Stretch.Uniform };
        var close = new Button
        {
            Content = UiText.Close.Value, HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(12)
        };
        close.Click += (_, _) => window.Close();
        window.Content = new Grid { Children = { image, message, close } };
        using var request = new CancellationTokenSource();
        Bitmap? bitmap = null;
        window.Opened += async (_, _) =>
        {
            close.Focus();
            try
            {
                var decoded = await PhotoPreview.ReadAsync(path, 2400, request.Token);
                if (request.IsCancellationRequested) { decoded?.Dispose(); return; }
                bitmap = decoded;
                image.Source = bitmap;
                if (bitmap != null) AutomationProperties.SetName(image, UiText.ImageDescription.Format(Path.GetFileName(path)));
                message.IsVisible = bitmap == null;
                message.Text = UiText.NoImage.Value;
            }
            catch (OperationCanceledException) when (request.IsCancellationRequested) { }
        };
        try { await window.ShowDialog(owner); }
        finally { request.Cancel(); image.Source = null; bitmap?.Dispose(); }
    }
}
