using Microsoft.AspNetCore.Components;
using MudBlazor;

namespace SoTF.Editor.Desktop.Components.Shared.Dialogs;

public sealed partial class YesNoDialog
{
    [CascadingParameter]
    public required IMudDialogInstance MudDialog { get; set; }

    [Parameter]
    public required string Message { get; set; }

    [Parameter]
    public bool Removes { get; set; }

    private void Yes()
    {
        MudDialog.Close(DialogResult.Ok(true));
    }

    private void No()
    {
        MudDialog.Cancel();
    }
}
