using System.Numerics;
using TerrainEditor.Editing;

namespace WorldEditor.Tests;

/// <summary>
/// A room to dress by hand in a test: its frame, and the material, biome, style and settings it was planned with.
/// </summary>
internal sealed record DressingRoom(DungeonDresser.Frame Frame, DungeonKit.Material Material, DungeonKit.Biome Biome, DungeonKit.Style Style, DungeonGen.Settings Settings);

/// <summary>
/// The dresser's test setup: a wide room with no doorway near its middle, and the pieces placed at a point.
/// </summary>
internal static class DungeonDresserSupport
{
    /// <summary>
    /// A wide room of a Black Forest dungeon in the style named, with no doorway within eight metres of its middle, so
    /// that furniture placed about the middle is not blocked by a doorway's clear space. Taken from the first seed that has one.
    /// </summary>
    /// <param name="style">The style's name.</param>
    /// <param name="farEndClear">
    /// Also no doorway within six metres of the far end's spots (the middle and both far corners, see
    /// <see cref="FarEndIsClear"/>), so that furniture placed there is not blocked by a doorway's clear space; a wide
    /// room's side walls may have a doorway near its far corners.
    /// </param>
    public static DressingRoom ClearRoom(string style, bool farEndClear = false)
    {
        var biome = DungeonKit.BiomeOf("Black Forest");
        var mat = DungeonKit.MaterialOf(biome.Material);
        var st = DungeonKit.StyleOf(style);
        for (int seed = 1; seed <= 60; seed++)
        {
            var s = new DungeonGen.Settings(Biome: biome.Name, Style: st.Name, Size: 3, Levels: 1, BossKey: false, Seed: seed);
            var plan = DungeonPlanner.Make(s, st, new Random(seed));
            foreach (var sp in plan.Spaces.Where(sp => !sp.Corridor && sp.Shape == DungeonPlan.Shape.Rect))
            {
                var f = new DungeonDresser.Frame(sp, mat, plan.Levels[sp.Level]);
                if (f.HalfA >= 5 && f.HalfD >= 5 && f.Mouths.All(m => Vector2.Distance(new(m.X, m.Z), new(f.Cx, f.Cz)) > 8)
                    && (!farEndClear || FarEndIsClear(f)))
                {
                    return new DressingRoom(f, mat, biome, st, s);
                }
            }
        }
        throw new InvalidOperationException($"No clear room in the {style} style in 60 seeds.");
    }

    /// <summary>
    /// Whether no doorway is within six metres of the far end's spots: the middle of the far end (0, HalfD - 2) and both
    /// far corners (±(HalfA - 1), HalfD - 2), where the quarters and the hall put their furniture.
    /// </summary>
    /// <param name="f">The room's frame.</param>
    /// <returns>True when the far end's spots are clear of doorways.</returns>
    public static bool FarEndIsClear(DungeonDresser.Frame f)
    {
        Vector2[] spots = [new(0, f.HalfD - 2), new(-(f.HalfA - 1), f.HalfD - 2), new(f.HalfA - 1, f.HalfD - 2)];
        return f.Mouths.All(m =>
        {
            var (u, v) = f.Local(m.X, m.Z);
            return spots.All(s => Vector2.Distance(new(u, v), s) > 6);
        });
    }

    /// <summary>Dresses a room as the hall variant named (see <c>DungeonDresser.DressHallAs</c>) and returns the pieces placed.</summary>
    public static DungeonOut DressHall(DressingRoom room, string variant)
    {
        var o = new DungeonOut();
        DungeonDresser.DressHallAs(room.Frame, variant, room.Material, room.Biome, room.Style, room.Settings, new Random(1), o);
        return o;
    }

    /// <summary>Dresses the middle of a room as the cluster kind named (see <c>DungeonDresser.DressClusterAs</c>) and returns the pieces placed.</summary>
    public static DungeonOut DressCluster(DressingRoom room, string kind)
    {
        var o = new DungeonOut();
        DungeonDresser.DressClusterAs(room.Frame, kind, room.Material, room.Biome, room.Style, room.Settings, new Random(1), o);
        return o;
    }

    /// <summary>
    /// Dresses a corner of a room, with nothing else in it and no space kept before its doorways, as the cluster kind
    /// named, the way the rooms' own clusters are. Returns the pieces placed and the corner (local u, v and the way out of it).
    /// </summary>
    /// <param name="room">The room: its material may be another than the one it was planned with.</param>
    /// <param name="kind">The cluster kind.</param>
    /// <param name="seed">What the pieces are drawn from.</param>
    public static (DungeonOut Out, (float U, float V, float Yaw) Corner) DressCorner(DressingRoom room, string kind, int seed)
    {
        var f = room.Frame;
        var (u, v, yaw, _) = f.Corners().First(c => c.Convex);
        var taken = f.Taken.ToList();
        f.Taken.Clear();
        var o = new DungeonOut();
        DungeonDresser.DressClusterAs(f, kind, room.Material, room.Biome, room.Style, room.Settings, new Random(seed), o, (u, v, yaw));
        f.Taken.Clear();
        f.Taken.AddRange(taken);
        return (o, (u, v, yaw));
    }

    /// <summary>The pieces placed at a world point (x and z within a centimetre of it, or as told).</summary>
    public static IEnumerable<DungeonGen.Item> At(DungeonOut o, Vector3 p, float within = 0.01f) =>
        o.Items.Where(i => Vector2.Distance(new(i.Position.X, i.Position.Z), new(p.X, p.Z)) < within);
}
