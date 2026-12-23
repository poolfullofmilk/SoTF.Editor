using MudBlazor;

namespace SoTF.Editor.Desktop.Components.Shared.Common;

public sealed class RoundedChipSet<T> : MudChipSet<T>
{
    public RoundedChipSet()
    {
        CheckedIcon = Icons.Material.Rounded.Check;
        CloseIcon = Icons.Material.Rounded.Cancel;
    }
}
