using SoTF.Editor.Data.Helpers;
using SoTF.Editor.Data.Models.Map;
using SoTF.Editor.Data.Resources;

namespace SoTF.Editor.Data.Models.Actors;

public sealed record ActorType(
    int Id,
    string Classification,
    string? Gender = null,
    string? Image = null,
    string? Icon = null
)
{
    public string IconPath => Icon != null ? $"images/actors/icons/{Icon}" : BasePoi.DefaultIcon;

    public string Name => GameNames.Get(TextKeys.ActorType(Id), "Unknown", Id);

    public string PrintableClassification =>
        AppText.Get(TextKeys.Classification(Classification), AppText.Get("Unknown"));

    public string PrintableGender => Gender == null ? "-" : AppText.Get(TextKeys.Gender(Gender));

    public bool IsCannibal => Classification is "cannibal" or "muddyCannibal";

    public bool Equals(ActorType? other)
    {
        return other is not null && Id == other.Id;
    }

    public override int GetHashCode()
    {
        return Id;
    }

    public static bool IsFollower(int? typeId)
    {
        return typeId is Constants.Actors.KelvinTypeId or Constants.Actors.VirginiaTypeId;
    }
}
