using MudBlazor;

namespace SoTF.Editor.Desktop.Components.Shared.Common;

public sealed class RoundedChipSet<T> : MudChipSet<T>
{
    public RoundedChipSet()
    {
        // MudBlazor's Own Are The Filled Ones
        CheckedIcon = Icons.Material.Rounded.Check;
        CloseIcon = Icons.Material.Rounded.Cancel;
    }
}
