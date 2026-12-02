using System.Globalization;

namespace SimpleFileRenamer;

internal static class AppLanguage
{
    private static readonly string SettingsDirectory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SimpleFileRenamer");
    internal static string? Read(string key)
    {
        try { return File.ReadAllText(Path.Combine(SettingsDirectory, key + ".txt")).Trim(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return null; }
    }

    internal static void Save(string key, string value)
    {
        try
        {
            Directory.CreateDirectory(SettingsDirectory);
            File.WriteAllText(Path.Combine(SettingsDirectory, key + ".txt"), value);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    internal static void Initialize()
    {
        string? saved = Read("language");
        Use(saved is "en" or "ru" ? saved : CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "ru" ? "ru" : "en");
    }

    internal static void Select(string language) { Use(language); Save("language", language); }

    private static void Use(string language)
    {
        var culture = CultureInfo.GetCultureInfo(language);
        UiString.Culture = culture;
        CultureInfo.DefaultThreadCurrentUICulture = culture;
        CultureInfo.CurrentUICulture = culture;
    }
}
