using SoTF.Editor.Data.Models.SaveData.Storage;

namespace SoTF.Editor.Data.Models.Storage;

public sealed class FoodStorage(StorageDefinition definition, ItemList itemList, int index)
    : BaseStorage(definition, itemList, index)
{
    private const int DefaultItemIdForUnselectedSlot = 436;
    private const int DefaultVariantForUnselectedSlot = 4;

    public override void SetSaveData(StorageSaveData saveData)
    {
        base.SetSaveData(
            new StorageSaveData
            {
                Storages =
                [
                    .. saveData
                        .Storages.SelectMany(storageBlock => storageBlock.ItemBlocks)
                        .SelectMany(PlacesOf)
                        .Select(place => new StorageBlock { ItemBlocks = [place] }),
                ],
            }
        );
    }

    private static IEnumerable<StorageItemBlock> PlacesOf(StorageItemBlock itemBlock)
    {
        return itemBlock.UniqueItems.Count == 0
            ? [itemBlock]
            : itemBlock.UniqueItems.Select(uniqueItem => new StorageItemBlock
            {
                ItemId = itemBlock.ItemId,
                TotalCount = 1,
                UniqueItems = [uniqueItem],
            });
    }

    public override StorageSaveData ToStorageSaveData()
    {
        return new StorageSaveData
        {
            Id = Definition.Id,
            Storages =
            [
                new StorageBlock
                {
                    ItemBlocks =
                    [
                        .. base.ToStorageSaveData()
                            .Storages.SelectMany(storageBlock => storageBlock.ItemBlocks)
                            .GroupBy(place => place.ItemId)
                            .Select(places => new StorageItemBlock
                            {
                                TotalCount = places.Sum(place => place.TotalCount),
                                ItemId = places.Key,
                                UniqueItems = [.. places.SelectMany(place => place.UniqueItems)],
                            }),
                    ],
                },
            ],
        };
    }

    public override void SetAllToMax()
    {
        foreach (var storedItem in Slots.SelectMany(slot => slot.StoredItems))
        {
            storedItem.Fill(
                storedItem.SupportedItems.FirstOrDefault(wrapper =>
                    wrapper.Item.Id == DefaultItemIdForUnselectedSlot
                    && wrapper.FoodSpoilStorageModuleWrapper?.FoodSpoilStorageModule
                        is { CurrentState: DefaultVariantForUnselectedSlot }
                )
            );
        }
    }
}
