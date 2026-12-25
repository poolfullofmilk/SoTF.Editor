using Microsoft.AspNetCore.Components;
using MudBlazor;

namespace SoTF.Editor.Desktop.Components.Shared.Common;

public sealed partial class EmptyState
{
    [Parameter]
    public string? Icon { get; set; }

    [Parameter]
    public Color Color { get; set; } = Color.Secondary;

    [Parameter]
    public string? Text { get; set; }

    [Parameter]
    public RenderFragment? ChildContent { get; set; }
}
