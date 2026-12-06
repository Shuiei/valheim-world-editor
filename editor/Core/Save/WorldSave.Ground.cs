namespace TerrainEditor.Save;

public sealed partial class WorldSave
{
    /// <summary>
    /// Each zone's ground data as the game uses it, by zone. Of two or more terrain objects in one zone the game keeps the
    /// one with the most operations and removes the others as the zone loads, so that is the one taken here (of equal
    /// counts, the first in the save). Only whole zones (65 × 65 heights and paints) are taken; damaged ones are left out.
    /// </summary>
    public Dictionary<(int X, int Z), TerrainZone> GroundZones()
    {
        var zones = new Dictionary<(int X, int Z), TerrainZone>();
        foreach (TerrainZone z in TerrainZones)
        {
            if (z.ModifiedHeight.Length != Editing.EditStore.Cells || z.ModifiedPaint.Length != Editing.EditStore.Cells)
            {
                continue;
            }
            if (!zones.TryGetValue((z.ZoneX, z.ZoneZ), out var kept) || z.Operations > kept.Operations)
            {
                zones[(z.ZoneX, z.ZoneZ)] = z;
            }
        }
        return zones;
    }

    /// <summary>The ground data the game uses in zone (x, z) (see <see cref="GroundZones"/>); null when it has none.</summary>
    /// <param name="x">Zone x.</param>
    /// <param name="z">Zone z.</param>
    public TerrainZone? GroundAt(int x, int z)
    {
        TerrainZone? kept = null;
        foreach (TerrainZone t in TerrainZones)
        {
            if (t.ZoneX == x && t.ZoneZ == z && t.ModifiedHeight.Length == Editing.EditStore.Cells && t.ModifiedPaint.Length == Editing.EditStore.Cells
                && (kept == null || t.Operations > kept.Operations))
            {
                kept = t;
            }
        }
        return kept;
    }
}
