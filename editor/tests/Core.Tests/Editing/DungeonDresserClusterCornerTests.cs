using System.Numerics;
using TerrainEditor.Editing;
using Xunit;

namespace WorldEditor.Tests;

/// <summary>
/// The clusters in a clear corner of a wide room, where the rooms put them: every piece of the group finds its place
/// (only the middle one did, and a meal's table none at all), and a table stands along the wall with its seats at its
/// long sides.
/// </summary>
public class DungeonDresserClusterCornerTests
{
    /// <summary>A wide crypt room dressed in another material.</summary>
    private static DressingRoom Room(string material) =>
        DungeonDresserSupport.ClearRoom("Crypt") with { Material = DungeonKit.MaterialOf(material) };

    [Theory]
    [InlineData("camp", 3)]
    [InlineData("meal", 4)]
    [InlineData("scribe", 4)]
    [InlineData("stores", 4)]
    [InlineData("armoury", 3)]
    [InlineData("altar", 3)]
    [InlineData("bones", 4)]
    [InlineData("workshop", 3)]
    public void EveryPieceOfAGroupFindsItsPlaceInAClearCorner(string kind, int pieces)
    {
        foreach (string material in new[] { "Stone", "Dvergr", "Marble", "Stave", "Grausten" })
        {
            var room = Room(material);
            for (int seed = 1; seed <= 12; seed++)
            {
                var (o, _) = DungeonDresserSupport.DressCorner(room, kind, seed);
                Assert.True(o.Items.Count >= pieces, $"{material}, seed {seed}: {string.Join(", ", o.Items.Select(i => i.Prefab))}");
            }
        }
    }

    [Theory]
    [InlineData("Stone", "piece_table", 0.63f)]
    [InlineData("Dvergr", "dvergrprops_table", 0.67f)]
    [InlineData("Marble", "piece_table", 0.63f)]
    [InlineData("Stave", "piece_table_runed", 0.61f)]
    [InlineData("Grausten", "Morkhalla_Table", 1.1f)]
    public void AMealsTableStandsAlongAWallWithSeatsAtBothLongSides(string material, string table, float deep)
    {
        var room = Room(material);
        var (o, corner) = DungeonDresserSupport.DressCorner(room, "meal", 1);
        var t = o.Items[0];
        Assert.Equal(table, t.Prefab);
        // A table's long side is its model's x: square to one wall of the corner, along the other.
        var along = Vector3.Transform(Vector3.UnitX, t.Rotation);
        Assert.True(Math.Max(Math.Abs(along.X), Math.Abs(along.Z)) > 0.999f, $"{along}");
        var into = Vector3.Transform(Vector3.UnitZ, t.Rotation);
        float[] sides = [.. o.Items.Where(i => i.Prefab.Contains("chair", StringComparison.OrdinalIgnoreCase)
                || i.Prefab.Contains("bench", StringComparison.OrdinalIgnoreCase) || i.Prefab.Contains("stool", StringComparison.OrdinalIgnoreCase))
            .Select(i => Vector3.Dot(i.Position - t.Position, into)).Order()];
        Assert.Equal(2, sides.Length);
        Assert.True(sides[0] < -deep && sides[1] > deep, $"{sides[0]}, {sides[1]}");
        // Its long side is by the wall: nearer to it than to the corner along it.
        var from = room.Frame.W(corner.U, corner.V, 0);
        var off = t.Position - from;
        Assert.True(Math.Abs(Vector3.Dot(off, into)) < Math.Abs(Vector3.Dot(off, along)) + 0.7f, $"{off}");
    }
}
