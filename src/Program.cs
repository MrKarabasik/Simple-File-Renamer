using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Styling;

namespace SimpleFileRenamer;

internal static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        AppLanguage.Initialize();
        AppBuilder.Configure<App>().UsePlatformDetect().WithInterFont().StartWithClassicDesktopLifetime(args);
    }
}

public sealed class App : Application
{
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
        ApplyLanguage();
        SetTheme(AppLanguage.Read("theme") ?? "system");
    }

    internal void ApplyLanguage()
    {
        foreach (var field in typeof(UiText).GetFields(System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static))
            if (field.GetValue(null) is UiString text) Resources[field.Name] = text.Value;
    }

    internal void SetTheme(string name) => RequestedThemeVariant = name switch
    {
        "light" => ThemeVariant.Light,
        "dark" => ThemeVariant.Dark,
        _ => ThemeVariant.Default
    };

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            desktop.MainWindow = new MainWindow(desktop.Args ?? []);
        base.OnFrameworkInitializationCompleted();
    }
}
