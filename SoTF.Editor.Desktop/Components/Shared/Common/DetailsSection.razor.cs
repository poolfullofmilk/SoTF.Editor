using Microsoft.AspNetCore.Components;

namespace SoTF.Editor.Desktop.Components.Shared.Common;

public sealed partial class DetailsSection
{
    [Parameter]
    public required string Title { get; set; }

    [Parameter]
    public bool HostOnly { get; set; }

    [Parameter]
    public required RenderFragment ChildContent { get; set; }
}
