using SoTF.Editor.Data.Helpers;
using SoTF.Editor.Data.Models.SaveData.Actor;
using SoTF.Editor.Data.Resources;

namespace SoTF.Editor.Data.Models.Actors;

public sealed class FollowerState
{
    public float Affection { get; set; }

    public float Anger { get; set; }

    public float Energy { get; set; }

    public float Fear { get; set; }

    public float Fullness { get; set; }

    public float Health { get; set; }

    public float Hydration { get; set; }

    public Outfit? Outfit { get; set; }

    public Position Pos { get; set; } = new(0, 0, 0);

    public int? State { get; set; }

    public bool IsMarkedDead { get; set; }

    public string Status =>
        State switch
        {
            Constants.Actors.StateAlive => AppText.Get("Alive"),
            Constants.Actors.StateDead => AppText.Get("Dead"),
            null => AppText.Get(IsMarkedDead ? "Dead" : "NotInSave"),
            { } state => Actor.StateText(state),
        };

    public int? UniqueId { get; set; }

    public FollowerState(int typeId, List<Outfit> outfits, IEnumerable<Item> equippableItems)
    {
        TypeId = typeId;
        Outfits = outfits;
        foreach (var equippableItem in equippableItems.Select(item => new EquippableItem(item)))
        {
            Inventory.Add(equippableItem);
        }
    }

    public int TypeId { get; }

    public List<Outfit> Outfits { get; }
    public List<EquippableItem> Inventory { get; } = [];
    public List<Influence> Influences { get; } = [];

    public static bool CanRevive(int? state)
    {
        return state
            is Constants.Actors.StateDying
                or Constants.Actors.StateInjured
                or Constants.Actors.StateDead
                or Constants.Actors.StateDespawned;
    }

    public HashSet<int> GetSelectedInventoryItemIds()
    {
        return [.. Inventory.Where(item => item.Selected).Select(item => item.ItemId)];
    }
}
