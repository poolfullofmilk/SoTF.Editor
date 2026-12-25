using Microsoft.AspNetCore.Components;

namespace SoTF.Editor.Desktop.Components.Shared.Common;

public sealed partial class ChangedDot
{
    [Parameter]
    public bool When { get; set; }

    [Parameter]
    public bool Centered { get; set; }

    [Parameter]
    public bool Corner { get; set; }

    [Parameter]
    public bool CardCorner { get; set; }

    private string DotClass =>
        "changed-dot"
        + (Centered ? " centered" : "")
        + (Corner ? " corner" : "")
        + (CardCorner ? " card-corner" : "");
}
