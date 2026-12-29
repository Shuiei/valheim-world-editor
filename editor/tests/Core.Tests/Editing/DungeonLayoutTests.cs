using System.Numerics;
using TerrainEditor.Editing;
using TerrainEditor.Save;
using Xunit;

namespace WorldEditor.Tests;

/// <summary>
/// A dungeon's layout from above (DungeonLayout): its levels from the heights of its rooms' floors, which level a place is
/// on, and where a level is seen from.
/// </summary>
[Collection("World files")]
public class DungeonLayoutTests
{
    /// <summary>A burial chamber's passage, 4 m by 8 m, its floor 1 m under its middle.</summary>
    private const string Passage = "forestcrypt_Corridor1";

    /// <summary>A room at a place, turned so many degrees.</summary>
    private static Dungeons.Placed Room(string name, Vector3 at, float turn = 0) =>
        new(StableHash.Of(name), at, Quaternion.CreateFromAxisAngle(Vector3.UnitY, turn * MathF.PI / 180));

    /// <summary>A floor piece 2 m wide whose top is here, turned so many degrees.</summary>
    private static DungeonLayout.Tile Tile(float x, float top, float z, float turn = 0) =>
        new(new(x, top - 0.1f, z), Quaternion.CreateFromAxisAngle(Vector3.UnitY, turn * MathF.PI / 180), new(-1, -0.1f, -1), new(1, 0.1f, 1));

    [Fact]
    public void RoomsAStoreyApartAreOnLevelsOfTheirOwn()
    {
        var layout = DungeonLayout.OfRooms([Room(Passage, new(0, 5001, 0)), Room(Passage, new(0, 5002, 8)), Room(Passage, new(0, 5009, 0))]);
        Assert.Equal([5000f, 5008f], layout.Floors);
        Assert.Equal([0, 0, 1], layout.Areas.Select(a => a.Level));
        Assert.All(layout.Areas, a => Assert.Equal(Passage, a.Name));
        Assert.DoesNotContain(layout.Areas, a => a.Entrance);
        // In a room: its level, even up under its ceiling; beside every room: by the height.
        Assert.Equal(0, layout.LevelOf(new Vector3(0, 5003, 0)));
        Assert.Equal(1, layout.LevelOf(new Vector3(0, 5008, 0)));
        Assert.Equal(0, layout.LevelOf(new Vector3(50, 5001, 50)));
        Assert.Equal(1, layout.LevelOf(new Vector3(50, 5030, 50)));
    }

    [Fact]
    public void ARoomIsDrawnAsItIsTurnedAndAWallThatClosesAnOpeningIsNot()
    {
        var layout = DungeonLayout.OfRooms([Room(Passage, new(100, 5001, 0), 90), Room("cave_new_endcap02", new(100, 5001, 20)), Room("forestcrypt_entrance_large", new(130, 5003.5f, 0))]);
        Assert.Equal(2, layout.Areas.Count);
        var passage = layout.Areas[0];
        // Its 8 m lie along x.
        Assert.True(passage.Covers(new Vector2(103.5f, 0)));
        Assert.False(passage.Covers(new Vector2(100, 3.5f)));
        Assert.Equal(32f, passage.Size, 0.01f);
        Assert.True(layout.Areas[1].Entrance);
        Assert.Equal(5000f, layout.Areas[1].Low, 0.01f);
    }

    [Fact]
    public void ADungeonOfPiecesIsItsFloorPieces()
    {
        var layout = DungeonLayout.OfPieces([Tile(0, 10, 0), Tile(4, 10.5f, 0), Tile(0, 14, 0)]);
        Assert.Equal([10f, 14f], layout.Floors.Select(f => MathF.Round(f, 2)));
        Assert.Equal([0, 0, 1], layout.Areas.Select(a => a.Level));
        // A chest half sunk in the upper floor is on it.
        Assert.Equal(1, layout.LevelOf(new Vector3(0, 13.8f, 0)));
        Assert.Equal(0, layout.LevelOf(new Vector3(0, 11, 0)));
        var (middle, across) = layout.Extent(0)!.Value;
        Assert.Equal((new Vector2(2, 0), 6f), (middle, across));
        Assert.Null(layout.Extent(5));
        // As big and turned as the piece is.
        var turned = Assert.Single(DungeonLayout.OfPieces([Tile(0, 10, 0, 45)]).Areas);
        Assert.Equal(4f, turned.Size, 0.01f);
        Assert.True(turned.Covers(new Vector2(1.3f, 0)));
        Assert.False(turned.Covers(new Vector2(0.9f, 0.9f)));
    }

    [Fact]
    public void ALevelsFloorIsWhereMostOfItIs()
    {
        var layout = DungeonLayout.OfPieces([Tile(0, 10, 0), Tile(2, 11, 0), Tile(4, 11, 0), Tile(6, 11, 0)]);
        Assert.Equal(11f, layout.FloorAt(0)!.Value, 0.01f);
        Assert.Null(layout.FloorAt(1));
    }

    [Fact]
    public void ACaveThatGoesDownAllTheWayHasAFewLevels()
    {
        var layout = DungeonLayout.OfPieces([.. Enumerable.Range(0, 20).Select(i => Tile(i * 2, i * 3, 0))]);
        Assert.InRange(layout.Floors.Count, 5, 8);
    }

    [Fact]
    public void NothingHasNoLevels()
    {
        var layout = DungeonLayout.OfRooms([]);
        Assert.Empty(layout.Floors);
        Assert.Empty(layout.Areas);
        Assert.Equal(0, layout.LevelOf(Vector3.Zero));
        Assert.Null(layout.Extent(0));
        Assert.Null(layout.FloorAt(0));
    }
}
