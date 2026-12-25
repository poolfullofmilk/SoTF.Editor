using SoTF.Editor.Data.Resources;

namespace SoTF.Editor.Data.Models;

public sealed class Area(string name, int areaMask, int graphMask)
{
    public const int UnknownMask = -1;

    public string Name =>
        name switch
        {
            "Surface" => AppText.Get("Surface"),
            "Raft" => AppText.Get("StructureCategoryRaft"),
            _ => name,
        };

    public int AreaMask { get; } = areaMask;
    public int GraphMask { get; } = graphMask;

    public bool TakesPlayer => AreaMask != UnknownMask;
    public bool TakesActors => GraphMask != UnknownMask;

    public bool IsUnderground()
    {
        return AreaMask != 0;
    }

    public override bool Equals(object? obj)
    {
        return obj is Area other && AreaMask == other.AreaMask && GraphMask == other.GraphMask;
    }

    public override int GetHashCode()
    {
        return HashCode.Combine(AreaMask, GraphMask);
    }
}
