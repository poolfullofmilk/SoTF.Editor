using System.Globalization;
using Newtonsoft.Json.Linq;
using SoTF.Editor.Data.Enums;
using SoTF.Editor.Data.Helpers;
using SoTF.Editor.Data.Models;
using SoTF.Editor.Data.Models.Actors;
using SoTF.Editor.Data.Models.SaveData.Actor;
using SoTF.Editor.Data.ViewModels;
using SoTF.Editor.Services.Pages;
using SoTF.Editor.Services.Savegames;

namespace SoTF.Editor.Services.Actors;

public sealed class ActorModifier(PlayerPageViewModel playerPageViewModel)
{
    public void Modify(Savegame selectedSavegame, EditActorViewModel data)
    {
        if (
            selectedSavegame.SavegameStore.LoadJsonRaw(SavegameStore.FileType.SaveData)
                is not { } saveDataWrapper
            || saveDataWrapper.GetJsonBasedToken(Constants.JsonKeys.VailWorldSim)
                is not { } vailWorldSim
            || vailWorldSim["Actors"] is not { } actors
        )
        {
            return;
        }

        List<JToken> matchedActors =
        [
            .. actors.Where(actor =>
                data.Matches(
                    actor["TypeId"]?.Value<int>(),
                    actor["FamilyId"]?.Value<int>(),
                    actor["GraphMask"]?.Value<int>(),
                    actor["UniqueId"]?.Value<int>()
                )
            ),
        ];
        if (matchedActors.Count == 0)
        {
            return;
        }

        JsonModifier.RemoveByUniqueId(
            vailWorldSim["Spawners"],
            data.ModifyOptions.RemoveSpawner
                ? [.. matchedActors.Select(actor => actor["SpawnerId"]?.Value<int>()).OfType<int>()]
                : []
        );

        if (data.ModificationMode == ActorModificationMode.Remove)
        {
            matchedActors.ForEach(actor => actor.Remove());
            Forget(saveDataWrapper, vailWorldSim, JsonModifier.UniqueIdsOf(matchedActors));
        }
        else
        {
            Modify(vailWorldSim, matchedActors, data);
        }

        saveDataWrapper.MarkAsModified(Constants.JsonKeys.VailWorldSim);
    }

    internal static void Forget(
        SaveDataWrapper saveDataWrapper,
        JToken vailWorldSim,
        HashSet<int> uniqueIds
    )
    {
        JsonModifier.RemoveByUniqueId(vailWorldSim["InfluenceMemory"], uniqueIds);
        JsonModifier.RemoveByUniqueId(vailWorldSim["EventMemory"], uniqueIds);
        if (
            JsonModifier.RemoveByUniqueId(
                saveDataWrapper
                    .GetJsonBasedToken(Constants.JsonKeys.NpcItemInstances)
                    ?["ActorItems"],
                uniqueIds
            )
        )
        {
            saveDataWrapper.MarkAsModified(Constants.JsonKeys.NpcItemInstances);
        }

        if (
            saveDataWrapper.GetJsonBasedToken(Constants.JsonKeys.RobbyOrderManager)?["OrdersDict"]
            is JObject orders
        )
        {
            foreach (var uniqueId in uniqueIds)
            {
                if (orders.Remove(uniqueId.ToString(CultureInfo.InvariantCulture)))
                {
                    saveDataWrapper.MarkAsModified(Constants.JsonKeys.RobbyOrderManager);
                }
            }
        }
    }

    private void Modify(JToken vailWorldSim, List<JToken> matchedActors, EditActorViewModel data)
    {
        var options = data.ModifyOptions;
        foreach (var actor in matchedActors)
        {
            if (actor["Stats"] is { } stats)
            {
                if (options.UpdateEnergy)
                {
                    stats["Energy"] = options.ActorEnergy;
                }

                if (options.UpdateHealth)
                {
                    stats["Health"] = options.ActorHealth;
                }
            }

            if (options.ReplaceType is { } replaceType)
            {
                actor["TypeId"] = replaceType.Id;
            }

            if (
                options.TeleportMode == ActorTeleport.NpcToPlayer
                && playerPageViewModel.PlayerState.Pos.Area.TakesActors
            )
            {
                var newPos = playerPageViewModel.PlayerState.Pos.ForTeleport();
                actor["Position"] = JToken.FromObject(newPos);
                actor["GraphMask"] = newPos.Area.GraphMask;
            }
        }

        if (options.UpdateInfluences)
        {
            UpdateInfluences(
                vailWorldSim,
                data.Influences,
                JsonModifier.UniqueIdsOf(matchedActors)
            );
        }

        if (
            options.TeleportMode == ActorTeleport.PlayerToNpc
            && data.Actor.Position is { } actorPos
            && (options.PlayerArea ?? actorPos.Area) is { TakesPlayer: true } playerArea
        )
        {
            matchedActors
                .LastOrDefault(actor => JsonModifier.UniqueIdOf(actor) == data.Actor.UniqueId)
                ?["Position"] = JToken.FromObject(actorPos.ForTeleport());
            playerPageViewModel.PlayerState.Pos = actorPos.WithoutOffset(playerArea);
        }
    }

    private static void UpdateInfluences(
        JToken vailWorldSim,
        List<Influence> influences,
        HashSet<int> uniqueIds
    )
    {
        if (vailWorldSim["InfluenceMemory"] is not JArray influenceMemories)
        {
            return;
        }

        var handled = new HashSet<int>();
        foreach (var influenceMemory in influenceMemories.ToList())
        {
            if (
                JsonModifier.UniqueIdOf(influenceMemory) is not { } uniqueId
                || !uniqueIds.Contains(uniqueId)
            )
            {
                continue;
            }

            if (handled.Add(uniqueId))
            {
                influenceMemory["Influences"] = JToken.FromObject(influences);
            }
            else
            {
                influenceMemory.Remove();
            }
        }

        foreach (var uniqueId in uniqueIds.Where(uniqueId => !handled.Contains(uniqueId)))
        {
            influenceMemories.Add(JToken.FromObject(new InfluenceMemory(uniqueId, influences)));
        }
    }

    public static bool Spawn(
        Savegame selectedSavegame,
        Position position,
        ActorType actorType,
        int spawnCount,
        int? familyId,
        List<Influence> influences,
        int spaceBetween,
        SpawnPattern spawnPattern
    )
    {
        if (
            selectedSavegame.SavegameStore.LoadJsonRaw(SavegameStore.FileType.SaveData)
                is not { } saveDataWrapper
            || saveDataWrapper.GetJsonBasedToken(Constants.JsonKeys.VailWorldSim)
                is not { } vailWorldSim
        )
        {
            return false;
        }

        var newUniqueIds = ActorCreator.CreateActors(
            vailWorldSim,
            position,
            actorType,
            spawnCount,
            familyId,
            spaceBetween,
            spawnPattern
        );
        UpdateInfluences(vailWorldSim, influences, newUniqueIds);
        saveDataWrapper.MarkAsModified(Constants.JsonKeys.VailWorldSim);
        return newUniqueIds.Count > 0;
    }
}
