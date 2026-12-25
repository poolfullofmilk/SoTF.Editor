using Newtonsoft.Json.Linq;
using NLog;
using SoTF.Editor.Data.Enums;
using SoTF.Editor.Data.Helpers;
using SoTF.Editor.Data.Models;
using SoTF.Editor.Data.Models.SaveData.Storage;
using SoTF.Editor.Services.Savegames;

namespace SoTF.Editor.Services.Pages;

public sealed class StructuresPageViewModel
{
    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    private static readonly (
        SavegameStore.FileType FileType,
        string JsonKey,
        string Name,
        Func<int?, bool> Covers
    )[] s_parallelLists =
    [
        (
            SavegameStore.FileType.GardenPlotManagerSaveData,
            Constants.JsonKeys.GardenPlotManager,
            "_gardenPlotsData",
            typeId => typeId is 23 or 40
        ),
        (
            SavegameStore.FileType.ScrewTrapsSaveData,
            Constants.JsonKeys.ScrewTraps,
            "_tarpStructureData",
            typeId => typeId is 42 or 45 or 63 or 92
        ),
        (
            SavegameStore.FileType.RainCatcherManagerSaveData,
            Constants.JsonKeys.RainCatcherManager,
            "_rainCatchersData",
            typeId => typeId == 56
        ),
        (
            SavegameStore.FileType.RaftManagerSaveData,
            Constants.JsonKeys.RaftManager,
            "_raftSaveData",
            typeId => typeId is 117 or 119
        ),
        (
            SavegameStore.FileType.ScrewStructureLinkerManagerSaveData,
            Constants.JsonKeys.ScrewStructureLinkerManager,
            "_builtLinkersData",
            typeId => typeId is not (55 or 58 or 59)
        ),
    ];

    private readonly Dictionary<int, ScrewStructure> _structuresById;

    public StructuresPageViewModel(GameData gameData)
    {
        StructureTypes =
        [
            .. gameData
                .ScrewStructures.OrderBy(screwStructure => screwStructure.CategoryName)
                .ThenBy(screwStructure => screwStructure.Name),
        ];
        _structuresById = gameData.ScrewStructures.ToDictionary(structure => structure.Id);
    }

    public List<ScrewStructureWrapper> Structures { get; } = [];

    public string? FocusName { get; set; }

    public bool HasChanges => Structures.Any(structure => structure.IsChanged);

    public IEnumerable<string> ChangedNames =>
        Structures.Where(structure => structure.IsChanged).Select(structure => structure.Name);

    public IReadOnlyList<ScrewStructure> StructureTypes { get; }

    public void Load(Savegame? savegame)
    {
        Structures.Clear();
        if (savegame is { } selectedSavegame)
        {
            Structures.AddRange(
                LoadStructures(selectedSavegame, ScrewStructureOrigin.Unfinished)
                    .Concat(LoadStructures(selectedSavegame, ScrewStructureOrigin.Finished))
                    .OrderBy(wrapper => wrapper.Category)
                    .ThenBy(wrapper => wrapper.Name)
            );
        }
    }

    private static (SavegameStore.FileType FileType, string JsonKey) DocumentOf(
        ScrewStructureOrigin origin
    )
    {
        return origin == ScrewStructureOrigin.Unfinished
            ? (
                SavegameStore.FileType.ScrewStructureNodeInstancesSaveData,
                Constants.JsonKeys.ScrewStructureNodeInstances
            )
            : (
                SavegameStore.FileType.ScrewStructureInstancesSaveData,
                Constants.JsonKeys.ScrewStructureInstances
            );
    }

    private List<ScrewStructureWrapper> LoadStructures(
        Savegame savegame,
        ScrewStructureOrigin origin
    )
    {
        var (fileType, jsonKey) = DocumentOf(origin);
        if (
            savegame.SavegameStore.LoadJsonRaw(fileType)?.GetJsonBasedToken(jsonKey)?["_structures"]
            is not JArray structures
        )
        {
            return [];
        }

        var wrappers = new List<ScrewStructureWrapper>();
        for (var index = 0; index < structures.Count; index++)
        {
            var structure = structures[index];
            if (structure.Type == JTokenType.Null)
            {
                continue;
            }

            var screwStructureId = structure["Id"]?.Value<int>();
            var screwStructure = screwStructureId is { } id
                ? _structuresById.GetValueOrDefault(id)
                : null;
            if (screwStructure == null && screwStructureId != null)
            {
                s_logger.Debug(
                    $"Found Unknown Structure Origin={origin}, TypeId={screwStructureId}"
                );
            }

            var added =
                origin == ScrewStructureOrigin.Unfinished
                    ? structure["Added"]?.Value<int>() ?? 0
                    : screwStructure?.BuildCost ?? 0;
            wrappers.Add(
                new ScrewStructureWrapper(
                    screwStructure,
                    structure,
                    added,
                    structure["Pos"]?.ToObject<Position>(),
                    origin,
                    index
                )
            );
        }

        return wrappers;
    }

    public void Update(Savegame savegame)
    {
        var targets = Structures
            .Where(wrapper =>
                wrapper.ModificationMode is not (null or ScrewStructureModificationMode.None)
                && wrapper.Token.Parent != null
            )
            .Select(wrapper =>
                (
                    Wrapper: wrapper,
                    Token: StructuresToWrite(savegame, wrapper.Origin)[
                        ((JArray)wrapper.Token.Parent!).IndexOf(wrapper.Token)
                    ]
                )
            )
            .ToList();
        RemoveParallelRows(
            savegame,
            [
                .. targets
                    .Where(target => target.Wrapper.Origin == ScrewStructureOrigin.Finished)
                    .Select(target => target.Token),
            ]
        );
        foreach (var (wrapper, token) in targets)
        {
            if (wrapper.Origin == ScrewStructureOrigin.Unfinished)
            {
                ApplyToUnfinished(savegame, wrapper, token);
            }
            else
            {
                ApplyToFinished(savegame, wrapper, token);
            }
        }
    }

    private static JArray StructuresToWrite(Savegame savegame, ScrewStructureOrigin origin)
    {
        var (fileType, jsonKey) = DocumentOf(origin);
        if (
            savegame.SavegameStore.LoadJsonRaw(fileType) is not { } saveDataWrapper
            || saveDataWrapper.GetJsonBasedToken(jsonKey) is not JObject instances
        )
        {
            throw new InvalidDataException($"Found No {fileType} To Write");
        }

        if (instances["_structures"] is not JArray structures)
        {
            structures = [];
            instances["_structures"] = structures;
        }

        saveDataWrapper.MarkAsModified(jsonKey);
        return structures;
    }

    private static void RemoveParallelRows(Savegame savegame, HashSet<JToken> leaving)
    {
        if (leaving.Count == 0)
        {
            return;
        }

        var structures = StructuresToWrite(savegame, ScrewStructureOrigin.Finished);
        var savedCount = structures.Count;
        while (savedCount > 1 && (structures[savedCount - 1] as JObject)?["SaveId"] == null)
        {
            savedCount--;
        }

        var saved = structures.Take(savedCount).OfType<JObject>().ToList();
        foreach (var (fileType, jsonKey, name, covers) in s_parallelLists)
        {
            var covered = saved.Where(structure => covers(structure["Id"]?.Value<int>())).ToList();
            var newRows = new Dictionary<int, int>();
            for (var row = 0; row < covered.Count; row++)
            {
                if (!leaving.Contains(covered[row]))
                {
                    newRows.Add(row, newRows.Count);
                }
            }

            if (newRows.Count == covered.Count)
            {
                continue;
            }

            if (
                savegame.SavegameStore.LoadJsonRaw(fileType) is not { } saveDataWrapper
                || saveDataWrapper.GetJsonBasedToken(jsonKey)?[name] is not JArray rows
                || rows.Count != covered.Count
            )
            {
                s_logger.Warn($"Left Rows As They Are List={name}, Structures={covered.Count}");
                continue;
            }

            for (var row = rows.Count - 1; row >= 0; row--)
            {
                if (!newRows.ContainsKey(row))
                {
                    rows.RemoveAt(row);
                }
            }

            foreach (var link in rows.OfType<JObject>().ToList())
            {
                if (link["_supportingStructureIds"] is not JArray supports)
                {
                    continue;
                }

                var kept = supports
                    .Select(support => support.Value<int>())
                    .Where(newRows.ContainsKey)
                    .Select(support => newRows[support])
                    .ToList();
                if (kept.Count == 0)
                {
                    link.Replace(JValue.CreateNull());
                }
                else
                {
                    link["_supportingStructureIds"] = new JArray(kept);
                }
            }

            saveDataWrapper.MarkAsModified(jsonKey);
        }
    }

    private static void ApplyToUnfinished(
        Savegame savegame,
        ScrewStructureWrapper wrapper,
        JToken token
    )
    {
        var id = wrapper.ChangedTypeId ?? token["Id"]!.Value<int>();
        switch (wrapper.ModificationMode)
        {
            case ScrewStructureModificationMode.Remove:
                token.Remove();
                break;
            case ScrewStructureModificationMode.Finish:
                StructuresToWrite(savegame, ScrewStructureOrigin.Finished)
                    .Add(
                        JToken.FromObject(
                            new StorageSaveData
                            {
                                Id = id,
                                Pos = wrapper.Position,
                                Rot = token["Rot"],
                            }
                        )
                    );
                token.Remove();
                break;
            default:
                token["Id"] = id;
                token["Added"] = NewAdded(wrapper);
                break;
        }
    }

    private static void ApplyToFinished(
        Savegame savegame,
        ScrewStructureWrapper wrapper,
        JToken token
    )
    {
        if (wrapper.ModificationMode != ScrewStructureModificationMode.Remove)
        {
            var id = wrapper.ChangedTypeId ?? token["Id"]!.Value<int>();
            if (wrapper.Position is not { } position || token["Rot"] is not { } rotation)
            {
                throw new InvalidDataException($"Found No Place Of Structure TypeId={id}");
            }

            StructuresToWrite(savegame, ScrewStructureOrigin.Unfinished)
                .Add(
                    JToken.FromObject(
                        new
                        {
                            Id = id,
                            Pos = position,
                            Rot = rotation,
                            Added = NewAdded(wrapper),
                        }
                    )
                );
        }

        token.Remove();
    }

    private static int NewAdded(ScrewStructureWrapper wrapper)
    {
        return wrapper.ModificationMode == ScrewStructureModificationMode.AlmostFinish
            ? wrapper.AlmostFinishedAdded
            : 0;
    }

    public static int CountSetAll(
        IEnumerable<ScrewStructureWrapper> rows,
        ScrewStructureModificationMode mode
    )
    {
        return mode == ScrewStructureModificationMode.None
            ? rows.Count(wrapper => wrapper.IsChanged)
            : rows.Count(wrapper =>
                wrapper.ModificationModes.Contains(mode) && wrapper.ModificationMode != mode
            );
    }

    public static int CountLocked(
        IEnumerable<ScrewStructureWrapper> rows,
        ScrewStructureModificationMode mode
    )
    {
        return mode == ScrewStructureModificationMode.None
            ? 0
            : rows.Count(wrapper =>
                wrapper.ModificationModes.Count == 1
                && (
                    mode != ScrewStructureModificationMode.Finish
                    || wrapper.Origin == ScrewStructureOrigin.Unfinished
                )
            );
    }

    public static void SetModificationMode(
        IEnumerable<ScrewStructureWrapper> rows,
        ScrewStructureModificationMode mode
    )
    {
        foreach (var wrapper in rows.Where(wrapper => wrapper.ModificationModes.Contains(mode)))
        {
            wrapper.ModificationMode = mode;
        }
    }
}
