using TerrainEditor.Editing;
using Xunit;

namespace WorldEditor.Tests;

/// <summary>
/// A shrine's centrepiece (DungeonDresser.Shrine), by the room: a dolmen on a plinth in a small one, a stone lying across
/// a wide one or standing in a tall one, and an idol in a ring of candles on a sunken floor, only where the walls are of stone.
/// </summary>
public class DungeonDresserShrineTests
{
    /// <summary>Seeds enough for every kind of shrine to come up.</summary>
    private const int Seeds = 100;

    /// <summary>The shrine of each seed in a room made anew for it, with the room's frame.</summary>
    private static List<(DungeonDresser.Frame Frame, DungeonOut Out)> Shrines(Func<DressingRoom> make) =>
    [
        .. Enumerable.Range(1, Seeds).Select(seed =>
        {
            var room = make();
            var (dresser, o) = DungeonDresserInstance.Of(room, seed);
            PrivateCall.Instance(dresser, "Shrine", room.Frame);
            return (room.Frame, o);
        }),
    ];

    /// <summary>The prefabs in the middle of the shrines' rooms.</summary>
    private static HashSet<string> Middles(List<(DungeonDresser.Frame Frame, DungeonOut Out)> shrines) =>
        [.. shrines.SelectMany(s => DungeonDresserSupport.At(s.Out, s.Frame.W(0, 0, 0))).Select(i => i.Prefab)];

    /// <summary>The prefabs at the first place of the ring round a sunken shrine's idol, 1.7 m to the right of the middle.</summary>
    private static HashSet<string> Ring(List<(DungeonDresser.Frame Frame, DungeonOut Out)> shrines) =>
        [.. shrines.SelectMany(s => DungeonDresserSupport.At(s.Out, s.Frame.W(1.7f, 0, 0))).Select(i => i.Prefab)];

    [Fact]
    public void ASmallRoomHasADolmenOnAPlinth()
    {
        var shrines = Shrines(() => DungeonOpenRoom.Of("Crypt", across: 3, deep: 4));
        var dolmens = shrines.SelectMany(s => DungeonDresserSupport.At(s.Out, s.Frame.W(0, 0, 0)).Where(i => i.Prefab.StartsWith("RockDolmen_", StringComparison.Ordinal)).Select(i => (s.Frame, Item: i))).ToList();

        // Its foot on the plinth, a metre high.
        Assert.All(dolmens, d => Assert.Equal(d.Frame.F + 1 + 2 * DungeonDresser.Lift + DungeonProps.Foot(d.Item.Prefab), d.Item.Position.Y, 3), throwIfEmpty: true);
        Assert.DoesNotContain(Middles(shrines), p => p.StartsWith("widestone", StringComparison.Ordinal) || p.StartsWith("highstone", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(false, "widestone", "highstone")]
    [InlineData(true, "highstone", "widestone")]
    public void AWideRoomsStoneLiesUnlessTheRoofIsHigh(bool tall, string stone, string other)
    {
        var middles = Middles(Shrines(() => DungeonOpenRoom.Of("Crypt", tall: tall)));

        Assert.Contains(middles, p => p.StartsWith(stone, StringComparison.Ordinal));
        Assert.DoesNotContain(middles, p => p.StartsWith(other, StringComparison.Ordinal) || p.StartsWith("RockDolmen_", StringComparison.Ordinal));
    }

    [Fact]
    public void ASunkenShrineHasCandlesOrSkullsRoundItsIdolAndIsNeverInWood()
    {
        var once = Ring(Shrines(() => DungeonOpenRoom.Of("Crypt")));
        Assert.Contains("Candle_resin", once);

        // One whose foes come back has skulls: nothing in it burns down.
        static DressingRoom ComesBack()
        {
            var room = DungeonOpenRoom.Of("Crypt");
            return room with { Settings = room.Settings with { Respawn = true } };
        }
        var again = Ring(Shrines(ComesBack));
        Assert.Contains("skull_pile", again);
        Assert.DoesNotContain("Candle_resin", again);

        Assert.DoesNotContain("Candle_resin", Ring(Shrines(() => DungeonOpenRoom.Of("Crypt", material: "Wood"))));
    }
}
