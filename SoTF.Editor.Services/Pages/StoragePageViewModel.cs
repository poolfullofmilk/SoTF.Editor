using Newtonsoft.Json.Linq;
using NLog;
using SoTF.Editor.Data.Helpers;
using SoTF.Editor.Data.Models;
using SoTF.Editor.Data.Models.SaveData.Storage;
using SoTF.Editor.Data.Models.Storage;
using SoTF.Editor.Data.Resources;
using SoTF.Editor.Services.Savegames;

namespace SoTF.Editor.Services.Pages;

public sealed class StoragePageViewModel
{
    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    private readonly Dictionary<int, AdvancedStorageDefinition> _advancedStorageDefinitions;
    private readonly Dictionary<int, StorageDefinition> _storageDefinitions;
    private readonly ItemList _items;

    public StoragePageViewModel(GameData gameData)
    {
        _items = gameData.Items;
        _storageDefinitions = gameData.StorageDefinitions.ToDictionary(definition => definition.Id);
        _advancedStorageDefinitions = gameData.AdvancedStorageDefinitions.ToDictionary(definition =>
            definition.Id
        );
    }

    public List<StorageCollection> StorageCollections { get; } = [];

    private readonly Dictionary<IStorage, List<string>> _loaded = new(
        ReferenceEqualityComparer.Instance
    );

    public bool HasChanges => _loaded.Keys.Any(IsChanged);

    public IEnumerable<string> ChangedNames =>
        _loaded.Keys.Where(IsChanged).Select(storage => storage.Description);

    public bool IsChanged(IStorage storage)
    {
        return !_loaded.TryGetValue(storage, out var loaded)
            || !loaded.SequenceEqual(ValuesOf(storage));
    }

    public bool IsChanged(IStorage storage, StoredItem storedItem)
    {
        var index = StoredItemsOf(storage).ToList().IndexOf(storedItem);
        return !_loaded.TryGetValue(storage, out var loaded)
            || index < 0
            || index >= loaded.Count
            || loaded[index] != ValueOf(storedItem);
    }

    private static List<string> ValuesOf(IStorage storage)
    {
        return [.. StoredItemsOf(storage).Select(ValueOf)];
    }

    private static string ValueOf(StoredItem storedItem)
    {
        var item = storedItem.SelectedItem;
        var state = item?.FoodSpoilStorageModuleWrapper?.FoodSpoilStorageModule.CurrentState;
        return LoadedValues.Format($"{item?.Item.Id} {state} {storedItem.Count}");
    }

    public IStorage? SelectedStorage { get; set; }

    public void ApplyToAllOfSameType(IStorage source)
    {
        var collection = StorageCollections.FirstOrDefault(collection =>
            collection.StorageTypeId == source.GetStorageTypeId()
        );
        if (collection == null)
        {
            return;
        }

        foreach (var storage in collection.Storages.Where(storage => storage != source))
        {
            storage.ApplyFrom(source);
        }
    }

    public bool HasSameTypeStorages(IStorage source)
    {
        return StorageCollections.Any(collection =>
            collection.StorageTypeId == source.GetStorageTypeId() && collection.Storages.Count > 1
        );
    }

    public static bool CanFillHeldItems(IStorage storage)
    {
        return StoredItemsOf(storage)
            .Any(storedItem => storedItem.HasItem() && storedItem.Count < storedItem.Max);
    }

    public static bool HasStoredItems(IStorage storage)
    {
        return StoredItemsOf(storage).Any(storedItem => storedItem.HasItem());
    }

    public bool CanFillAllStorages()
    {
        return AllStorages().SelectMany(StoredItemsOf).Any(storedItem => storedItem.CanFill());
    }

    public void FillAllStorages()
    {
        foreach (var storage in AllStorages())
        {
            storage.SetAllToMax();
        }
    }

    public static IEnumerable<StoredItem> StoredItemsOf(IStorage storage)
    {
        return storage.Slots.SelectMany(slot => slot.StoredItems);
    }

    public static void ClearAll(IStorage storage)
    {
        foreach (var storedItem in StoredItemsOf(storage))
        {
            storedItem.Clear();
        }
    }

    public static void FillAll(IStorage storage, ItemWrapper selectedItem, int count)
    {
        foreach (var storedItem in StoredItemsOf(storage))
        {
            var candidate =
                storage is AdvancedItemsStorage
                    ? storedItem.SupportedItems.FirstOrDefault(item =>
                        item.Item.Id == selectedItem.Item.Id
                    )
                    : selectedItem;
            if (candidate == null)
            {
                continue;
            }

            storedItem.SelectedItem = candidate;
            storedItem.Count = count;
        }
    }

    public static void FillHeldItems(IStorage storage)
    {
        foreach (var storedItem in StoredItemsOf(storage))
        {
            storedItem.SetToMax();
        }
    }

    private bool IsStorage(int id)
    {
        return _storageDefinitions.ContainsKey(id) || _advancedStorageDefinitions.ContainsKey(id);
    }

    private IStorage NewStorage(StorageSaveData saveData, int index)
    {
        var pos = saveData.Pos;
        if (!_storageDefinitions.TryGetValue(saveData.Id, out var definition))
        {
            return new AdvancedItemsStorage(_advancedStorageDefinitions[saveData.Id], _items, index)
            {
                Pos = pos,
            };
        }

        return definition.Type == StorageType.Food
            ? new FoodStorage(definition, _items, index) { Pos = pos }
            : new BaseStorage(definition, _items, index) { Pos = pos };
    }

    private static JArray? StructuresOf(Savegame savegame)
    {
        return savegame
                .SavegameStore.LoadJsonRaw(SavegameStore.FileType.ScrewStructureInstancesSaveData)
                ?.GetJsonBasedToken(Constants.JsonKeys.ScrewStructureInstances)
                ?["_structures"] as JArray;
    }

    public void Load(Savegame? savegame)
    {
        LoadStorages(savegame);
        _loaded.Clear();
        foreach (var storage in AllStorages())
        {
            _loaded[storage] = ValuesOf(storage);
        }

        var unsupportedIds = string.Join(
            ", ",
            AllStorages()
                .SelectMany(StoredItemsOf)
                .Where(storedItem =>
                    storedItem.SelectedItem is { } item && !storedItem.SupportedItems.Contains(item)
                )
                .Select(storedItem => storedItem.SelectedItem!.Item.Id)
                .Distinct()
        );
        if (unsupportedIds.Length > 0)
        {
            s_logger.Warn($"Kept Unsupported Stored Items Ids={unsupportedIds}");
        }
    }

    public void Revert(Savegame savegame)
    {
        var index = AllStorages().ToList().IndexOf(SelectedStorage!);
        Load(savegame);
        SelectedStorage = AllStorages().ElementAtOrDefault(index);
    }

    private IEnumerable<IStorage> AllStorages()
    {
        return StorageCollections.SelectMany(collection => collection.Storages);
    }

    private void LoadStorages(Savegame? savegame)
    {
        SelectedStorage = null;
        StorageCollections.Clear();
        if (savegame == null || StructuresOf(savegame) is not { } structures)
        {
            return;
        }

        var storageCollectionsById = new Dictionary<int, StorageCollection>();
        foreach (
            var saveData in structures.Select(structure => structure.ToObject<StorageSaveData>())
        )
        {
            if (saveData == null || !IsStorage(saveData.Id))
            {
                continue;
            }

            if (!storageCollectionsById.TryGetValue(saveData.Id, out var storageCollection))
            {
                storageCollection = new StorageCollection(
                    saveData.Id,
                    GameNames.Get(TextKeys.Structure(saveData.Id))
                );
                storageCollectionsById.Add(saveData.Id, storageCollection);
            }

            var storage = NewStorage(saveData, storageCollection.Storages.Count + 1);
            storage.SetSaveData(saveData);
            storageCollection.Storages.Add(storage);
        }

        StorageCollections.AddRange(
            storageCollectionsById.Values.OrderBy(collection => collection.Name)
        );
    }

    public void Update(Savegame savegame)
    {
        if (!HasChanges || StructuresOf(savegame) is not { } structures)
        {
            return;
        }

        var storagesByType = StorageCollections.ToDictionary(
            collection => collection.StorageTypeId,
            collection => collection.Storages
        );
        var countByType = new Dictionary<int, int>();
        var hasChanges = false;
        foreach (var structure in structures)
        {
            if (structure["Id"]?.Value<int>() is not { } typeId || !IsStorage(typeId))
            {
                continue;
            }

            var position = countByType.GetValueOrDefault(typeId);
            countByType[typeId] = position + 1;
            if (
                storagesByType.GetValueOrDefault(typeId)?.ElementAtOrDefault(position)
                is not { } storage
            )
            {
                s_logger.Warn($"Skipped Saving Storages Type={typeId}, Position={position}");
                return;
            }

            if (!IsChanged(storage))
            {
                continue;
            }

            var saveData = storage.ToStorageSaveData();
            if (saveData.Equals(structure.ToObject<StorageSaveData>()))
            {
                continue;
            }

            structure["Storages"] = JToken.FromObject(saveData.Storages);
            hasChanges = true;
        }

        if (hasChanges)
        {
            savegame
                .SavegameStore.LoadJsonRaw(SavegameStore.FileType.ScrewStructureInstancesSaveData)!
                .MarkAsModified(Constants.JsonKeys.ScrewStructureInstances);
        }
    }

    public sealed class StorageCollection(int storageTypeId, string name)
    {
        public int StorageTypeId { get; } = storageTypeId;
        public string Name { get; } = name;

        public List<IStorage> Storages { get; } = [];
    }
}
