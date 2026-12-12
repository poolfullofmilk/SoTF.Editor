using MudBlazor;

namespace SoTF.Editor.Desktop.Components.Shared.Common;

public sealed class RoundedCheckBox<T> : MudCheckBox<T>
{
    public RoundedCheckBox()
    {
        // MudBlazor's Own Are The Filled Ones
        CheckedIcon = Icons.Material.Rounded.CheckBox;
        UncheckedIcon = Icons.Material.Rounded.CheckBoxOutlineBlank;
        IndeterminateIcon = Icons.Material.Rounded.IndeterminateCheckBox;
    }
}
