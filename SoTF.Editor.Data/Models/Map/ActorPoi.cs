using SoTF.Editor.Data.Models.Actors;

namespace SoTF.Editor.Data.Models.Map;

public sealed class ActorPoi : BasePoi
{
    public ActorPoi(Actor actor)
        : base(actor.Position!)
    {
        Actor = actor;
        IsFollower = ActorType.IsFollower(actor.TypeId);
        Enabled = IsFollower;
    }

    public Actor Actor { get; }

    public bool IsFollower { get; }

    public override string Title => Actor.PrintableTitle;

    public override string Icon => Actor.ActorType?.IconPath ?? DefaultIcon;

    public override int IconZIndex => IsFollower ? 50 : base.IconZIndex;
}
