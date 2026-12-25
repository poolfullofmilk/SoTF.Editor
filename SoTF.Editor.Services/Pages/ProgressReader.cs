using System.Globalization;
using Newtonsoft.Json.Linq;
using SoTF.Editor.Data.Helpers;
using SoTF.Editor.Data.Models;
using SoTF.Editor.Data.Resources;
using SoTF.Editor.Data.ViewModels.Progress;
using SoTF.Editor.Services.Map;
using SoTF.Editor.Services.Savegames;
using SoTF.Editor.Services.Tools;

namespace SoTF.Editor.Services.Pages;

public static class ProgressReader
{
    private static readonly (string Flag, string Name, string? Place)[] s_bunkers =
    [
        ("Bunker A", "Maintenance A", null),
        ("Bunker B", "Maintenance B", null),
        ("Bunker C", "Maintenance C", null),
        ("Bunker Entertainment", "Entertainment Bunker", "Cave leading to Entertainment Bunker"),
        ("Bunker Food", "Food and Dining Bunker", null),
        ("Bunker Luxury", "Luxury Bunker", null),
        ("Bunker Residential", "Residential Bunker", null),
    ];

    private static readonly (string Flag, string Name)[] s_videos =
    [
        ("Cultists1", "Cultists"),
        ("CultistsArrival", "Cultists Arrival"),
        ("Estate Agent", "Estate Agent"),
        ("Sahara Confidential", "Sahara Confidential"),
    ];

    private static readonly (string Flag, string NameKey, string? Spot)[] s_soldiers =
    [
        ("Buried", "SoldierBuried", null),
        ("Hanging", "SoldierHanging", "On hanging soldier"),
        ("Raft", "SoldierRaft", "On Emergency Raft"),
    ];

    public static PlayerProgress Read(Savegame savegame, GameData gameData, PoiLoader poiLoader)
    {
        var entries = PlayerEntries.ByName(PlayerEntries.Of(savegame.SavegameStore)?.Entries);

        bool IsSet(string name)
        {
            return entries.TryGetValue(name, out var entry)
                && entry[Constants.SettingValueKeys.BoolValue]?.Value<bool>() == true;
        }

        IReadOnlyList<Tally> ItemCounts(string prefix)
        {
            return
            [
                .. entries
                    .Where(pair => pair.Key.StartsWith(prefix, StringComparison.Ordinal))
                    .Select(pair =>
                        int.TryParse(
                            pair.Key[prefix.Length..],
                            CultureInfo.InvariantCulture,
                            out var itemId
                        )
                        && gameData.Items.GetItem(itemId) is { } item
                        && pair.Value[Constants.SettingValueKeys.IntValue]?.Value<int>()
                            is > 0
                                and var count
                            ? new Tally(item.Name, count, item.ImageUrl)
                            : null
                    )
                    .OfType<Tally>()
                    .OrderByDescending(tally => tally.Count)
                    .ThenBy(tally => tally.Name),
            ];
        }

        var vailWorldSim = savegame
            .SavegameStore.LoadJsonRaw(SavegameStore.FileType.SaveData)
            ?.GetJsonBasedToken(Constants.JsonKeys.VailWorldSim);
        return new PlayerProgress(
            [
                new(
                    "PoiGroupBunkers",
                    [
                        .. s_bunkers.Select(bunker => new Collectible(
                            bunker.Name,
                            IsSet("PointOfInterestFound_" + bunker.Flag),
                            Position: poiLoader.PlacePosition(bunker.Place ?? bunker.Name)
                        )),
                    ]
                ),
                new(
                    "ActionCameraVideos",
                    [
                        .. s_videos.Select(video => new Collectible(
                            video.Name,
                            IsSet("ActionCameraVideoCollected_" + video.Flag)
                        )),
                    ]
                ),
                new(
                    "MissingSoldiers",
                    [
                        .. s_soldiers.Select(soldier => new Collectible(
                            AppText.Get(soldier.NameKey),
                            IsSet("MissingTacticalFound_" + soldier.Flag),
                            Position: soldier.Spot is null
                                ? null
                                : poiLoader.ItemPositionAt(soldier.Spot)
                        )),
                    ]
                ),
                new(
                    "BlueprintPages",
                    [
                        .. InventoryPageViewModel
                            .BlueprintItemIds.Select(gameData.Items.GetItem)
                            .OfType<Item>()
                            .OrderBy(item => item.Name)
                            .Select(item => new Collectible(
                                item.Name,
                                IsSet(InventoryPageViewModel.BlueprintPagePrefix + item.Id),
                                item.ImageUrl,
                                poiLoader.ItemPosition(item.Id)
                            )),
                    ]
                ),
            ],
            savegame
                .SavegameStore.LoadJsonRaw(SavegameStore.FileType.GameStateSaveData)
                ?.GetJsonBasedToken(Constants.JsonKeys.GameState)
                ?[Constants.GameStateKeys.GameDays]?.Value<int>()
                ?? 0,
            vailWorldSim is null
                ? null
                : vailWorldSim["PlayerStats"]?["CutTrees"]?.Value<int>() ?? 0,
            vailWorldSim is null ? null : KillsOf(vailWorldSim, gameData),
            ItemCounts("crafted."),
            ItemCounts(ModifyConsumedItemsViewModel.Prefix)
        );
    }

    private static List<Tally> KillsOf(JToken vailWorldSim, GameData gameData)
    {
        return
        [
            .. (vailWorldSim["KillStatsList"] ?? Enumerable.Empty<JToken>())
                .Select(killStat =>
                    (
                        Type: gameData.ActorTypes.Find(type =>
                            type.Id == killStat["TypeId"]?.Value<int>()
                        ),
                        Count: killStat["PlayerKilled"]?.Value<int>() ?? 0
                    )
                )
                .Where(kill => kill.Type != null && kill.Count > 0)
                .GroupBy(kill => kill.Type!.Name)
                .Select(group => new Tally(
                    group.Key,
                    group.Sum(kill => kill.Count),
                    group.First().Type!.IconPath
                ))
                .OrderByDescending(tally => tally.Count)
                .ThenBy(tally => tally.Name),
        ];
    }
}
