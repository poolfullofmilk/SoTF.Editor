using System.Globalization;
using System.Resources;

namespace SoTF.Editor.Data.Resources;

public static class GameNames
{
    private static readonly ResourceManager s_resourceManager = new(typeof(GameNames));

    public static string Get(string key)
    {
        return s_resourceManager.GetString(key, CultureInfo.InvariantCulture) ?? key;
    }

    public static string Get(string key, string unknownKey, int id)
    {
        return s_resourceManager.GetString(key, CultureInfo.InvariantCulture)
            ?? $"{AppText.Get(unknownKey)} ({id})";
    }

    public static bool Has(string key)
    {
        return s_resourceManager.GetString(key, CultureInfo.InvariantCulture) != null;
    }
}
