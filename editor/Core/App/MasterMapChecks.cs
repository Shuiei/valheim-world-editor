using ValheimGen;
using K = TerrainEditor.App.MasterMap.Kind;

namespace TerrainEditor.App;

/// <summary>
/// What would not work in the world a master map draws, said before it is made: from the drawing alone (the start on
/// water or off the Meadows, a biome not drawn and what the game keeps there, no Black Forest coast for the tin, land as
/// high as mountains outside the Mountain, a marker off its ground), and from the world the editor makes of it (the
/// places and dungeons the game cannot lay out, or lays out few of: the game's own rules, as the World view lays them
/// out).
/// </summary>
public static class MasterMapChecks
{
    /// <summary>How near (in cells, about 30 m) Black Forest must be to water to count as its coast, where the tin is.</summary>
    private const int CoastCells = 3;

    /// <summary>Black Forest coast cells under which the tin is said to be scarce (about 1 km of coast).</summary>
    private const int ScarceTin = 100;

    /// <summary>The share of a dungeon kind's number the game lays out under which it is said to be few.</summary>
    private const float FewDungeons = 0.25f;

    /// <summary>How far (metres) a marked place may be laid out from its marker before the check says so.</summary>
    public const float FarFromMarker = 300f;

    /// <summary>Cells of high ground outside the Mountain (about 1 hectare) under which it is not said.</summary>
    public const int FewHighCells = 100;

    /// <summary>The Fuling villages (the black metal's): the game's location kind.</summary>
    public const string FulingVillage = "GoblinCamp2";

    /// <summary>What the drawing alone tells: each a warning, in both languages; none when all is well.</summary>
    /// <param name="map">The drawing.</param>
    public static List<Said> OfMap(MasterMap map)
    {
        var said = new List<Said>();
        if (map.StartsDrawn > 1)
        {
            said.Add(Said.Of("masterMap.check.manyStarts", map.StartsDrawn));
        }
        foreach (var marker in map.MarkedTwice.Order())
        {
            said.Add(Said.Of("masterMap.check.markerTwice", Lang.T(MasterMap.Markers[(int)marker].Key)));
        }
        var (column, row) = map.Start ?? MasterMap.CellOf(0f, 0f);
        K start = map.At(column, row);
        if (MasterMap.IsWater(start))
        {
            said.Add(Said.Of(map.Start == null ? "masterMap.check.middleWater" : "masterMap.check.startWater"));
        }
        else if (start != K.Meadows)
        {
            said.Add(Said.Of(map.Start == null ? "masterMap.check.middleNotMeadows" : "masterMap.check.startNotMeadows", Lang.T(MasterMap.Legend[(int)start].Key)));
        }
        int[] counts = map.Counts();
        foreach (var e in MasterMap.Legend.Where(e => !MasterMap.IsWater(e.Kind) && e.Kind != K.DeepNorth))
        {
            if (counts[(int)e.Kind] == 0)
            {
                said.Add(Said.Of("masterMap.check.missing", Lang.T(e.Key), Lang.T(HoldsKey(e.Kind))));
            }
        }
        if (HighGround(map) is { } high)
        {
            int[] byKind = new int[MasterMap.Legend.Count];
            int cells = 0;
            for (int i = 0; i < high.Length; i++)
            {
                if (high[i])
                {
                    byKind[map.Cells[i]]++;
                    cells++;
                }
            }
            if (cells >= FewHighCells)
            {
                int most = Array.IndexOf(byKind, byKind.Max());
                double km2 = cells * (double)MasterMap.CellMetres * MasterMap.CellMetres / 1e6;
                said.Add(Said.Of("masterMap.check.highGround", km2.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture), Lang.T(MasterMap.Legend[most].Key)));
            }
        }
        foreach (var (marker, (mc, mr)) in map.Marked)
        {
            var m = MasterMap.Markers[(int)marker];
            K under = map.At(mc, mr);
            if (MasterMap.IsWater(under))
            {
                said.Add(Said.Of("masterMap.check.markerWater", Lang.T(m.Key), Lang.T(MasterMap.Legend[(int)m.Biome].Key)));
            }
            else if (under != m.Biome)
            {
                said.Add(Said.Of("masterMap.check.markerBiome", Lang.T(m.Key), Lang.T(MasterMap.Legend[(int)under].Key), Lang.T(MasterMap.Legend[(int)m.Biome].Key)));
            }
        }
        if (counts[(int)K.BlackForest] > 0)
        {
            int coast = Coast(map, K.BlackForest);
            if (coast == 0)
            {
                said.Add(Said.Of("masterMap.check.noTin"));
            }
            else if (coast < ScarceTin)
            {
                said.Add(Said.Of("masterMap.check.littleTin"));
            }
        }
        return said;
    }

    /// <summary>
    /// The land outside the Mountain that is as high as the game's mountains (a heightmap's height over
    /// <see cref="DrawnWorlds.DrawnLand.MountainFoot"/>): there the game makes no snow and no Mountain creatures, the
    /// biome being the one drawn. Null when there is none, or no heightmap (land drawn without one never rises so high
    /// outside the Mountain).
    /// </summary>
    /// <param name="map">The drawing.</param>
    /// <returns>Each cell's flag, row by row as <see cref="MasterMap.Cells"/>, or null.</returns>
    public static bool[]? HighGround(MasterMap map)
    {
        if (map.Heights is not { } heights)
        {
            return null;
        }
        bool[] high = new bool[map.Cells.Length];
        bool any = false;
        for (int i = 0; i < high.Length; i++)
        {
            var k = (K)map.Cells[i];
            if (k != K.Mountain && !MasterMap.IsWater(k) && DrawnWorlds.DrawnLand.ContinentOf(heights[i]) > DrawnWorlds.DrawnLand.MountainFoot)
            {
                high[i] = true;
                any = true;
            }
        }
        return any ? high : null;
    }

    /// <summary>The text key of what the game keeps in a biome (its boss, trader, metal and dungeons).</summary>
    private static string HoldsKey(K kind) => kind switch
    {
        K.Meadows => "masterMap.check.holds.Meadows",
        K.BlackForest => "masterMap.check.holds.BlackForest",
        K.Swamp => "masterMap.check.holds.Swamp",
        K.Mountain => "masterMap.check.holds.Mountain",
        K.Plains => "masterMap.check.holds.Plains",
        K.Mistlands => "masterMap.check.holds.Mistlands",
        _ => "masterMap.check.holds.AshLands",
    };

    /// <summary>How many cells of a kind are within <see cref="CoastCells"/> of water (any of the legend's).</summary>
    internal static int Coast(MasterMap map, K kind)
    {
        int n = MasterMap.Size, coast = 0;
        for (int row = 0; row < n; row++)
        {
            for (int col = 0; col < n; col++)
            {
                if (map.At(col, row) == kind && NearWater(map, col, row))
                {
                    coast++;
                }
            }
        }
        return coast;
    }

    /// <summary>Whether a cell has water within <see cref="CoastCells"/>.</summary>
    private static bool NearWater(MasterMap map, int col, int row)
    {
        for (int dy = -CoastCells; dy <= CoastCells; dy++)
        {
            for (int dx = -CoastCells; dx <= CoastCells; dx++)
            {
                int x = col + dx, y = row + dy;
                if (x >= 0 && y >= 0 && x < MasterMap.Size && y < MasterMap.Size && MasterMap.IsWater(map.At(x, y)))
                {
                    return true;
                }
            }
        }
        return false;
    }

    /// <summary>
    /// What the world made of the drawing tells: the dungeons the game lays out none or few of, no Sunken Crypts (no
    /// iron), no Fuling villages (no black metal). None when all is well. The places with nowhere to go (the start, a
    /// boss's altar, a trader) are the World card's to name.
    /// </summary>
    /// <param name="placed">Every place laid out, by the game's location kind (prefab): the preview's landmarks and dungeons.</param>
    /// <param name="rules">The game's location rules (how many of each kind it lays out in a world).</param>
    public static List<Said> OfWorld(IReadOnlyCollection<(string Prefab, int Count)> placed, LocationRuleSet rules)
    {
        var said = new List<Said>();
        var count = placed.ToDictionary(p => p.Prefab, p => p.Count);
        int Of(string prefab) => count.GetValueOrDefault(prefab);
        foreach (var (name, _, prefabs) in SeedPreview.Dungeons)
        {
            int wanted = rules.Locations.Where(r => prefabs.Contains(r.Prefab) && r.Enable != 0).Sum(r => r.Quantity);
            int got = prefabs.Sum(Of);
            if (wanted == 0)
            {
                continue;
            }
            if (got == 0)
            {
                said.Add(Said.Of("masterMap.check.noDungeon", Lang.T(DungeonKey(name))));
            }
            else if (got < wanted * FewDungeons)
            {
                said.Add(Said.Of("masterMap.check.fewDungeons", Lang.T(DungeonKey(name)), got, wanted));
            }
        }
        if (Of("SunkenCrypt4") == 0 && rules.Locations.Any(r => r.Prefab == "SunkenCrypt4"))
        {
            said.Add(Said.Of("masterMap.check.noIron"));
        }
        if (Of(FulingVillage) == 0 && rules.Locations.Any(r => r.Prefab == FulingVillage))
        {
            said.Add(Said.Of("masterMap.check.noBlackMetal"));
        }
        return said;
    }

    /// <summary>
    /// Where the world made of the drawing puts the places marked: a place the game laid out none of, or far from its
    /// marker (the ground there is not of its biome, its height or its slope, and the search found some further out). None when each is at its marker.
    /// </summary>
    /// <param name="map">The drawing.</param>
    /// <param name="placed">The places laid out, by the game's location kind (prefab), where.</param>
    /// <param name="stretch">How much bigger the world is than the drawing (Expand World Size's stretch; 1 without).</param>
    /// <param name="radius">The world's radius, metres (a marker past it is pulled in, as the layout does).</param>
    public static List<Said> OfMarkers(MasterMap map, IReadOnlyCollection<(string Prefab, float X, float Z)> placed, float stretch, float radius)
    {
        var said = new List<Said>();
        foreach (var (marker, (column, row)) in map.Marked)
        {
            var m = MasterMap.Markers[(int)marker];
            var (cx, cz) = MasterMap.CenterOf(column, row);
            var (x, z) = SeedLocations.Placer.Inside((cx * stretch, cz * stretch), radius);
            var at = placed.Where(p => p.Prefab == m.Prefab).ToList();
            if (at.Count == 0)
            {
                said.Add(Said.Of("masterMap.check.markerNone", Lang.T(m.Key)));
                continue;
            }
            float nearest = at.Min(p => MathF.Sqrt((p.X - x) * (p.X - x) + (p.Z - z) * (p.Z - z)));
            if (nearest > FarFromMarker)
            {
                said.Add(Said.Of("masterMap.check.markerFar", Lang.T(m.Key), (int)MathF.Round(nearest)));
            }
        }
        return said;
    }

    /// <summary>The text key of a dungeon kind's name (SeedPreview.Dungeons names are ids).</summary>
    private static string DungeonKey(string name) => name switch
    {
        "Burial chambers" => "newWorld.dungeon.burialChambers",
        "Troll caves" => "newWorld.dungeon.trollCaves",
        "Sunken crypts" => "newWorld.dungeon.sunkenCrypts",
        "Frost caves" => "newWorld.dungeon.frostCaves",
        "Infested mines" => "newWorld.dungeon.infestedMines",
        "Charred fortresses" => "newWorld.dungeon.charredFortresses",
        _ => "newWorld.dungeon.hildirs",
    };
}
