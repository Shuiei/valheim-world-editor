using System.Numerics;
using TerrainEditor.Editing;
using TerrainEditor.Save;
using WorldEditor.Tests;
using Xunit;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// Walking in a dungeon (DungeonWalk): what stops the walker is gathered on a worker, and again after an edit; doors and
/// mud let it through, chests do not; and what happens when there is no floor or nothing can be gathered.
/// </summary>
[Collection("World files")]
public class DungeonWalkTests
{
    /// <summary>A frame, in seconds.</summary>
    private const float Frame = 1 / 60f;

    /// <summary>A walker put down at a place of the made crypt.</summary>
    private static async Task<DungeonWalk> At(WorldScene s, ModelStore models, params Vector3[] starts)
    {
        var walk = new DungeonWalk(() => { });
        walk.Start(starts);
        Assert.Null(walk.Feet);
        // Nothing gathered yet: it waits.
        Assert.False(walk.Step(s, models, Vector3.Zero, false, false, Frame));
        await walk.Pending;
        Assert.True(walk.Step(s, models, Vector3.Zero, false, false, Frame));
        return walk;
    }

    /// <summary>Walks this way for so many seconds.</summary>
    private static void Go(DungeonWalk walk, WorldScene s, ModelStore models, Vector3 way, float seconds, bool fast = false)
    {
        for (float t = 0; t < seconds; t += Frame)
        {
            walk.Step(s, models, way, fast, false, Frame);
        }
    }

    [Fact]
    public async Task DoorsAndMudLetTheWalkerThroughAndItStaysOnTheFloor()
    {
        var (s, at) = MadeCrypt.Flat();
        var models = MadeCrypt.Models();
        var walk = await At(s.Scene, models, at + MadeCrypt.Arrival);
        Assert.Equal(at.Y + MadeCrypt.Floor, walk.Feet!.Value.Y, 0.01f);
        Go(walk, s.Scene, models, Vector3.UnitZ, 2);
        Assert.Equal(at.Z + 9, walk.Feet.Value.Z, 0.3f);
        // Running, through the door at 19 m and the mud at 21 m, up to the end of the passage.
        Go(walk, s.Scene, models, Vector3.UnitZ, 4, fast: true);
        Assert.Equal(at.Z + 27, walk.Feet.Value.Z, 0.5f);
        Assert.Equal(at.Y + MadeCrypt.Floor, walk.Feet.Value.Y, 0.01f);
        Assert.False(walk.NoFloor);
        // Standing still: nothing moves.
        Assert.False(walk.Step(s.Scene, models, Vector3.Zero, false, false, Frame));
        // A jump leaves the floor.
        Assert.True(walk.Step(s.Scene, models, Vector3.Zero, false, true, Frame));
    }

    [Fact]
    public async Task AChestStopsItUntilItIsTakenAway()
    {
        var (s, at) = MadeCrypt.Flat();
        var models = MadeCrypt.Models();
        var from = at + new Vector3(MadeCrypt.Chest.X, MadeCrypt.Floor + 0.5f, 20);
        var walk = await At(s.Scene, models, from);
        Go(walk, s.Scene, models, Vector3.UnitZ, 1);
        Assert.Equal(at.Z + MadeCrypt.Chest.Z - 0.5f - Walker.Radius, walk.Feet!.Value.Z, 0.05f);
        s.Delete([s.Scene.Things.FindIndex(t => t.Position == at + MadeCrypt.Chest)]);
        // Gathered again after the edit, while the walker goes on with what it had.
        Go(walk, s.Scene, models, Vector3.Zero, Frame);
        await walk.Pending;
        Go(walk, s.Scene, models, Vector3.UnitZ, 1);
        Assert.True(walk.Feet.Value.Z > at.Z + MadeCrypt.Chest.Z, walk.Feet.Value.ToString());
    }

    [Fact]
    public async Task TheFirstPlaceWithAFloorIsWhereItStarts()
    {
        var (s, at) = MadeCrypt.Flat();
        var models = MadeCrypt.Models();
        var walk = await At(s.Scene, models, at + new Vector3(-20, 5000, 0), at + MadeCrypt.Arrival);
        Assert.Equal(at.X, walk.Feet!.Value.X, 0.01f);
        var nowhere = await At(s.Scene, models, at + new Vector3(-20, 5000, 0));
        Assert.True(nowhere.NoFloor);
        Assert.Null(nowhere.Feet);
        var none = new DungeonWalk(() => { });
        none.Start([]);
        Assert.True(none.NoFloor);
    }

    [Fact]
    public async Task WhenNothingCanBeGatheredThereIsNoFloor()
    {
        var (s, at) = MadeCrypt.Flat();
        // No models to read: gathering fails, and is logged.
        var walk = new DungeonWalk(() => { });
        walk.Start([at + MadeCrypt.Arrival]);
        Assert.False(walk.Step(s.Scene, null!, Vector3.Zero, false, false, Frame));
        await walk.Pending;
        Assert.True(walk.Step(s.Scene, null!, Vector3.Zero, false, false, Frame));
        Assert.True(walk.NoFloor);
    }

    [Fact]
    public void ShapesAreThoseOfRoomsEntrancesAndWhatDoesNotGiveWay()
    {
        var (s, at) = MadeCrypt.Flat();
        var shapes = DungeonWalk.Shapes(s.Scene, MadeCrypt.Models()).ToList();
        // Three rooms, the entrance's own parts, two chests; no door, no mud.
        Assert.Equal(6, shapes.Count);
        Assert.Contains(shapes, p => p.Position == at + MadeCrypt.Chest);
        Assert.DoesNotContain(shapes, p => p.Position == at + new Vector3(0, MadeCrypt.Floor, 19));
        // A room no solid shape is known of is as it is drawn: here, not at all.
        var other = TestScenes.Flat();
        var room = new Dungeons.Placed(StableHash.Of("cave_new_corridor03"), new Vector3(0, 5000, 0), Quaternion.Identity);
        other.Commit("Rooms", null, [], [MadeCrypt.Object("DG_Cave", room.Position, MadeObjects.Dungeon("DG_Cave", room.Position, [room, room with { Hash = 5 }]))]);
        Assert.Empty(Assert.Single(DungeonWalk.Shapes(other.Scene, MadeCrypt.Models())).Shape.Corners);
    }
}
