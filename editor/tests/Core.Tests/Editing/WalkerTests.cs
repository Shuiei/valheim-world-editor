using System.Numerics;
using TerrainEditor.Editing;
using Xunit;

using static WorldEditor.Tests.SolidBoxes;

namespace WorldEditor.Tests;

/// <summary>
/// Walking inside a dungeon (Walker): on the floors and up the steps, along the walls and never through them, down to the
/// floor below at an edge, never out of the world, jumping a metre high; and where a walker is put down.
/// </summary>
public class WalkerTests
{
    /// <summary>A frame, in seconds.</summary>
    private const float Frame = 1 / 60f;

    /// <summary>A floor 40 m wide at 0, and what stands on it.</summary>
    private static WalkSolids Room(params Vector3[][] more) => new([.. Floor(-20, -20, 20, 20), .. more.SelectMany(m => m)]);

    /// <summary>A walker at a place, walking this way at 4 m a second for so long.</summary>
    private static Walker.State Walk(WalkSolids solids, Vector3 from, Vector3 way, float seconds)
    {
        var s = new Walker.State(from);
        for (float t = 0; t < seconds; t += Frame)
        {
            s = Walker.Step(solids, s, way * 4 * Frame, Frame);
        }
        return s;
    }

    [Fact]
    public void AWalkerCrossesAnOpenFloor()
    {
        var s = Walk(Room(), Vector3.Zero, Vector3.UnitX, 2);
        Assert.True(s.Grounded);
        Assert.Equal(0f, s.Feet.Y, 3);
        Assert.Equal(8f, s.Feet.X, 0.2f);
        Assert.Equal(0f, s.Feet.Z, 3);
    }

    [Fact]
    public void AWallStopsItAndIsSlidAlong()
    {
        var solids = Room(Box(new(3, 0, -20), new(3.2f, 3, 20)));
        var straight = Walk(solids, Vector3.Zero, Vector3.UnitX, 3);
        Assert.Equal(3 - Walker.Radius, straight.Feet.X, 0.05f);
        // At a slant: on along the wall.
        var along = Walk(solids, Vector3.Zero, Vector3.Normalize(new(1, 0, 1)), 3);
        Assert.Equal(3 - Walker.Radius, along.Feet.X, 0.05f);
        Assert.True(along.Feet.Z > 6, along.Feet.ToString());
    }

    [Fact]
    public void AThinWallIsNotSteppedThroughHoweverLongTheStep()
    {
        var solids = Room(Box(new(3, 0, -20), new(3.05f, 3, 20)));
        var s = Walker.Step(solids, new Walker.State(Vector3.Zero), Vector3.UnitX * 10, Frame);
        Assert.True(s.Feet.X < 3, s.Feet.ToString());
    }

    [Fact]
    public void StairsAreClimbedAndAHighEdgeIsNot()
    {
        // Steps of 0.4 m, each 1 m deep.
        var stairs = Room([.. Enumerable.Range(0, 5).SelectMany(i => Box(new(2 + i, 0, -2), new(7, 0.4f * (i + 1), 2)))]);
        var up = Walk(stairs, Vector3.Zero, Vector3.UnitX, 1.55f);
        Assert.Equal(2f, up.Feet.Y, 0.01f);
        // And down again.
        var down = Walk(stairs, up.Feet, -Vector3.UnitX, 1.55f);
        Assert.Equal(0f, down.Feet.Y, 0.01f);
        var edge = Walk(Room(Box(new(2, 0, -2), new(7, 1, 2))), Vector3.Zero, Vector3.UnitX, 2);
        Assert.Equal(0f, edge.Feet.Y, 0.01f);
        Assert.True(edge.Feet.X < 2, edge.Feet.ToString());
    }

    [Fact]
    public void ALowCeilingStopsIt()
    {
        var s = Walk(Room(Box(new(3, 1.5f, -20), new(20, 2, 20))), Vector3.Zero, Vector3.UnitX, 2);
        Assert.True(s.Feet.X < 3.1f, s.Feet.ToString());
    }

    [Fact]
    public void OverAnEdgeItFallsToTheFloorBelow()
    {
        var solids = new WalkSolids([.. Floor(-10, -5, 0, 5), .. Floor(-10, -5, 10, 5, top: -6)]);
        var over = Walk(solids, new Vector3(-1, 0, 0), Vector3.UnitX, 0.4f);
        Assert.False(over.Grounded);
        Assert.True(over.Feet.Y is < 0 and > -6, over.Feet.ToString());
        var landed = Walk(solids, new Vector3(-1, 0, 0), Vector3.UnitX, 2);
        Assert.True(landed.Grounded);
        Assert.Equal(-6f, landed.Feet.Y, 0.01f);
    }

    [Fact]
    public void WhereThereIsNothingBelowItStays()
    {
        var solids = new WalkSolids(Floor(-10, -5, 0, 5));
        var s = Walk(solids, new Vector3(-1, 0, 0), Vector3.UnitX, 3);
        Assert.True(s.Grounded);
        Assert.Equal(0f, s.Feet.Y, 3);
        // As far as its feet still stand on it.
        Assert.True(s.Feet.X < 0.3f, s.Feet.ToString());
        // In the air over nothing: it hangs there, and does not fall out of the world.
        var hanging = Walker.Step(new WalkSolids([]), new Walker.State(new Vector3(0, 5, 0), Grounded: false), Vector3.Zero, Frame);
        Assert.Equal(new Vector3(0, 5, 0), hanging.Feet);
    }

    [Fact]
    public void AJumpGoesAMetreUpAndComesDownAgain()
    {
        static (float Top, Walker.State End) Jump(WalkSolids solids)
        {
            var s = Walker.Step(solids, new Walker.State(Vector3.Zero), Vector3.Zero, Frame, jump: true);
            Assert.False(s.Grounded);
            float top = 0;
            for (int i = 0; i < 90; i++)
            {
                s = Walker.Step(solids, s, Vector3.Zero, Frame);
                top = MathF.Max(top, s.Feet.Y);
            }
            return (top, s);
        }
        var (top, end) = Jump(Room());
        Assert.Equal(1f, top, 0.15f);
        Assert.True(end.Grounded);
        Assert.Equal(0f, end.Feet.Y, 3);
        // Under a ceiling just over its head it goes no higher.
        var (low, down) = Jump(Room(Box(new(-20, 2, -20), new(20, 2.5f, 20))));
        Assert.InRange(low, 0, 0.25f);
        Assert.Equal(0f, down.Feet.Y, 3);
    }

    [Fact]
    public void ItIsPutDownOnTheFloorUnderThePlace()
    {
        var s = Walker.Place(Room(), new Vector3(1, 1.5f, 2));
        Assert.Equal(new Vector3(1, 0, 2), s?.Feet);
        Assert.True(s?.Grounded);
        Assert.Null(Walker.Place(Room(), new Vector3(100, 1, 100)));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(0, 1)]
    [InlineData(0.5f, -2.5f)]
    [InlineData(-1.25f, 3.1f)]
    public void InARoomWithSpaceItIsPutDownRightThere(float x, float z)
    {
        // As high up as the game's dungeons, where a place is only kept to half a millimetre; and off to one side of it.
        var solids = new WalkSolids(Floor(-6, -4, 6, 16, top: 5029));
        Assert.Equal(new Vector3(x, 5029, z), Walker.Place(solids, new Vector3(x, 5029.1f, z))?.Feet);
    }

    [Fact]
    public void ItIsNotPutDownShutInBetweenWalls()
    {
        // Four walls round the place, half a metre from it on each side.
        var solids = Room(
            Box(new(-0.7f, 0, -0.7f), new(0.7f, 3, -0.5f)), Box(new(-0.7f, 0, 0.5f), new(0.7f, 3, 0.7f)),
            Box(new(-0.7f, 0, -0.7f), new(-0.5f, 3, 0.7f)), Box(new(0.5f, 0, -0.7f), new(0.7f, 3, 0.7f)));
        var s = Walker.Place(solids, new Vector3(0, 1, 0));
        Assert.NotNull(s);
        Assert.True(new Vector2(s.Value.Feet.X, s.Value.Feet.Z).Length() > 0.7f, s.Value.Feet.ToString());
    }

    [Fact]
    public void ASmallLedgeIsBetterThanNoFloor()
    {
        var s = Walker.Place(new WalkSolids(Floor(-1, -1, 1, 1)), new Vector3(0, 1, 0));
        Assert.Equal(Vector3.Zero, s?.Feet);
    }

    [Fact]
    public void OneStuckInAWallWalksOutOfIt()
    {
        var solids = Room(Box(new(3, 0, -20), new(3.2f, 3, 20)));
        var s = Walk(solids, new Vector3(2.9f, 0, 0), -Vector3.UnitX, 0.5f);
        Assert.True(s.Feet.X < 2, s.Feet.ToString());
    }
}
