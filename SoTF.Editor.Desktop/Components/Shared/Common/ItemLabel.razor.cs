using Microsoft.AspNetCore.Components;

namespace SoTF.Editor.Desktop.Components.Shared.Common;

public sealed partial class ItemLabel
{
    [Parameter]
    public required string Name { get; set; }

    [Parameter]
    public string? Detail { get; set; }

    [Parameter]
    public string? ImageUrl { get; set; }

    [Parameter]
    public bool Round { get; set; }

    [Parameter]
    public bool Changed { get; set; }

    [Parameter]
    public string? Highlight { get; set; }

    private string ImageClass => Round ? "thumb thumb-round" : "thumb rounded-thumb";
}
