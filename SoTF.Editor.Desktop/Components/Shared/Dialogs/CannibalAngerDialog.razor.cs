using Microsoft.AspNetCore.Components;
using MudBlazor;
using SoTF.Editor.Data.ViewModels;
using SoTF.Editor.Services.Savegames;

namespace SoTF.Editor.Desktop.Components.Shared.Dialogs;

public sealed partial class CannibalAngerDialog
{
    [CascadingParameter]
    public required IMudDialogInstance MudDialog { get; set; }

    [Inject]
    public required MainViewModel MainViewModel { get; set; }

    [Inject]
    public required ISnackbar Snackbar { get; set; }

    private CannibalMood? _mood;
    private int _level;

    protected override void OnInitialized()
    {
        _mood = MainViewModel.ReadCannibalMood();
        _level = Math.Clamp(_mood?.Average ?? 0, 0, 100);
    }

    private void Apply()
    {
        Snackbar.Add(MainViewModel.SetCannibalAnger(_level), Severity.Info);
        MudDialog.Close();
    }
}
