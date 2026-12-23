using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using MudBlazor;
using SoTF.Editor.Data.Helpers;
using SoTF.Editor.Data.Models;
using SoTF.Editor.Data.Models.Storage;
using SoTF.Editor.Desktop.Components.Shared.Common;
using SoTF.Editor.Services.Pages;

namespace SoTF.Editor.Desktop.Components.Pages;

public partial class Storage : EditorPageBase
{
    [Inject]
    public required StoragePageViewModel StoragePage { get; set; }

    private ItemWrapper? _fillItem;
    private int _fillCount = 1;

    private string? _filter;

    private MudMenu? _slotMenu;
    private StoredItem? _menuSlot;

    protected override void OnInitialized()
    {
        base.OnInitialized();

        StoragePage.SelectedStorage ??= StoragePage
            .StorageCollections.FirstOrDefault()
            ?.Storages.FirstOrDefault();
    }

    private List<(string Title, List<IStorage> Storages)> FilteredCollections()
    {
        return
        [
            .. StoragePage
                .StorageCollections.Select(collection =>
                    (
                        Title: collection.Name,
                        Storages: Formatter.Matches(collection.Name, _filter)
                            ? collection.Storages
                            :
                            [
                                .. collection.Storages.Where(storage =>
                                    Formatter.Matches(storage.Description, _filter)
                                    || HoldsMatch(storage)
                                ),
                            ]
                    )
                )
                .Where(group => group.Storages.Count > 0),
        ];
    }

    private IStorage? SelectedIn(List<(string Title, List<IStorage> Storages)> collections)
    {
        return collections.Any(group => group.Storages.Contains(StoragePage.SelectedStorage!))
            ? StoragePage.SelectedStorage
            : null;
    }

    private async Task OpenSlotMenuAsync(MouseEventArgs args, StoredItem slot)
    {
        _menuSlot = slot;
        if (_slotMenu is { } slotMenu)
        {
            await slotMenu.OpenMenuAsync(args);
        }
    }

    private void PickSlotItem(ItemWrapper item)
    {
        _menuSlot?.SelectedItem = item;
    }

    private static string PictureOf(ItemWrapper item)
    {
        return string.IsNullOrEmpty(item.Item.ImageUrl)
            ? "images/icons/question-mark.svg"
            : item.Item.ImageUrl;
    }

    private bool HoldsMatch(IStorage storage)
    {
        return StoragePageViewModel
            .StoredItemsOf(storage)
            .Any(storedItem =>
                storedItem.SelectedItem is { } item && Formatter.Matches(item.Name, _filter)
            );
    }

    private void SelectStorage(IStorage storage)
    {
        StoragePage.SelectedStorage = storage;
        _fillItem = null;
        _fillCount = 1;
    }

    private async Task FillAllStoragesAsync()
    {
        if (await ConfirmAsync("FillAllStorages", "FillAllStoragesText"))
        {
            StoragePage.FillAllStorages();
        }
    }

    private async Task ApplyToSameTypeAsync(IStorage source)
    {
        if (await ConfirmAsync("ApplyToSameType", "ApplyToSameTypeTooltip"))
        {
            StoragePage.ApplyToAllOfSameType(source);
        }
    }

    private void SelectFillItem(ItemWrapper? item)
    {
        _fillItem = item;
        _fillCount = item?.Max ?? 1;
    }
}
