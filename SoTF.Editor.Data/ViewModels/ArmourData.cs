using SoTF.Editor.Data.Models;
using SoTF.Editor.Data.Models.SaveData.Armour;
using SoTF.Editor.Data.Resources;

namespace SoTF.Editor.Data.ViewModels;

public sealed class ArmourData(ArmourPieceModel armourPieceModel, Item? item)
{
    private static readonly DefaultMinMax s_unknownDurability = new();

    public ArmourPieceModel ArmourPiece { get; } = armourPieceModel;

    public Item? Item { get; private set; } = item;

    public int Id => Item?.Id ?? ArmourPiece.ItemId;

    public string Name => Item?.Name ?? AppText.Get("UnknownItem");

    public int Slot => ArmourPiece.Slot;

    public bool HasKnownDurability => Item?.Durability is not null;

    public int MinDurability => Durability.Min;
    public int MaxDurability => Durability.Max;
    public int DefaultDurability => Durability.Default;

    private DefaultMinMax Durability => Item?.Durability ?? s_unknownDurability;

    public void ChangeType(Item? type)
    {
        if (type == null || type.Id == Id)
        {
            return;
        }

        Item = type;
        ArmourPiece.ItemId = type.Id;
        ArmourPiece.RemainingArmourpoints = DefaultDurability;
    }
}
