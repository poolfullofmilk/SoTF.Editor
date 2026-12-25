using SoTF.Editor.Data.Models.SaveData.Storage;

namespace SoTF.Editor.Data.Models.Storage;

public interface IStorage
{
    string Description { get; }
    int TotalStored { get; }
    Position? Pos { get; }
    List<StorageSlot> Slots { get; }
    List<ItemWrapper> SupportedItems { get; }
    void SetSaveData(StorageSaveData saveData);
    StorageSaveData ToStorageSaveData();
    void SetAllToMax();
    int GetStorageTypeId();
    void ApplyFrom(IStorage source);
}
