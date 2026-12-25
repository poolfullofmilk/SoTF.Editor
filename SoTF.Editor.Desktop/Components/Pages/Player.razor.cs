using Microsoft.AspNetCore.Components;
using MudBlazor;
using SoTF.Editor.Data.Helpers;
using SoTF.Editor.Data.Models;
using SoTF.Editor.Data.Models.Actors;
using SoTF.Editor.Data.ViewModels;
using SoTF.Editor.Desktop.Components.Shared.Common;
using SoTF.Editor.Services.Pages;

namespace SoTF.Editor.Desktop.Components.Pages;

public sealed partial class Player : EditorPageBase
{
    private const float DefaultMaxHealthCeiling = 300;

    private const string DurabilityStyle = "width:120px;flex-shrink:0";
    private const string ActionsStyle = "width:128px;flex-shrink:0";

    [Inject]
    public required PlayerPageViewModel PlayerPage { get; set; }

    [Inject]
    public required ArmorPageViewModel ArmorPage { get; set; }

    [Inject]
    public required FollowerPageViewModel FollowerPage { get; set; }

    [Inject]
    public required InventoryPageViewModel InventoryPage { get; set; }

    [Inject]
    public required IJsApiService JsApiService { get; set; }

    [Inject]
    public required ISnackbar Snackbar { get; set; }

    private PlayerState State => PlayerPage.PlayerState;

    private float MaxHealthCeiling => Math.Max(DefaultMaxHealthCeiling, State.MaxHealth);

    private string? CurrentHealthWarning =>
        State.CurrentHealth >= State.MaxHealth && State.StrengthLevel < PlayerState.MaxStrengthLevel
            ? AppText.Get("CurrentHealthAtMax")
            : null;

    private bool CanAddPiece => ArmorPage.FreeSlots.Any();

    private static bool IsDefault(ArmourData armour)
    {
        return armour.ArmourPiece.RemainingArmourpoints == armour.DefaultDurability;
    }

    private string UnequipText(ArmourData armour)
    {
        if (ArmorPage.CanMoveToInventory(armour))
        {
            return AppText.Get("UnequipText");
        }

        return InventoryPage.ItemOf(armour.Id) is { } item
            ? AppText.Format("UnequipFull", item.Max)
            : AppText.Get("UnequipUnknown");
    }

    private string WearText(InventoryItem item)
    {
        if (!InventoryPage.IsHeld(item))
        {
            return AppText.Get("WearNoneLeft");
        }

        return ArmorPage.FreeSlots.Any() ? AppText.Get("WearText") : AppText.Get("WearAllWorn");
    }

    private async Task CopyCoordinatesAsync()
    {
        await JsApiService.CopyToClipboardAsync(PositionText.Format(State.Pos));
        Snackbar.Add(AppText.Get("CoordinatesCopied"), Severity.Info);
    }

    private async Task DeleteArmourAsync(ArmourData armour)
    {
        if (await ConfirmAsync("DeleteArmour", "DeleteArmourText", true))
        {
            ArmorPage.RemoveArmour(armour);
        }
    }

    private async Task DeleteFromInventoryAsync(InventoryItem item)
    {
        if (await ConfirmAsync("DeleteArmour", "DeleteArmourText", true))
        {
            ArmorPage.DeleteFromInventory(item);
        }
    }

    private static bool CanMoveTo(FollowerState follower)
    {
        return follower.UniqueId != null && follower.Pos.Area.TakesPlayer;
    }
}
