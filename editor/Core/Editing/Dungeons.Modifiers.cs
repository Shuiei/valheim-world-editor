using System.Numerics;

namespace TerrainEditor.Editing;

public static partial class Dungeons
{
    /// <summary>
    /// Which of a placed room's TerrainModifiers the game keeps (those its random parts do not roll away), rolled as the
    /// game rolls the room's parts; null when every one counts (the game's files give no nodes, or they do not match the
    /// modifiers given).
    /// </summary>
    /// <param name="p">The room where its generator's list puts it.</param>
    /// <param name="offsets">Where each modifier the terrain-modifiers catalogue gives the room stands, in that order.</param>
    /// <param name="kind">The generator's kind.</param>
    /// <param name="dungeonPosition">Where the generator stands.</param>
    /// <param name="worldSeed">The world's seed (for a generator that adds its own seed to the rolls).</param>
    public static bool[]? RoomModifiersKept(Placed p, IReadOnlyList<Vector3> offsets, Kind kind, Vector3 dungeonPosition, int worldSeed)
    {
        if (p.Room is not { Modifiers: { } nodes, ModifiersAt: { } at } room || nodes.Length != offsets.Count
            || at.Where((a, i) => Vector3.Distance(a, offsets[i]) > 0.05f).Any())
        {
            return null;
        }
        bool[] off = Rolled(room.Spawns, room.Picks, room.Nodes.Length, kind.Themes, p.Position.Y, RoomSeed(p, kind, dungeonPosition, worldSeed), out _);
        return [.. nodes.Select(n => IsShown(n, room.Nodes, off))];
    }
}
