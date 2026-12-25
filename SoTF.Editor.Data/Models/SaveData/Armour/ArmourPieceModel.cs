namespace SoTF.Editor.Data.Models.SaveData.Armour;

public sealed record ArmourPieceModel
{
    public float RemainingArmourpoints { get; set; }

    public int ItemId { get; set; }
    public int Slot { get; set; }
}
