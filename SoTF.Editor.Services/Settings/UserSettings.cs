using Newtonsoft.Json;
using NLog;
using SoTF.Editor.Data.Helpers;
using SoTF.Editor.Data.Resources;
using SoTF.Editor.Services.Savegames;

namespace SoTF.Editor.Services.Settings;

public sealed record UserSettings
{
    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    private static readonly string s_filePath = Path.Combine(
        AppInfo.DataDirectory,
        "settings.json"
    );

    private static bool s_isUnreadable;

    public static UserSettings Current { get; } = Load();

    public string SavegamePath { get; set; } = "";
    public string Language { get; set; } = AppText.DefaultCulture;
    public HashSet<string>? SelectedMapGroups { get; set; }

    public List<string> CopiedSavegames { get; set; } = [];

    private static UserSettings Load()
    {
        try
        {
            var settings = JsonConvert.DeserializeObject<UserSettings>(File.ReadAllText(s_filePath))
                ?? new UserSettings();

            settings.SavegamePath ??= "";
            settings.Language ??= AppText.DefaultCulture;
            settings.CopiedSavegames ??= [];
            return settings;
        }
        catch (Exception exception)
            when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            return new UserSettings();
        }
        catch (Exception exception)
            when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            s_logger.Warn(exception, $"Failed To Read Settings Path={s_filePath}");
            s_isUnreadable = true;
            return new UserSettings();
        }
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(AppInfo.DataDirectory);
            if (s_isUnreadable && File.Exists(s_filePath))
            {
                File.Copy(s_filePath, s_filePath + ".unreadable", true);
            }

            s_isUnreadable = false;
            FileTransaction.ReplaceSingle(s_filePath, false, temporary =>
                File.WriteAllText(temporary, JsonConvert.SerializeObject(this, Formatting.Indented))
            );
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            s_logger.Warn(exception, "Failed To Save Settings");
        }
    }
}
