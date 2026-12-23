using System.Globalization;
using System.Resources;

namespace SoTF.Editor.Data.Resources;

public static class AppText
{
    private static readonly ResourceManager s_resourceManager = new(
        "SoTF.Editor.Data.Resources.SharedResource",
        typeof(AppText).Assembly
    );

    public const string DefaultCulture = "en";

    public static IReadOnlyList<(string Culture, string Name)> Languages { get; } =
    [
        ("de", "Deutsch"),
        ("en", "English"),
        ("es", "Español"),
        ("fr", "Français"),
        ("nl", "Nederlands"),
        ("pl", "Polski"),
        ("pt-BR", "Português"),
        ("tr", "Türkçe"),
        ("ru", "Русский"),
    ];

    public static CultureInfo Culture { get; set; } = CultureInfo.GetCultureInfo(DefaultCulture);

    public static string Get(string key)
    {
        return s_resourceManager.GetString(key, Culture) ?? key;
    }

    public static string Get(string key, string fallback)
    {
        return s_resourceManager.GetString(key, Culture) ?? fallback;
    }

    public static string Format(string key, params object[] arguments)
    {
        return string.Format(Culture, Get(key), arguments);
    }

    public static bool Has(string key, CultureInfo culture)
    {
        return s_resourceManager.GetResourceSet(culture, true, false)?.GetString(key) != null;
    }
}
