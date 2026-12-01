using System.Globalization;

namespace SimpleFileRenamer;

internal static class AppLanguage
{
    private static readonly string SettingsDirectory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SimpleFileRenamer");
    private static readonly string SettingsFile = Path.Combine(SettingsDirectory, "language.txt");

    internal static void Initialize()
    {
        string language = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "ru" ? "ru" : "en";
        try
        {
            string? saved = File.Exists(SettingsFile) ? File.ReadAllText(SettingsFile).Trim() : null;
            if (saved is "ru" or "en") language = saved;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        Use(language);
    }

    internal static void Select(string language)
    {
        Use(language);
        try
        {
            Directory.CreateDirectory(SettingsDirectory);
            File.WriteAllText(SettingsFile, language);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    private static void Use(string language)
    {
        var culture = CultureInfo.GetCultureInfo(language);
        CultureInfo.DefaultThreadCurrentUICulture = culture;
        CultureInfo.CurrentUICulture = culture;
    }
}
