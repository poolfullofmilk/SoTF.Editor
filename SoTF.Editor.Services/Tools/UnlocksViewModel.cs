using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using SoTF.Editor.Data.Helpers;
using SoTF.Editor.Services.Savegames;

namespace SoTF.Editor.Services.Tools;

public sealed class UnlocksViewModel
{
    private const string SettingsKey = "_settings";
    private const string NameKey = "Name";
    private readonly string _playerProfilePath;

    public static IReadOnlyList<(string Key, string LabelKey)> Settings { get; } =
    [
        ("Stats.CoreGameCompleted", "CoreGameCompleted"),
        ("Stats.EscapedIsland", "EscapedIsland"),
        ("Stats.CreativeModeUnlocked", "CreativeMode"),
        ("Stats.CreativeModeItemUnlocked", "CreativeModeItem"),
    ];

    public UnlocksViewModel(string playerProfilePath)
    {
        _playerProfilePath = playerProfilePath;
        _existedAtLoad = File.Exists(playerProfilePath);
        foreach (var (key, value) in ValuesOn(ReadProfile().Profile))
        {
            Values[key] = value;
        }

        _loaded = new Dictionary<string, bool>(Values);
    }

    public Dictionary<string, bool> Values { get; } =
        Settings.ToDictionary(setting => setting.Key, _ => false);

    private readonly Dictionary<string, bool> _loaded;

    private readonly bool _existedAtLoad;

    public bool HasChanges => Values.Any(pair => _loaded[pair.Key] != pair.Value);

    private (JObject Profile, string? Text) ReadProfile()
    {
        var text = File.Exists(_playerProfilePath)
            ? File.ReadAllText(_playerProfilePath, SaveJson.Encoding)
            : null;
        var profile = text is null ? [] : JObject.Parse(text);
        SettingsOf(profile);
        return (profile, text);
    }

    private static JArray SettingsOf(JToken profile)
    {
        if (profile[SettingsKey] is not (null or JArray))
        {
            throw new InvalidDataException("Found Unexpected Profile Settings");
        }

        var settings = profile[SettingsKey] as JArray ?? [];
        foreach (var setting in settings)
        {
            if (
                setting is not JObject entry
                || entry[NameKey] is not { Type: JTokenType.String } name
                || (
                    Settings.Any(known => known.Key == name.ToString())
                    && entry[Constants.SettingValueKeys.BoolValue]
                        is not (null or { Type: JTokenType.Boolean })
                )
            )
            {
                throw new InvalidDataException("Found An Unexpected Profile Setting");
            }
        }

        return settings;
    }

    private static Dictionary<string, bool> ValuesOn(JObject profile)
    {
        var values = new Dictionary<string, bool>();
        foreach (var setting in SettingsOf(profile))
        {
            if (Settings.Any(known => known.Key == setting[NameKey]!.ToString()))
            {
                values[setting[NameKey]!.ToString()] = setting[Constants.SettingValueKeys.BoolValue]
                    ?.Value<bool>() ?? false;
            }
        }

        return values;
    }

    public void Save()
    {
        var changed = Values.Where(pair => _loaded[pair.Key] != pair.Value).ToList();
        if (changed.Count == 0)
        {
            return;
        }

        var (model, readText) = ReadProfile();
        if (_existedAtLoad && readText is null)
        {
            throw new IOException("Found The Profile Gone Since It Was Opened");
        }

        var before = model.DeepClone();
        if (model[SettingsKey] is not JArray settings)
        {
            settings = [];
            model[SettingsKey] = settings;
        }

        foreach (var (key, value) in changed)
        {
            var entries = settings.Where(setting => setting[NameKey]!.ToString() == key).ToList();
            entries.ForEach(entry => entry[Constants.SettingValueKeys.BoolValue] = value);
            if (entries.Count == 0 && value)
            {
                settings.Add(
                    new JObject { [NameKey] = key, [Constants.SettingValueKeys.BoolValue] = true }
                );
            }
        }

        if (!JToken.DeepEquals(before, model))
        {
            if (readText != null)
            {
                BackupManager.CreateForFile(_playerProfilePath);
            }

            FileTransaction.ReplaceSingle(_playerProfilePath, readText != null, temporary =>
            {
                if (
                    (
                        File.Exists(_playerProfilePath)
                            ? File.ReadAllText(_playerProfilePath, SaveJson.Encoding)
                            : null
                    ) != readText
                )
                {
                    throw new IOException("Found The Profile Changed While Saving");
                }

                File.WriteAllText(
                    temporary,
                    JsonConvert.SerializeObject(model, Formatting.Indented),
                    SaveJson.Encoding
                );
            });
        }

        foreach (var (key, value) in changed)
        {
            _loaded[key] = value;
        }
    }
}
