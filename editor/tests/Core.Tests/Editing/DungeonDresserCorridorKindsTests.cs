using TerrainEditor.Editing;
using Xunit;

namespace WorldEditor.Tests;

/// <summary>
/// A corridor dressed as a kind (DungeonDresser.DressCorridor): what stands across the way, and the gate and the collapse
/// that keep off a doorway and off a pilaster's band of wall.
/// </summary>
public class DungeonDresserCorridorKindsTests
{
    /// <summary>A corridor 4 m wide between its walls' middles and 8 m long, without a doorway.</summary>
    private static DressingRoom Corridor(string style) => DungeonOpenRoom.Of(style, across: 2, deep: 4, corridor: true);

    /// <summary>The corridor dressed as this kind: the pieces placed.</summary>
    private static List<DungeonGen.Item> Dressed(DressingRoom room, string kind)
    {
        var o = new DungeonOut();
        DungeonDresser.DressCorridor(room.Frame, kind, room.Material, room.Biome, room.Style, room.Settings, new Random(1), o);
        return o.Items;
    }

    [Theory]
    [InlineData("Dvergr hold", "barricade", "dvergrtown_wood_stakewall")]
    [InlineData("Goblin warren", "trap", "fuling_trap")]
    [InlineData("Crypt", "trap", "piece_trap_troll")]
    public void AnObstacleStandsAcrossTheMiddleOfTheWay(string style, string kind, string prefab)
    {
        var room = Corridor(style);
        var there = Assert.Single(Dressed(room, kind));

        Assert.Equal(prefab, there.Prefab);
        Assert.Equal(0f, room.Frame.Local(there.Position.X, there.Position.Z).U, 3);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(1)]
    public void AGateIsNotPutByADoorwayOnEitherSide(int side)
    {
        Assert.Contains(Dressed(Corridor("Crypt"), "gate"), i => i.Prefab.StartsWith("dungeon_sunkencrypt_irongate", StringComparison.Ordinal));

        var room = Corridor("Crypt");
        AddDoorway(room, side);
        Assert.Empty(Dressed(room, "gate"));
    }

    [Fact]
    public void AGateIsNotPutOnAPilastersBandOfWall()
    {
        var room = Corridor("Crypt");
        var (dresser, o) = DungeonDresserInstance.Of(room);
        ((List<float>)PrivateMember.Get(dresser, "_bands")!).Add(0f);

        PrivateCall.Instance(dresser, "CorridorGate", room.Frame);

        // The gate would be within a metre of the corridor's middle: on the band, a metre thick and half a metre round it.
        Assert.Empty(o.Items);
    }

    [Fact]
    public void ACollapseIsNotPutByADoorway()
    {
        Assert.Contains(Dressed(Corridor("Ruins"), "collapse"), i => i.Prefab.StartsWith("Morkhalla_Rubble", StringComparison.Ordinal));

        var room = Corridor("Ruins");
        AddDoorway(room, -1);
        AddDoorway(room, 1);
        Assert.Empty(Dressed(room, "collapse"));
    }

    /// <summary>Adds a doorway in the middle of the corridor's left (-1) or right (1) wall.</summary>
    private static void AddDoorway(DressingRoom room, int side)
    {
        var p = room.Frame.W(side * room.Frame.HalfA, 0, 0);
        room.Frame.Mouths.Add((p.X, p.Z, (-side, 0), new DungeonPlan.Doorway { A = room.Frame.S, Dir = (side, 0) }));
    }
}
