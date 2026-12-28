using System.Numerics;
using TerrainEditor.Editing;
using TerrainEditor.Save;
using TerrainEditor.Terrain;
using Xunit;
using static WorldEditor.Tests.TerrainModifierTestWorld;

namespace WorldEditor.Tests;

/// <summary>
/// The ground a dungeon generator's rooms shape (a Meadows village's houses level the ground around them), placed from the
/// generator's saved room list on the flat 30 m zone (issue #689: the editor left it out, so the village's ground was the
/// generated one).
/// </summary>
public class TerrainModifiersRoomTests
{
    /// <summary>The Meadows village's generator at the zone's middle, with these rooms in its saved list.</summary>
    private static PlacedObject Village(params Dungeons.Placed[] rooms) =>
        new(StableHash.Of("DG_MeadowsVillage"), 0, new Vector3(0, 30, 0), Vector3.Zero, 0, Rooms: Dungeons.Write(rooms));

    /// <summary>A village house where the room list puts it, turned by this angle.</summary>
    private static Dungeons.Placed House(float x, float y, float z, float turn = 0) =>
        new(StableHash.Of("meadowsvillage_house1"), new Vector3(x, y, z), Quaternion.CreateFromYawPitchRoll(turn * MathF.PI / 180f, 0, 0));

    [Fact]
    public void AVillageHouseLevelsTheGroundWhereItsGeneratorPutsIt()
    {
        // The house levels 7 m around it to its own height, smoothing out to 10 m.
        var m = new TerrainModifiers(World(Village(House(10, 33, 0))));
        float[] h = Flat();
        m.Apply(0, 0, h);
        Assert.Equal(33f, At(h, 10, 0));
        Assert.Equal(33f, At(h, 14, 4));
        Assert.Equal(30f, At(h, -20, -20));
    }

    [Fact]
    public void EveryRoomOfTheListShapesTheGround()
    {
        var m = new TerrainModifiers(World(Village(House(-16, 32, 0), House(16, 34, 0))));
        float[] h = Flat();
        m.Apply(0, 0, h);
        Assert.Equal(32f, At(h, -16, 0));
        Assert.Equal(34f, At(h, 16, 0));
    }

    [Fact]
    public void AGeneratorWithoutARoomListShapesNothing()
    {
        var m = new TerrainModifiers(World(new PlacedObject(StableHash.Of("DG_MeadowsVillage"), 0, new Vector3(0, 33, 0), Vector3.Zero, 0)));
        float[] h = Flat();
        m.Apply(0, 0, h);
        Assert.All(h, v => Assert.Equal(30f, v), throwIfEmpty: true);
    }

    [Fact]
    public void ARoomIsNotANetworkedObject()
    {
        // The game never saves a room as an object of its own: one found so is not its ground's maker, and the save
        // reader does not keep such objects for their modifiers.
        var m = new TerrainModifiers(World(Net("meadowsvillage_house1", 0, 33, 0)));
        float[] h = Flat();
        m.Apply(0, 0, h);
        Assert.All(h, v => Assert.Equal(30f, v), throwIfEmpty: true);
        Assert.DoesNotContain(StableHash.Of("meadowsvillage_house1"), TerrainModifiers.NetworkPrefabHashes);
        Assert.Contains(StableHash.Of("DG_MeadowsVillage"), TerrainModifiers.NetworkPrefabHashes);
    }

    [Fact]
    public void ADamagedRoomListShapesNothingAndTheRestStillDoes()
    {
        var damaged = new PlacedObject(StableHash.Of("DG_MeadowsVillage"), 0, new Vector3(0, 30, 0), Vector3.Zero, 0, Rooms: [255, 255, 0, 0]);
        var m = new TerrainModifiers(World(damaged, Loc("GoblinHut02", -20, 33, -20)));
        float[] h = Flat();
        m.Apply(0, 0, h);
        Assert.Equal(30f, At(h, 10, 0));
        Assert.Equal(33f, At(h, -20, -20));
    }

    [Fact]
    public void TheHouseItselfAlwaysLevelsWhateverItsRandomPartsRoll()
    {
        // Its paths' paint sits under random parts the room's place rolls; the house's own levelling is on the room itself.
        var placed = House(10, 33, 0);
        var kind = Dungeons.KindOf(StableHash.Of("DG_MeadowsVillage"))!;
        bool[]? kept = Dungeons.RoomModifiersKept(placed, placed.Room!.ModifiersAt!, kind, Vector3.Zero, 0);
        Assert.NotNull(kept);
        Assert.Equal(placed.Room.Modifiers!.Length, kept.Length);
        Assert.True(kept[0]);
    }

    [Fact]
    public void TheScanMarksARoomsModifiersAsARooms()
    {
        var parsed = TerrainModifiers.Parse(File.ReadAllText(Path.Combine(Fixtures.Root, "terrain-modifiers.json")));
        var (_, location, room, mods) = parsed[StableHash.Of("meadowsvillage_house1")];
        Assert.False(location);
        Assert.True(room);
        Assert.NotEmpty(mods);
    }
}
