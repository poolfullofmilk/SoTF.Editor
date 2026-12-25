using Newtonsoft.Json.Linq;
using SoTF.Editor.Data.Enums;
using SoTF.Editor.Data.Helpers;
using SoTF.Editor.Data.Models;
using SoTF.Editor.Data.Models.SaveData.Armour;
using SoTF.Editor.Data.ViewModels;
using SoTF.Editor.Services.Savegames;

namespace SoTF.Editor.Services.Pages;

public sealed class ArmorPageViewModel
{
    private readonly List<ArmourData> _armour = [];
    private readonly Dictionary<ArmourData, (int ItemId, float Durability, int Slot)> _loaded = new(
        ReferenceEqualityComparer.Instance
    );

    private readonly Dictionary<ArmourData, int> _rank = new(ReferenceEqualityComparer.Instance);
    private readonly ItemList _itemList;
    private readonly InventoryPageViewModel _inventoryPage;

    public ArmorPageViewModel(GameData gameData, InventoryPageViewModel inventoryPage)
    {
        _inventoryPage = inventoryPage;
        _itemList = gameData.Items;
        ArmourTypes =
        [
            .. _itemList
                .Where(item => item.IsEquippableArmor)
                .OrderBy(item => item.Durability?.Default ?? 0)
                .ThenBy(item => item.Name),
        ];
    }

    public IEnumerable<ArmourData> Armour =>
        _armour.OrderBy(armourData => _rank.GetValueOrDefault(armourData, int.MaxValue));

    public bool MovedThroughInventory { get; private set; }
    public List<Item> ArmourTypes { get; }

    public bool HasChanges => _loaded.Count != _armour.Count || _armour.Any(IsChanged);

    public IEnumerable<Change> Changes =>
        _loaded
            .Keys.Where(armourData => !_armour.Contains(armourData))
            .Select(armourData => new Change(armourData.Name, ChangeKind.Removed))
            .Concat(
                _armour
                    .Where(IsChanged)
                    .Select(armourData => new Change(
                        armourData.Name,
                        _loaded.ContainsKey(armourData) ? ChangeKind.Changed : ChangeKind.Added
                    ))
            );

    public bool IsChanged(ArmourData armourData)
    {
        return !_loaded.TryGetValue(armourData, out var loaded) || loaded != ValueOf(armourData);
    }

    public bool IsTypeChanged(ArmourData armourData)
    {
        return !_loaded.TryGetValue(armourData, out var loaded)
            || loaded.ItemId != armourData.Id
            || loaded.Slot != armourData.Slot;
    }

    public bool IsDurabilityChanged(ArmourData armourData)
    {
        return _loaded.TryGetValue(armourData, out var loaded)
            && loaded.Durability != armourData.ArmourPiece.RemainingArmourpoints;
    }

    private static (int ItemId, float Durability, int Slot) ValueOf(ArmourData armourData)
    {
        return (armourData.Id, armourData.ArmourPiece.RemainingArmourpoints, armourData.Slot);
    }

    public IEnumerable<int> FreeSlots =>
        PlayerArmourSystemModel.ArmorSlots.Where(slot =>
            _armour.TrueForAll(armourData => armourData.Slot != slot)
        );

    public IEnumerable<InventoryItem> InventoryArmour =>
        _inventoryPage
            .Filter(null, null, false)
            .Where(item =>
                item.Item?.IsEquippableArmor == true
                && (_inventoryPage.IsHeld(item) || _inventoryPage.IsChanged(item))
            )
            .OrderBy(item => item.Item?.Durability?.Default ?? 0);

    public IEnumerable<Item> TypesFor(InventoryItem item)
    {
        return ArmourTypes.Where(type =>
            type.Id == item.Id
            || _inventoryPage.ItemOf(type.Id) is { } other && !_inventoryPage.IsHeld(other)
        );
    }

    public void ChangeType(InventoryItem item, Item? type)
    {
        if (
            type == null
            || type.Id == item.Id
            || !_inventoryPage.IsHeld(item)
            || _inventoryPage.ItemOf(type.Id) is not { } target
            || _inventoryPage.IsHeld(target)
        )
        {
            return;
        }

        _inventoryPage.RemoveItemFromInventory(item);
        _inventoryPage.AddUnassignedItem(target);
        target.TotalCount = Math.Min(item.TotalCount, target.Max);
    }

    public bool CanWear(InventoryItem item)
    {
        return item.Item != null && FreeSlots.Any() && _inventoryPage.IsHeld(item);
    }

    public void Wear(InventoryItem item)
    {
        if (!CanWear(item) || item.Item is not { } armour)
        {
            return;
        }

        Add(armour);
        TakeOneFrom(item);
        MovedThroughInventory = true;
    }

    public void AddPiece(Item? type)
    {
        if (type != null && FreeSlots.Any())
        {
            Add(type);
        }
    }

    private void Add(Item type)
    {
        var armourData = new ArmourData(
            new ArmourPieceModel { ItemId = type.Id, Slot = FreeSlots.First() },
            type
        );
        armourData.ArmourPiece.RemainingArmourpoints = armourData.DefaultDurability;
        _armour.Add(armourData);
    }

    public void DeleteFromInventory(InventoryItem item)
    {
        if (_inventoryPage.IsHeld(item))
        {
            TakeOneFrom(item);
        }
    }

    private void TakeOneFrom(InventoryItem item)
    {
        if (item.TotalCount > 1)
        {
            item.TotalCount--;
        }
        else
        {
            _inventoryPage.RemoveItemFromInventory(item);
        }
    }

    public bool CanMoveToInventory(ArmourData armourData)
    {
        return _inventoryPage.ItemOf(armourData.Id) is { } item
            && (!_inventoryPage.IsHeld(item) || item.TotalCount < item.Max);
    }

    public void MoveToInventory(ArmourData armourData)
    {
        if (!CanMoveToInventory(armourData) || _inventoryPage.ItemOf(armourData.Id) is not { } item)
        {
            return;
        }

        if (_inventoryPage.IsHeld(item))
        {
            item.TotalCount++;
        }
        else
        {
            _inventoryPage.AddUnassignedItem(item);
            item.TotalCount = 1;
        }

        _armour.Remove(armourData);
        MovedThroughInventory = true;
    }

    public void RemoveArmour(ArmourData armourData)
    {
        _armour.Remove(armourData);
    }

    public void Load(Savegame? savegame)
    {
        MovedThroughInventory = false;
        _armour.Clear();
        var armourPieces = savegame
            ?.SavegameStore.LoadJsonRaw(SavegameStore.FileType.PlayerArmourSystemSaveData)
            ?.Parent.ToObject<PlayerArmourDataModel>()
            ?.Data.PlayerArmourSystem.ArmourPieces
            ?? [];
        _armour.AddRange(
            armourPieces.Select(armourPiece => new ArmourData(
                armourPiece,
                _itemList.GetItem(armourPiece.ItemId)
            ))
        );

        _loaded.Clear();
        _rank.Clear();
        var weakestFirst = _armour
            .OrderBy(armourData => armourData.DefaultDurability)
            .ThenBy(armourData => armourData.Name)
            .ThenBy(armourData => armourData.Slot);
        foreach (var armourData in weakestFirst)
        {
            _loaded[armourData] = ValueOf(armourData);
            _rank[armourData] = _rank.Count;
        }
    }

    public void Update(Savegame savegame)
    {
        if (!HasChanges)
        {
            return;
        }

        if (
            savegame.SavegameStore.LoadJsonRaw(SavegameStore.FileType.PlayerArmourSystemSaveData)
                is not { } saveDataWrapper
            || saveDataWrapper.Parent.ToObject<PlayerArmourDataModel>() is not { } playerArmourData
            || saveDataWrapper.GetJsonBasedToken(Constants.JsonKeys.PlayerArmourSystem)
                is not { } armourSystemToken
        )
        {
            throw new InvalidDataException("Found No Player Armour To Write");
        }

        var armourSystem = playerArmourData.Data.PlayerArmourSystem;
        if (
            PlayerArmourSystemModel.Merge(
                armourSystem,
                [.. _armour.Select(armourData => armourData.ArmourPiece)]
            )
        )
        {
            armourSystemToken["ArmourPieces"] = JToken.FromObject(armourSystem.ArmourPieces);
            saveDataWrapper.MarkAsModified(Constants.JsonKeys.PlayerArmourSystem);
        }
    }

    private IEnumerable<ArmourData> ArmourWithKnownDurability =>
        _armour.Where(armourData => armourData.HasKnownDurability);

    public bool CanSetAllToDefault()
    {
        return ArmourWithKnownDurability.Any(armourData =>
            armourData.ArmourPiece.RemainingArmourpoints != armourData.DefaultDurability
        );
    }

    public bool CanSetAllToMax()
    {
        return ArmourWithKnownDurability.Any(armourData =>
            armourData.ArmourPiece.RemainingArmourpoints < armourData.MaxDurability
        );
    }

    public void SetAllToDefault()
    {
        foreach (var armourData in ArmourWithKnownDurability)
        {
            armourData.ArmourPiece.RemainingArmourpoints = armourData.DefaultDurability;
        }
    }

    public void SetAllToMax()
    {
        foreach (var armourData in ArmourWithKnownDurability)
        {
            armourData.ArmourPiece.RemainingArmourpoints = armourData.MaxDurability;
        }
    }
}
