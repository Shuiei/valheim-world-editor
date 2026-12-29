using System.Numerics;
using TerrainEditor.Editing;
using TerrainEditor.Save;
using ValheimGen;
using Xunit;
using Vector3 = System.Numerics.Vector3;

namespace WorldEditor.Tests;

/// <summary>
/// The rooms Expand World Data's files make of nothing the game has (Dungeons.Scope): a room built of a blueprint, its
/// size, its openings on the blueprint's snap points and its parts, blueprints within it included; a room of no game
/// room, a swap to what the editor does not know, a camp's generator and a theme given as a number.
/// </summary>
public class DungeonsModRoomsTests
{
    private static readonly int Cave = StableHash.Of("DG_Cave");

    /// <summary>The room file's room of this name, of the cave's theme.</summary>
    private static RoomEntry Room(string name, params ContentObject[] objects) =>
        new(name, "Cave", true, false, false, false, 0, 1f, false, "", [], objects);

    /// <summary>The dungeon file's cave with these themes, laid out this way.</summary>
    private static DungeonEntry Dungeon(string themes, string algorithm = "Dungeon") =>
        new("DG_Cave", algorithm, "", themes, 1, 1, [], [], [], [], 0f, false, false);

    /// <summary>An object of the room file, always there.</summary>
    private static ContentObject Added(string prefab) => new(prefab, Vector3.Zero, Vector3.Zero, Vector3.One, null, 1f, false);

    /// <summary>A blueprint's part, unturned.</summary>
    private static BlueprintPart Part(string prefab, Vector3 at, float chance = 1f, IReadOnlyList<ContentField>? data = null) =>
        new(prefab, at, Quaternion.Identity, Vector3.One, data, chance);

    /// <summary>A hall made of a blueprint with another, a nook, in it.</summary>
    private static RoomEntry Hall(params RoomConnection[] connections) => Room("Hall") with
    {
        Connections = connections,
        Blueprint = new RoomBlueprint("HallPlan", new Dictionary<string, IReadOnlyList<BlueprintPart>>
        {
            ["HallPlan"] =
            [
                Part("wood_floor", new Vector3(1, 0, 0), data: [new ContentField("ints", StableHash.Of("mark"), "3")]),
                Part("Rock_3", Vector3.Zero, chance: 0f),
                Part("NookPlan", new Vector3(0, 0, 3)),
            ],
            ["NookPlan"] = [Part("GlowingMushroom", new Vector3(2, 1, 0))],
        }, [(new Vector3(5, 0, 0), Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 2))], new Vector3(9.2f, 3f, 12.5f)),
    };

    [Fact]
    public void ABlueprintRoomIsAsBigAsItsPiecesAndOpensAtItsSnapPoints()
    {
        using var _ = Dungeons.Scope(new DungeonRules { Rooms = [Hall(new RoomConnection("", "wide", false, false, "true"), new RoomConnection("4, 5, 6", "", true, false, "false"))] });
        var hall = Dungeons.RoomOf("Hall")!;
        // Its pieces' size, rounded up to whole metres.
        Assert.Equal(new Vector3(10, 3, 13), hall.Size);
        Assert.Empty(hall.Contents);
        Assert.Equal(2, hall.Openings.Length);
        Assert.Equal(("wide", new Vector3(5, 0, 0), Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 2)), (hall.Openings[0].Type, hall.Openings[0].Position, hall.Openings[0].Rotation));
        // No snap point for the second: where the file says (x, z, y).
        Assert.Equal((true, new Vector3(4, 6, 5)), (hall.Openings[1].Entrance, hall.Openings[1].Position));
    }

    [Fact]
    public void ABlueprintRoomIsMadeOfItsPartsAndTheBlueprintsInIt()
    {
        using var _ = Dungeons.Scope(new DungeonRules { Rooms = [Hall()] });
        var placed = new Dungeons.Placed(StableHash.Of("Hall"), new Vector3(100, 50, 40), Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 2));
        var made = Dungeons.Contents(placed, Dungeons.KindOf(Cave)!, placed.Position, 1);
        // The part of chance 0 never comes; the nook's own part stands where the nook does.
        Assert.Equal(["wood_floor", "GlowingMushroom"], made.Select(m => m.Prefab));
        Assert.True(Vector3.Distance(placed.ToWorld(new Vector3(1, 0, 0)), made[0].Position) < 1e-3f, $"{made[0].Position}");
        Assert.True(Vector3.Distance(placed.ToWorld(new Vector3(2, 1, 3)), made[1].Position) < 1e-3f, $"{made[1].Position}");
        Assert.Equal([new ContentField("ints", StableHash.Of("mark"), "3")], made[0].Data!);
        Assert.Null(made[1].Data);
    }

    [Fact]
    public void AnObjectSwappedForNothingKnownIsNotMade()
    {
        var room = Room("cave_new_corridor01", Added("GlowingMushroom"), Added("Rock_3"), Added("wood_floor")) with
        {
            Changes = new ObjectChanges
            {
                Swaps = new Dictionary<string, IReadOnlyList<Weighted<string>>> { ["GlowingMushroom"] = [new(1f, "no_such_prefab")], ["Rock_3"] = [new(1f, "")], ["wood_floor"] = [new(1f, "wood_fence")] },
            },
        };
        using var _ = Dungeons.Scope(new DungeonRules { Rooms = [room] });
        var placed = new Dungeons.Placed(StableHash.Of("cave_new_corridor01"), new Vector3(100, 5000, 40), Quaternion.Identity);
        var made = Dungeons.Contents(placed, Dungeons.KindOf(Cave)!, placed.Position, 1);
        Assert.Equal("wood_fence", made[^1].Prefab);
        Assert.DoesNotContain(made, m => m.Prefab is "no_such_prefab" or "" or "GlowingMushroom" or "Rock_3" or "wood_floor");
    }

    [Fact]
    public void ARoomThatIsNotKnownHasNothingInIt() =>
        Assert.Empty(Dungeons.Contents(new Dungeons.Placed(12345, Vector3.Zero, Quaternion.Identity), Dungeons.KindOf(Cave)!, Vector3.Zero, 1));

    [Fact]
    public void ACopyOfNoGameRoomIsLeftOut()
    {
        using var _ = Dungeons.Scope(new DungeonRules { Rooms = [Room("no_such_room:Lit"), Room("cave_new_corridor01")] });
        Assert.Null(Dungeons.RoomOf("no_such_room:Lit"));
        // A game room takes no size but the file's.
        Assert.Equal(Vector3.Zero, Dungeons.RoomOf("cave_new_corridor01")!.Size);
    }

    [Theory]
    [InlineData("Dungeon", true)]
    [InlineData("CampGrid", false)]
    [InlineData("campradial", false)]
    public void ACampStandsOutside(string algorithm, bool interior)
    {
        using var _ = Dungeons.Scope(new DungeonRules { Dungeons = [Dungeon("Cave", algorithm)] });
        Assert.Equal(interior, Dungeons.KindOf(Cave)!.Interior);
    }

    [Fact]
    public void AThemeMayBeANumber()
    {
        using var _ = Dungeons.Scope(new DungeonRules { Dungeons = [Dungeon("Cave, 64, Nowhere")] });
        // The cave's 4 and the number; a name not known adds nothing.
        Assert.Equal(4 + 64, Dungeons.KindOf(Cave)!.Themes);
    }
}
