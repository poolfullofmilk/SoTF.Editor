namespace SoTF.Editor.Data.Models;

public sealed class AreaMaskManager(List<Area> areas)
{
    public static readonly Area Surface = new("Surface", 0, 1);

    public Area GetAreaForAreaMask(int areaMask)
    {
        return KnownArea(areaMask) ?? new Area($"??? ({areaMask})", areaMask, Area.UnknownMask);
    }

    public Area? KnownArea(int areaMask)
    {
        return areas.Find(area => area.AreaMask == areaMask);
    }

    public List<Area> CavesSharingGraphMask(Area area)
    {
        if (!area.IsUnderground())
        {
            return [];
        }

        var caves = areas.FindAll(other =>
            other.IsUnderground() && other.GraphMask == area.GraphMask
        );
        return caves.Count > 1 ? caves : [];
    }

    public Area GetAreaForGraphMask(int graphMask)
    {
        return areas.Find(area => area.GraphMask == graphMask)
            ?? new Area($"??? ({graphMask})", Area.UnknownMask, graphMask);
    }

    public IEnumerable<Area> GetAllAreas()
    {
        return areas.OrderBy(area => area.IsUnderground()).ThenBy(area => area.Name);
    }
}
