using Microsoft.AspNetCore.Components;
using MudBlazor;
using SoTF.Editor.Data.Helpers;
using SoTF.Editor.Data.Models.Actors;
using SoTF.Editor.Data.Models.SaveData.Actor;
using SoTF.Editor.Desktop.Components.Shared.Dialogs;
using SoTF.Editor.Services.Pages;

namespace SoTF.Editor.Desktop.Components.Shared.Common;

public sealed partial class FollowerPanel : EditorPageBase
{
    [Parameter]
    public int TypeId { get; set; }

    [Parameter]
    public required string Name { get; set; }

    [Parameter]
    public required string ImageUrl { get; set; }

    [Inject]
    public required FollowerPageViewModel FollowerPage { get; set; }

    [Inject]
    public required PlayerPageViewModel PlayerPage { get; set; }

    [Inject]
    public required ISnackbar Snackbar { get; set; }

    private FollowerState Follower => FollowerPage.StateOf(TypeId);

    private List<FollowerState> Copies => FollowerPage.CopiesOf(TypeId);

    private bool IsSpawnedCopy => Copies.IndexOf(Follower) > 0;

    private bool PlayerOnSurface => !PlayerPage.PlayerState.Pos.Area.IsUnderground();

    private bool InSave => Follower.UniqueId != null;

    private bool CanFillBars =>
        InSave
        && new[]
        {
            Follower.Health,
            Follower.Fullness,
            Follower.Hydration,
            Follower.Energy,
            Follower.Affection,
        }.Any(bar => bar < 100);

    private bool HasArrival => MainViewModel.ArrivalPosition() != null;

    private bool CanRevive =>
        Copies.Count == 0
            ? Follower.IsMarkedDead && HasArrival
            : Copies.Exists(copy => FollowerState.CanRevive(copy.State));

    private Data.Models.Position? MapPosition => InSave ? Follower.Pos : null;

    private bool IsInfluenceChanged(Influence influence, string propertyName)
    {
        return FollowerPage.IsChanged(Follower, influence, propertyName);
    }

    private string CopyLabel(FollowerState copy)
    {
        return $"{Name} {Copies.IndexOf(copy) + 1}";
    }

    private void MoveToPlayer()
    {
        if (!PlayerOnSurface)
        {
            Snackbar.Add(AppText.Get("FollowersStayOutside"), Severity.Warning);
            return;
        }

        FollowerPageViewModel.MoveTo(Follower, PlayerPage.PlayerState.Pos);
    }

    private void Revive()
    {
        Snackbar.Add(MainViewModel.ReviveFollower(Follower.TypeId), Severity.Info);
    }

    private async Task RemoveCopyAsync()
    {
        if (await ConfirmAsync("RemoveCopy", "RemoveCopyText", true))
        {
            MainViewModel.RemoveFollower(Follower);
        }
    }

    private async Task SpawnAsync()
    {
        if (!HasArrival)
        {
            Snackbar.Add(AppText.Get("NoArrival"), Severity.Warning);
            return;
        }

        if (
            !await DialogService.ConfirmAsync(
                AppText.Format("SpawnFollower", Name),
                AppText.Get("SpawnFollowersWarning")
            )
        )
        {
            return;
        }

        if (MainViewModel.SpawnFollower(Follower.TypeId))
        {
            Snackbar.Add(AppText.Format("FollowerSpawned", Name), Severity.Success);
        }
        else
        {
            Snackbar.Add(AppText.Get("UnableToSpawnFollowers"), Severity.Error);
        }
    }
}
