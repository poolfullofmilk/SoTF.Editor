using MudBlazor;

namespace SoTF.Editor.Desktop.Components.Shared.Common;

public sealed class RoundedSelect<T> : MudSelect<T>
{
    public RoundedSelect()
    {
        // MudBlazor's Own Are The Filled Ones
        OpenIcon = Icons.Material.Rounded.ArrowDropDown;
        CloseIcon = Icons.Material.Rounded.ArrowDropUp;
        CheckedIcon = Icons.Material.Rounded.CheckBox;
        UncheckedIcon = Icons.Material.Rounded.CheckBoxOutlineBlank;
        IndeterminateIcon = Icons.Material.Rounded.IndeterminateCheckBox;
    }
}
