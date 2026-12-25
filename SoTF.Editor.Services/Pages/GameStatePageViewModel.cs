using System.Globalization;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;
using NLog;
using SoTF.Editor.Data.Helpers;
using SoTF.Editor.Data.Models;
using SoTF.Editor.Data.Models.SaveData;
using SoTF.Editor.Data.Resources;
using SoTF.Editor.Services.Savegames;

namespace SoTF.Editor.Services.Pages;

public sealed partial class GameStatePageViewModel
{
    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();
    private readonly GameData _gameData;

    public GameStatePageViewModel(GameData gameData)
    {
        _gameData = gameData;
        PrefillNamedIntDatas(gameData.NamedIntKeys);
    }

    public List<GenericSetting> Settings { get; } = [];
    public List<GenericSetting> NamedIntDatas { get; } = [];

    private IEnumerable<GenericSetting> AllSettings => Settings.Concat(NamedIntDatas);

    private readonly LoadedValues _loaded = new();

    private readonly Dictionary<string, int?> _loadedNamedInts = [];

    private static readonly string[] s_endgameNames =
    [
        "Endgame.StayedOnIsland",
        "Endgame.CoreGameCompleted",
    ];

    public bool HasChanges => AllSettings.Any(IsChanged);

    public IEnumerable<string> ChangedNames =>
        Settings
            .Where(IsChanged)
            .Select(setting => AppText.Get(TextKeys.Setting(setting.Name)))
            .Concat(
                NamedIntDatas
                    .Where(IsChanged)
                    .Select(setting => Formatter.ReadableName(setting.Name))
            );

    public string ValueState =>
        string.Join('\n', AllSettings.Select(setting => LoadedValues.Format(setting.GetValue())));

    public bool IsChanged(GenericSetting setting)
    {
        return _loaded.IsChanged(setting.Name, setting.GetValue());
    }

    private void Remember()
    {
        _loaded.Clear();
        foreach (var setting in AllSettings)
        {
            _loaded.Remember(setting.Name, setting.GetValue());
        }

        _loadedNamedInts.Clear();
        foreach (var setting in NamedIntDatas)
        {
            _loadedNamedInts[setting.Name] = setting.IntValue;
        }
    }

    private void PrefillNamedIntDatas(List<string> namedIntKeys)
    {
        foreach (var namedIntKey in namedIntKeys)
        {
            NamedIntDatas.Add(
                new GenericSetting(namedIntKey, GenericSetting.DataType.Integer)
                {
                    IntValue = null,
                    MaxInt = 3,
                }
            );
        }
    }

    public static bool IsContainer(string name)
    {
        return ResetCrateNameIdPattern().IsMatch(name);
    }

    public static bool IsEndgame(string name)
    {
        return s_endgameNames.Contains(name);
    }

    public bool NamedIntsChanged(Func<string, bool> owned)
    {
        return NamedIntDatas.Any(setting => owned(setting.Name) && IsChanged(setting));
    }

    public void RevertNamedIntDatas(Func<string, bool> owned)
    {
        NamedIntDatas.RemoveAll(setting =>
            owned(setting.Name) && !_loadedNamedInts.ContainsKey(setting.Name)
        );
        foreach (var setting in NamedIntDatas.Where(setting => owned(setting.Name)))
        {
            setting.IntValue = _loadedNamedInts[setting.Name];
        }
    }

    public string ResetContainers()
    {
        var containers = NamedIntDatas
            .Where(setting => setting.IntValue != null && IsContainer(setting.Name))
            .ToList();

        containers.ForEach(setting => setting.IntValue = null);
        return containers.Count < 1
            ? AppText.Get("NothingToReset")
            : AppText.Format("ContainersReset", containers.Count);
    }

    public bool SetToEndgame()
    {
        var hasChanges = false;
        foreach (var name in s_endgameNames)
        {
            var matches = NamedIntDatas.Where(setting => setting.Name == name).ToList();
            if (matches.Count == 0)
            {
                var setting = new GenericSetting(name, GenericSetting.DataType.Integer);
                NamedIntDatas.Add(setting);
                matches.Add(setting);
            }

            foreach (var setting in matches.Where(setting => setting.IntValue != 1))
            {
                setting.IntValue = 1;
                hasChanges = true;
            }
        }

        return hasChanges;
    }

    public void Load(Savegame? savegame)
    {
        LoadSettings(savegame);
        Remember();
    }

    public void RefreshDeathFlags(Savegame savegame)
    {
        if (
            savegame
                .SavegameStore.LoadJsonRaw(SavegameStore.FileType.GameStateSaveData)
                ?.GetJsonBasedToken(Constants.JsonKeys.GameState)
            is not { } gameState
        )
        {
            return;
        }

        for (var index = 0; index < Settings.Count; index++)
        {
            if (
                Settings[index].Name
                    is Constants.GameStateKeys.IsRobbyDead
                        or Constants.GameStateKeys.IsVirginiaDead
                && CreateSetting(Settings[index].Name, gameState[Settings[index].Name])
                    is { } refreshed
            )
            {
                Settings[index] = refreshed;
            }
        }
    }

    private void LoadSettings(Savegame? savegame)
    {
        Settings.Clear();
        NamedIntDatas.Clear();
        PrefillNamedIntDatas(_gameData.NamedIntKeys);
        if (
            savegame
                ?.SavegameStore.LoadJsonRaw(SavegameStore.FileType.GameStateSaveData)
                ?.GetJsonBasedToken(Constants.JsonKeys.GameState)
            is not { } gameState
        )
        {
            return;
        }

        Settings.AddRange(
            TextKeys
                .SettingNames.Select(name => CreateSetting(name, gameState[name]))
                .OfType<GenericSetting>()
        );
        LoadNamedIntDatas(gameState);
    }

    private static GenericSetting? CreateSetting(string name, JToken? value)
    {
        return name switch
        {
            "GameName" when value != null => new GenericSetting(
                name,
                GenericSetting.DataType.String
            )
            {
                StringValue = value.ToString(),
            },
            Constants.GameStateKeys.GameType or "SaveTime" when value != null => new GenericSetting(
                name,
                GenericSetting.DataType.ReadOnly
            )
            {
                StringValue = ReadOnlyText(value),
            },
            Constants.GameStateKeys.IsRobbyDead or Constants.GameStateKeys.IsVirginiaDead =>
                new GenericSetting(name, GenericSetting.DataType.ReadOnly)
                {
                    StringValue = AppText.Get(value?.Value<bool>() == true ? "Yes" : "No"),
                },
            Constants.GameStateKeys.GameDays => IntegerSetting(name, value, 999999),
            Constants.GameStateKeys.GameHours => IntegerSetting(name, value, 23),
            Constants.GameStateKeys.GameMinutes or Constants.GameStateKeys.GameSeconds =>
                IntegerSetting(name, value, 59),
            Constants.GameStateKeys.GameMilliseconds => IntegerSetting(name, value, 999),
            Constants.GameStateKeys.CrashSite when value != null => CrashSiteSetting(name, value),
            _ => null,
        };
    }

    private static GenericSetting CrashSiteSetting(string name, JToken value)
    {
        var setting = new GenericSetting(name, GenericSetting.DataType.Enum)
        {
            SelectedItem = value.ToString(),
        };
        foreach (var site in TextKeys.CrashSites)
        {
            setting.PossibleValues.Add(site, AppText.Get(TextKeys.CrashSite(site)));
        }

        return setting;
    }

    private static GenericSetting IntegerSetting(string name, JToken? value, int max)
    {
        return new GenericSetting(name, GenericSetting.DataType.Integer)
        {
            IntValue = value?.Value<int>() ?? 0,
            MinInt = 0,
            MaxInt = max,
        };
    }

    private static string ReadOnlyText(JToken value)
    {
        return value.Type switch
        {
            JTokenType.Boolean => AppText.Get(value.Value<bool>() ? "Yes" : "No"),
            _ => DateTime.TryParse(value.ToString(), CultureInfo.InvariantCulture, out var time)
                ? Formatter.FormatDateTime(time)
                : value.ToString(),
        };
    }

    private void LoadNamedIntDatas(JToken gameState)
    {
        if (gameState["NamedIntDatas"] is not { } namedIntDatas)
        {
            return;
        }

        var namedIntDatasByName = NamedIntDatas.ToDictionary(setting => setting.Name);
        foreach (var namedIntData in namedIntDatas)
        {
            if (namedIntData["SaveObjectNameId"]?.Value<string>() is not { } nameId)
            {
                continue;
            }

            var saveValue = namedIntData["SaveValue"]?.Value<int>() ?? 0;
            if (saveValue > 3)
            {
                s_logger.Warn($"Found Save Value Above 3 Name={nameId}, Value={saveValue}");
            }

            if (namedIntDatasByName.TryGetValue(nameId, out var known))
            {
                known.IntValue = saveValue;
                continue;
            }

            NamedIntDatas.Add(
                new GenericSetting(nameId, GenericSetting.DataType.Integer)
                {
                    IntValue = saveValue,
                    MaxInt = Math.Max(saveValue, 3),
                }
            );
        }
    }

    public void Update(Savegame savegame)
    {
        if (!HasChanges)
        {
            return;
        }

        var saveDataWrapper = savegame.SavegameStore.LoadJsonRaw(
            SavegameStore.FileType.GameStateSaveData
        );
        if (saveDataWrapper?.GetJsonBasedToken(Constants.JsonKeys.GameState) is not { } gameState)
        {
            throw new InvalidDataException("Found No Game State To Write");
        }

        var hasChanges = MergeNamedIntDatas(gameState);
        foreach (var setting in Settings)
        {
            hasChanges |= setting.MergeTo(gameState);
        }

        if (hasChanges)
        {
            saveDataWrapper.MarkAsModified(Constants.JsonKeys.GameState);
        }
    }

    private bool MergeNamedIntDatas(JToken gameState)
    {
        var existingNamedIntData = gameState["NamedIntDatas"]?.ToObject<List<NamedIntData>>() ?? [];
        var newNamedIntData = NamedIntDatas
            .Where(setting => setting.IntValue != null)
            .Select(setting => new NamedIntData(setting.Name, setting.IntValue!.Value))
            .ToList();

        if (newNamedIntData.ToHashSet().SetEquals(existingNamedIntData))
        {
            return false;
        }

        gameState["NamedIntDatas"] = JToken.FromObject(newNamedIntData);
        return true;
    }

    [GeneratedRegex(@"(\..*Crate.*\.)|(\..*Storage.*\.)|(\..*[Cc]ase.*\.)|(.*\.Meds\..*)")]
    private static partial Regex ResetCrateNameIdPattern();
}
