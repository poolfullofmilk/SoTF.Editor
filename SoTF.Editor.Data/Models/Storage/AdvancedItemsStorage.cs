using SoTF.Editor.Data.Models.SaveData.Storage;

namespace SoTF.Editor.Data.Models.Storage;

public sealed class AdvancedItemsStorage : IStorage
{
    private readonly AdvancedStorageDefinition _definition;
    private readonly int _index;
    private readonly ItemList _items;

    public AdvancedItemsStorage(AdvancedStorageDefinition definition, ItemList items, int index)
    {
        _definition = definition;
        _items = items;
        _index = index;

        for (var slotNumber = 0; slotNumber < definition.Slots.Count; slotNumber++)
        {
            Slots.Add(new StorageSlot());
        }
    }

    public Position? Pos { get; init; }

    public List<StorageSlot> Slots { get; } = [];

    public List<ItemWrapper> SupportedItems => GetSupportedItems();

    public string Description => $"{_definition.Name} #{_index}";

    public int TotalStored => Slots.Sum(slot => slot.GetTotalStored());

    public void SetSaveData(StorageSaveData saveData)
    {
        var blockIndex = 0;
        for (
            var slotNumber = 0;
            slotNumber < Slots.Count || blockIndex < saveData.Storages.Count;
            slotNumber++
        )
        {
            if (slotNumber == Slots.Count)
            {
                Slots.Add(new StorageSlot());
            }

            var supportedItems = GetSupportedItems(slotNumber);
            var blockCount = BlockCountOf(slotNumber);
            var storedItems = Slots[slotNumber].StoredItems;
            storedItems.Clear();
            storedItems.AddRange(
                saveData
                    .Storages.Skip(blockIndex)
                    .Take(blockCount)
                    .Index()
                    .SelectMany(block =>
                        block.Item.ItemBlocks.Select(itemBlock => new StoredItem(
                            supportedItems.Find(item => item.Item.Id == itemBlock.ItemId)
                                ?? new ItemWrapper(_items.GetItemOrUnknown(itemBlock.ItemId), null),
                            itemBlock.TotalCount,
                            supportedItems,
                            null,
                            itemBlock.UniqueItems,
                            block.Index
                        ))
                    )
            );
            if (storedItems.Count == 0)
            {
                storedItems.Add(new StoredItem(null, 0, supportedItems, null));
            }

            blockIndex += blockCount;
        }
    }

    public StorageSaveData ToStorageSaveData()
    {
        var storages = new List<StorageBlock>();
        foreach (var (slotNumber, slot) in Slots.Index())
        {
            var firstBlock = storages.Count;
            for (var blockIndex = 0; blockIndex < BlockCountOf(slotNumber); blockIndex++)
            {
                storages.Add(new StorageBlock());
            }

            foreach (var storedItem in slot.StoredItems)
            {
                if (storedItem.ToItemBlock() is not { } itemBlock)
                {
                    continue;
                }

                var blockIndex = storedItem.BlockIndex
                    ?? _definition.Slots[slotNumber].SlotOrder[itemBlock.ItemId];
                storages[firstBlock + blockIndex].ItemBlocks.Add(itemBlock);
            }
        }

        return new StorageSaveData { Id = _definition.Id, Storages = storages };
    }

    public void SetAllToMax()
    {
        foreach (var storedItem in Slots.SelectMany(slot => slot.StoredItems))
        {
            storedItem.Fill();
        }
    }

    public int GetStorageTypeId()
    {
        return _definition.Id;
    }

    public void ApplyFrom(IStorage storage)
    {
        var slotCount = Slots.Count;
        SetSaveData(storage.ToStorageSaveData());
        Slots.RemoveRange(slotCount, Slots.Count - slotCount);
    }

    private List<ItemWrapper> GetSupportedItems()
    {
        var itemIds = new HashSet<int>();
        var result = new List<ItemWrapper>();

        foreach (var (itemId, max) in _definition.Slots.SelectMany(slot => slot.RestrictedItems))
        {
            if (!itemIds.Add(itemId))
            {
                continue;
            }

            var item = _items.GetItem(itemId);
            if (item != null)
            {
                result.Add(new ItemWrapper(item, max));
            }
        }

        return result;
    }

    private List<ItemWrapper> GetSupportedItems(int slotIndex)
    {
        if (slotIndex >= _definition.Slots.Count)
        {
            return [];
        }

        List<ItemWrapper> itemWrappers = [];
        foreach (var (itemId, max) in _definition.Slots[slotIndex].RestrictedItems)
        {
            if (_items.GetItem(itemId) is { } item)
            {
                itemWrappers.Add(new ItemWrapper(item, max));
            }
        }

        return itemWrappers;
    }

    private int BlockCountOf(int slotNumber)
    {
        return slotNumber < _definition.Slots.Count
            ? _definition.Slots[slotNumber].SlotOrder.Count
            : 1;
    }
}
