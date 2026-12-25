using Microsoft.AspNetCore.Components;
using MudBlazor;
using NLog;
using SoTF.Editor.Data.Models;
using SoTF.Editor.Data.ViewModels;
using SoTF.Editor.Services.Savegames;
using SoTF.Editor.Services.Tools;

namespace SoTF.Editor.Desktop.Components.Shared.Dialogs;

public sealed partial class ItemPlaterDialog
{
    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    [CascadingParameter]
    public required IMudDialogInstance MudDialog { get; set; }

    [Inject]
    public required MainViewModel MainViewModel { get; set; }

    [Inject]
    public required GameData GameData { get; set; }

    [Inject]
    public required ISnackbar Snackbar { get; set; }

    [Inject]
    public required IDialogService DialogService { get; set; }

    private readonly bool _gameRunning = SavegameManager.IsGameRunning();

    private ItemPlaterViewModel _viewModel = null!;

    private IEnumerable<OptionGroup> OptionGroups =>
        [
            new(
                AppText.Get("Items"),
                [
                    new(
                        AppText.Get("ItemsInInventory"),
                        () => _viewModel.ItemsInInventory,
                        value => _viewModel.ItemsInInventory = value
                    ),
                    new(
                        AppText.Get("ItemsInWeaponRacks"),
                        () => _viewModel.ItemsInWeaponRacks,
                        value => _viewModel.ItemsInWeaponRacks = value
                    ),
                    new(
                        AppText.Get("FollowerItems"),
                        () => _viewModel.FollowerItems,
                        value => _viewModel.FollowerItems = value
                    ),
                ]
            ),
            new(
                AppText.Get("Structures"),
                [
                    .. ItemPlaterViewModel.PlatableStructureCategories.Select(category =>
                        Toggle(
                            AppText.Get(TextKeys.StructureCategory(category)),
                            _viewModel.StructureCategories,
                            category
                        )
                    ),
                ]
            ),
            new(
                AppText.Get("Constructions"),
                [
                    .. ItemPlaterViewModel.PlatableConstructionCategories.Select(category =>
                        Toggle(
                            AppText.Get(TextKeys.Construction(category)),
                            _viewModel.ConstructionCategories,
                            category
                        )
                    ),
                ]
            ),
        ];

    protected override void OnInitialized()
    {
        _viewModel = new ItemPlaterViewModel(GameData);
    }

    private async Task ApplyAsync(Func<Savegame, int> plate, string messageKey)
    {
        if (!await DialogService.ConfirmDiscardAsync(MainViewModel))
        {
            return;
        }

        Savegame draft;
        int changedCount;
        try
        {
            MainViewModel.ReloadSavegame();
            if (MainViewModel.SelectedSavegame is not { } savegame)
            {
                return;
            }

            draft = savegame.WithStore(savegame.SavegameStore.Draft());
            changedCount = plate(draft);
            if (changedCount > 0)
            {
                draft.SavegameStore.BackUpLoaded(
                    new() { ["Tools"] = [new Change(AppText.Get("ItemPlater"))] }
                );
                draft.SavegameStore.SaveAllModified();
            }
        }
        catch (Exception exception)
        {
            s_logger.Error(exception, "Failed To Plate Items");
            Snackbar.Add(AppText.Get("UnableToSave"), Severity.Error);
            return;
        }

        MudDialog.Close();
        if (changedCount == 0)
        {
            Snackbar.Add(AppText.Get("NothingToChange"), Severity.Info);
            return;
        }

        Snackbar.Add(AppText.Format(messageKey, changedCount), Severity.Success);
        if (SavegameManager.Load(draft.FullPath) is { } saved)
        {
            MainViewModel.RequestOpen(saved);
        }
    }

    private static Option Toggle<T>(string label, HashSet<T> selected, T value)
    {
        return new Option(
            label,
            () => selected.Contains(value),
            isSelected =>
            {
                if (isSelected)
                {
                    selected.Add(value);
                }
                else
                {
                    selected.Remove(value);
                }
            }
        );
    }

    private sealed record Option(string Label, Func<bool> Get, Action<bool> Set);

    private sealed record OptionGroup(string Title, Option[] Options);
}
