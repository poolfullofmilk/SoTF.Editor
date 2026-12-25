using SoTF.Editor.Data.Models.SaveData.Storage;
using SoTF.Editor.Data.Models.SaveData.Storage.Module;

namespace SoTF.Editor.Data.Models.Storage;

public class BaseStorage : IStorage
{
    private readonly int _index;
    private readonly ItemList _items;

    protected readonly StorageDefinition Definition;

    public BaseStorage(StorageDefinition definition, ItemList itemList, int index)
    {
        Definition = definition;
        _items = itemList;
        _index = index;
        SupportedItems = SupportedItemsOf(itemList, definition);

        for (var slotNumber = 0; slotNumber < definition.Slots; slotNumber++)
        {
            Slots.Add(new StorageSlot());
        }
    }

    public Position? Pos { get; init; }

    public List<StorageSlot> Slots { get; } = [];

    public List<ItemWrapper> SupportedItems { get; }

    public string Description => $"{Definition.Name} #{_index}";

    public int TotalStored => Slots.Sum(slot => slot.GetTotalStored());

    public virtual void SetSaveData(StorageSaveData saveData)
    {
        var slotCount = Math.Max(Slots.Count, saveData.Storages.Count);
        for (var slotNumber = 0; slotNumber < slotCount; slotNumber++)
        {
            if (slotNumber == Slots.Count)
            {
                Slots.Add(new StorageSlot());
            }

            var storedItems = Slots[slotNumber].StoredItems;
            storedItems.Clear();
            if (slotNumber < saveData.Storages.Count)
            {
                storedItems.AddRange(saveData.Storages[slotNumber].ItemBlocks.Select(StoredItemOf));
            }

            if (storedItems.Count == 0)
            {
                storedItems.Add(new StoredItem(null, 0, SupportedItems, Definition.MaxPerSlot));
            }
        }
    }

    private StoredItem StoredItemOf(StorageItemBlock itemBlock)
    {
        var candidates = SupportedItems.FindAll(supportedItem =>
            supportedItem.Item.Id == itemBlock.ItemId
        );
        var selectedItem =
            candidates.Count == 1 || itemBlock.UniqueItems.Count == 0
                ? candidates.FirstOrDefault()
                : candidates.Find(candidate =>
                    candidate.FoodSpoilStorageModuleWrapper is { } moduleWrapper
                    && itemBlock.HasModuleEqualTo(moduleWrapper.FoodSpoilStorageModule)
                );

        return new StoredItem(
            selectedItem
                ?? new ItemWrapper(
                    _items.GetItemOrUnknown(itemBlock.ItemId),
                    Definition.MaxPerSlot,
                    Definition.PreferHolder
                ),
            itemBlock.TotalCount,
            SupportedItems,
            Definition.MaxPerSlot,
            itemBlock.UniqueItems
        );
    }

    public virtual StorageSaveData ToStorageSaveData()
    {
        return new StorageSaveData
        {
            Id = Definition.Id,
            Storages =
            [
                .. Slots.Select(slot => new StorageBlock
                {
                    ItemBlocks =
                    [
                        .. slot
                            .StoredItems.Select(storedItem => storedItem.ToItemBlock())
                            .OfType<StorageItemBlock>(),
                    ],
                }),
            ],
        };
    }

    public virtual void SetAllToMax()
    {
        foreach (var storedItem in Slots.SelectMany(slot => slot.StoredItems))
        {
            storedItem.Fill();
        }
    }

    public int GetStorageTypeId()
    {
        return Definition.Id;
    }

    public void ApplyFrom(IStorage storage)
    {
        var slotCount = Slots.Count;
        SetSaveData(storage.ToStorageSaveData());
        Slots.RemoveRange(slotCount, Slots.Count - slotCount);
    }

    private static List<ItemWrapper> SupportedItemsOf(
        ItemList itemList,
        StorageDefinition definition
    )
    {
        var restrictedItemIds = definition.RestrictedItemIds;
        var isShelf = definition.Type == StorageType.Items;
        if (isShelf && restrictedItemIds?.Count == 0)
        {
            return [];
        }

        var supportedItems = new List<ItemWrapper>();
        foreach (
            var item in itemList.Where(item =>
                restrictedItemIds is { Count: > 0 }
                    ? restrictedItemIds.Contains(item.Id)
                    : !isShelf
                        || (
                            item.IsInventoryItem
                            && (item.StorageMax?.Shelf > 0 || item.StorageMax?.Holder > 0)
                        )
            )
        )
        {
            AddEffectiveSupportedItem(item, definition, supportedItems);
        }

        return isShelf ? [.. supportedItems.OrderBy(item => item.Name)] : supportedItems;
    }

    private static void AddEffectiveSupportedItem(
        Item item,
        StorageDefinition storageDefinition,
        List<ItemWrapper> target
    )
    {
        if (item.FoodSpoilModuleDefinition is { } foodSpoilModule)
        {
            var sourceActorModule =
                storageDefinition.Type == StorageType.Food
                    ? item.SourceActorModuleDefinition?.BuildNewModuleWithDefaults()
                    : null;
            target.AddRange(
                from variant in foodSpoilModule.Variants
                select new ItemWrapper(
                    item,
                    storageDefinition.MaxPerSlot,
                    storageDefinition.PreferHolder,
                    BuildFoodSpoilStorageModuleWrapper(foodSpoilModule, item.Id, variant),
                    sourceActorModule
                )
            );
        }
        else
        {
            target.Add(
                new ItemWrapper(item, storageDefinition.MaxPerSlot, storageDefinition.PreferHolder)
            );
        }
    }

    private static FoodSpoilStorageModuleWrapper BuildFoodSpoilStorageModuleWrapper(
        ItemModule foodSpoilModule,
        int itemId,
        int variant
    )
    {
        var storageModule = new FoodSpoilStorageModule(foodSpoilModule.ModuleId, variant);
        return new FoodSpoilStorageModuleWrapper(storageModule, itemId, variant);
    }
}
