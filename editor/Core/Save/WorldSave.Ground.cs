namespace TerrainEditor.Save;

public sealed partial class WorldSave
{
    /// <summary>
    /// Each zone's ground data as the game uses it, by zone. Of two or more terrain objects in one zone the game keeps the
    /// one with the most operations and removes the others as the zone loads (TerrainComp sorts them by their count, in
    /// the order they loaded, and keeps the last), so that is the one taken here; of equal counts, the last in the save,
    /// as the nearest the files tell of the order the game loads them in. Only whole zones (65 × 65 heights and paints)
    /// are taken; damaged ones are left out.
    /// </summary>
    public Dictionary<(int X, int Z), TerrainZone> GroundZones()
    {
        var zones = new Dictionary<(int X, int Z), TerrainZone>();
        foreach (TerrainZone z in TerrainZones)
        {
            if (Keeps(z, zones.GetValueOrDefault((z.ZoneX, z.ZoneZ))))
            {
                zones[(z.ZoneX, z.ZoneZ)] = z;
            }
        }
        return zones;
    }

    /// <summary>
    /// The ground data the game uses in zone (x, z) (see <see cref="GroundZones"/>); null when it has none. Looks through
    /// every terrain object: for many zones, take <see cref="GroundZones"/> once.
    /// </summary>
    /// <param name="x">Zone x.</param>
    /// <param name="z">Zone z.</param>
    public TerrainZone? GroundAt(int x, int z)
    {
        TerrainZone? kept = null;
        foreach (TerrainZone t in TerrainZones)
        {
            if (t.ZoneX == x && t.ZoneZ == z && Keeps(t, kept))
            {
                kept = t;
            }
        }
        return kept;
    }

    /// <summary>
    /// Whether the game keeps this terrain object over the one kept so far in its zone (read later in the save): it is
    /// whole and has at least as many operations (see <see cref="GroundZones"/>).
    /// </summary>
    /// <param name="candidate">The terrain object read now.</param>
    /// <param name="kept">The one kept so far in its zone; null for none.</param>
    private static bool Keeps(TerrainZone candidate, TerrainZone? kept) =>
        candidate.ModifiedHeight.Length == Editing.EditStore.Cells && candidate.ModifiedPaint.Length == Editing.EditStore.Cells
        && (kept == null || candidate.Operations >= kept.Operations);
}
