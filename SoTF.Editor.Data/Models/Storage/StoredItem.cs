using SoTF.Editor.Data.Models.SaveData.Storage;
using SoTF.Editor.Data.Models.SaveData.Storage.Module;

namespace SoTF.Editor.Data.Models.Storage;

public sealed class StoredItem
{
    private readonly int? _maxPerSlot;

    private int _loadedCount;
    private List<UniqueItem> _uniqueItems = [];

    public int Count { get; set; }

    public StoredItem(
        ItemWrapper? item,
        int count,
        List<ItemWrapper> supportedItems,
        int? maxPerSlot,
        List<UniqueItem>? uniqueItems = null,
        int? blockIndex = null
    )
    {
        _maxPerSlot = maxPerSlot;
        SelectedItem = item;
        Count = count;
        SupportedItems = supportedItems;
        _uniqueItems = uniqueItems ?? [];
        _loadedCount = count;
        BlockIndex = blockIndex;
    }

    public List<ItemWrapper> SupportedItems { get; }

    public int? BlockIndex { get; private set; }

    public int Max => Math.Max(_maxPerSlot ?? SelectedItem?.Max ?? 0, _loadedCount);

    public ItemWrapper? SelectedItem
    {
        get;
        set
        {
            if (Equals(field, value))
            {
                return;
            }

            field = value;
            _uniqueItems = [];
            _loadedCount = -1;
            BlockIndex = null;
            Count = value == null ? 0 : Max;
        }
    }

    public StorageItemBlock? ToItemBlock()
    {
        return Count == 0 || SelectedItem is not { } item
            ? null
            : new StorageItemBlock
            {
                TotalCount = Count,
                ItemId = item.Item.Id,
                UniqueItems = UniqueItemsToSave(),
            };
    }

    private List<UniqueItem> UniqueItemsToSave()
    {
        if (Count == _loadedCount)
        {
            return _uniqueItems;
        }

        var uniqueItems = _uniqueItems.Take(Count).ToList();
        while (uniqueItems.Count < Count && NewUniqueItem() is { } uniqueItem)
        {
            uniqueItems.Add(uniqueItem);
        }

        return uniqueItems;
    }

    private UniqueItem? NewUniqueItem()
    {
        if (SelectedItem?.FoodSpoilStorageModuleWrapper is { } moduleWrapper)
        {
            List<BaseStorageModule> modules = [moduleWrapper.FoodSpoilStorageModule];
            if (SelectedItem.SourceActorStorageModule is { } sourceActorModule)
            {
                modules.Add(sourceActorModule);
            }

            return new UniqueItem { Modules = modules };
        }

        return _uniqueItems.Count > 0 ? new UniqueItem { Modules = _uniqueItems[0].Modules } : null;
    }

    public void Clear()
    {
        SelectedItem = null;
    }

    public void SetToMax()
    {
        if (HasItem())
        {
            Count = Math.Max(Count, Max);
        }
    }

    public void Fill(ItemWrapper? preferred = null)
    {
        if (!HasItem())
        {
            SelectedItem = preferred ?? SupportedItems.MinBy(item => item.Name);
        }
        else
        {
            SetToMax();
        }
    }

    public bool CanFill()
    {
        return HasItem() ? Count < Max : SupportedItems.Count > 0;
    }

    public bool HasItem()
    {
        return SelectedItem != null;
    }
}
