using MudBlazor;

namespace SoTF.Editor.Desktop.Components.Shared.Common;

public sealed class RoundedSelect<T> : MudSelect<T>
{
    public RoundedSelect()
    {
        Variant = Variant.Outlined;
        Dense = true;
        OpenIcon = Icons.Material.Rounded.ArrowDropDown;
        CloseIcon = Icons.Material.Rounded.ArrowDropUp;
    }
}
