using TerrainEditor.Editing;

namespace WorldEditor.Tests;

/// <summary>
/// A room made by hand for the dresser's steps: a plain box without a doorway, its first tile at (10, 20) and the way in
/// along +z, so that every spot in it is free and its frame's axes are the world's.
/// </summary>
internal static class DungeonOpenRoom
{
    /// <summary>A Black Forest room of a style, or of a style of no known name.</summary>
    /// <param name="style">The style's name; one the kit does not have is taken as it is, with the Crypt's rules.</param>
    /// <param name="across">Its tiles across (two metres each).</param>
    /// <param name="deep">Its tiles deep.</param>
    /// <param name="tall">Whether it rises through two floors.</param>
    /// <param name="corridor">Whether it is a corridor.</param>
    /// <param name="material">The walls' material.</param>
    public static DressingRoom Of(string style, int across = 6, int deep = 8, bool tall = false, bool corridor = false, string material = "Stone")
    {
        var space = new DungeonPlan.Space { X0 = 10, Z0 = 20, W = across, H = deep, Dir = (0, 1), Room = DungeonKit.Room.Hall, Tall = tall, Corridor = corridor };
        for (int i = 0; i < across; i++)
        {
            for (int j = 0; j < deep; j++)
            {
                space.Tiles.Add((space.X0 + i, space.Z0 + j));
            }
        }
        var mat = DungeonKit.MaterialOf(material);
        return new DressingRoom(new DungeonDresser.Frame(space, mat, new DungeonPlan.Level { Index = 0 }), mat, DungeonKit.BiomeOf("Black Forest"),
            DungeonKit.StyleOf(style) with { Name = style }, new DungeonGen.Settings(Respawn: false));
    }
}
