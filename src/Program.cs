namespace SimpleFileRenamer;

internal static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        AppLanguage.Initialize();
        ApplicationConfiguration.Initialize();
        using var icon = new Icon(typeof(Program), "App.ico");
        using var window = new MainForm(args) { Icon = icon };
        Application.Run(window);
    }
}
