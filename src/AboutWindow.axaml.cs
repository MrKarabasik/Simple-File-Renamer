using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace SimpleFileRenamer;

public partial class AboutWindow : Window
{
    public AboutWindow()
    {
        InitializeComponent();
        VersionText.Text = UiText.VersionLabel.Format(typeof(App).Assembly.GetName().Version!.ToString(2));
        KeyDown += (_, e) => { if (e.Key == Key.Escape) Close(); };
    }

    private void DragHeader(object? sender, PointerPressedEventArgs e)
    {
        if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) BeginMoveDrag(e);
    }

    private void CloseDialog(object? sender, RoutedEventArgs e) => Close();
}
