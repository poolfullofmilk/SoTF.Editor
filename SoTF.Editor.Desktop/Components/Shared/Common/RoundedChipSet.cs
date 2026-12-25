using MudBlazor;

namespace SoTF.Editor.Desktop.Components.Shared.Common;

public sealed class RoundedChipSet<T> : MudChipSet<T>
{
    public RoundedChipSet()
    {
        SelectionMode = SelectionMode.MultiSelection;
        Variant = Variant.Text;
        SelectedColor = Color.Info;
        CheckMark = true;
        CheckedIcon = Icons.Material.Rounded.Check;
    }
}
