using Microsoft.AspNetCore.Components;

namespace SoTF.Editor.Desktop.Components.Shared.Common;

public sealed partial class WarningAlert
{
    [Parameter]
    public required string Text { get; set; }
}
