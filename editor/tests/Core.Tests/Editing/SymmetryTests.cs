using System.Numerics;
using TerrainEditor.App;
using TerrainEditor.Editing;
using Xunit;
using static WorldEditor.Tests.HammerTestScene;

namespace WorldEditor.Tests;

/// <summary>
/// Symmetry while building: where the mirror pieces go for each kind, a piece on the axis or two mirrors at one place put
/// down once, the pieces standing as mirrors found within a few centimetres, and how those follow a move.
/// </summary>
public class SymmetryTests
{
    /// <summary>The point the axis goes through.</summary>
    private static readonly Vector3 Centre = new(10, Ground, 20);

    /// <summary>A symmetry about that point.</summary>
    private static Symmetry About(SymmetryKind kind, float turn = 0) => new(kind, Centre, turn);

    /// <summary>A piece this far from the point, turned this much.</summary>
    private static Hammer.Placed Piece(int index, string prefab, float dx, float dz, float yaw = 0, float dy = 1) =>
        new(index, prefab, Centre + new Vector3(dx, dy, dz), BlueprintFormats.FromEuler(new Vector3(0, yaw, 0)));

    /// <summary>Where a piece is from the point.</summary>
    private static Vector3 From(Hammer.Placed p) => p.Position - Centre;

    [Theory]
    [InlineData(SymmetryKind.Off, 0, 0)]
    [InlineData(SymmetryKind.OneAxis, 1, 0)]
    [InlineData(SymmetryKind.TwoAxes, 3, 0)]
    [InlineData(SymmetryKind.Around3, 2, 3)]
    [InlineData(SymmetryKind.Around4, 3, 4)]
    [InlineData(SymmetryKind.Around6, 5, 6)]
    [InlineData(SymmetryKind.Around8, 7, 8)]
    public void EachKindRepeatsAPieceSoManyTimes(SymmetryKind kind, int repeats, int times)
    {
        var symmetry = About(kind);
        Assert.Equal((repeats > 0, repeats, times), (symmetry.On, symmetry.Repeats, symmetry.Times));
        var mirrors = symmetry.Mirrors([Piece(4, "woodwall", 5, 3, 20)]);
        Assert.Equal(repeats, mirrors.Count);
        // Each as high and as far from the point, and with the index of the piece it mirrors.
        Assert.All(mirrors, m =>
        {
            Assert.Equal(4, m.Index);
            Assert.Equal(new Vector3(5, 1, 3).Length(), From(m).Length(), 3);
            Assert.Equal(1, From(m).Y, 3);
        });
        Assert.False(Symmetry.None.On);
    }

    [Fact]
    public void OneAxisMirrorsAcrossIt()
    {
        var mirror = Assert.Single(About(SymmetryKind.OneAxis).Mirrors([Piece(0, "woodwall", 5, 3, 20)]));
        Near(new Vector3(-5, 1, 3), From(mirror));
        Assert.True(Hammer.AngleDegrees(BlueprintFormats.FromEuler(new Vector3(0, -20, 0)), mirror.Rotation) < 0.1f);
        // The axis a quarter turn round: front to back.
        Near(new Vector3(5, 1, -3), From(Assert.Single(About(SymmetryKind.OneAxis, 90).Mirrors([Piece(0, "woodwall", 5, 3)]))));
        // At 45°, x and z change places.
        Near(new Vector3(3, 1, 5), From(Assert.Single(About(SymmetryKind.OneAxis, 45).Mirrors([Piece(0, "woodwall", 5, 3)]))));
    }

    [Fact]
    public void TwoAxesFillTheFourQuarters()
    {
        var mirrors = About(SymmetryKind.TwoAxes).Mirrors([Piece(0, "wood_roof_ocorner", 5, 3)]);
        Assert.Equal([(-5f, -3f), (-5f, 3f), (5f, -3f)], mirrors.Select(m => (MathF.Round(From(m).X, 3), MathF.Round(From(m).Z, 3))).Order());
        // The four corners of a roof: each a quarter turn from the next.
        var yaws = mirrors.Select(m => (int)MathF.Round((BlueprintFormats.ToEuler(m.Rotation).Y % 360 + 360) % 360) % 360).Order();
        Assert.Equal([90, 180, 270], yaws);
    }

    [Fact]
    public void RoundAPointEachIsTurnedOn()
    {
        var mirrors = About(SymmetryKind.Around4).Mirrors([Piece(0, "portal_wood", 0, 5)]);
        Near(new Vector3(5, 1, 0), From(mirrors[0]));
        Near(new Vector3(0, 1, -5), From(mirrors[1]));
        Near(new Vector3(-5, 1, 0), From(mirrors[2]));
        Assert.True(Hammer.AngleDegrees(BlueprintFormats.FromEuler(new Vector3(0, 90, 0)), mirrors[0].Rotation) < 0.1f);
        // Turned, never mirrored: every piece looks as it should.
        Assert.True(About(SymmetryKind.Around4).IsTrue("portal_wood"));
        Assert.False(About(SymmetryKind.OneAxis).IsTrue("portal_wood"));
        Assert.True(About(SymmetryKind.TwoAxes).IsTrue("woodwall"));
    }

    [Fact]
    public void APieceOnTheAxisIsPutDownOnce()
    {
        Assert.Empty(About(SymmetryKind.OneAxis).Mirrors([Piece(0, "woodwall", 0, 3)]));
        // Two or three centimetres off it is still on it.
        Assert.Empty(About(SymmetryKind.OneAxis).Mirrors([Piece(0, "woodwall", 0.02f, 3)]));
        Assert.Single(About(SymmetryKind.OneAxis).Mirrors([Piece(0, "woodwall", 0.5f, 3)]));
        // On one of two axes: the other side only.
        Near(new Vector3(0, 1, -3), From(Assert.Single(About(SymmetryKind.TwoAxes).Mirrors([Piece(0, "woodwall", 0, 3)]))));
        // On the point itself: once, whatever its turn.
        Assert.Empty(About(SymmetryKind.Around6).Mirrors([Piece(0, "woodwall", 0, 0)]));
    }

    [Fact]
    public void APlaceTakenAlreadyGetsNoMirrorPiece()
    {
        var one = About(SymmetryKind.OneAxis);
        // A row laid across the axis: its pieces are each other's mirrors.
        Assert.Empty(one.Mirrors([Piece(0, "woodwall", -1, 0), Piece(1, "woodwall", 1, 0)]));
        // The same piece stands there: none. Another kind there does not count.
        Assert.Empty(one.Mirrors([Piece(0, "woodwall", 5, 0)], new PieceIndex([Piece(9, "woodwall", -5, 0, 180)])));
        Assert.Single(one.Mirrors([Piece(0, "woodwall", 5, 0)], new PieceIndex([Piece(9, "wood_floor", -5, 0)])));
        // A piece's opposite where it would go: none.
        Assert.Empty(one.Mirrors([Piece(0, "scale_wall_roof_26", 5, 0)], new PieceIndex([Piece(9, "scale_wall_roof_26_flipped", -5, 0)])));
        // The game lets arches cross at one place: turned another way they do not stand in for each other.
        Assert.Single(one.Mirrors([Piece(0, "stone_arch", 5, 0)], new PieceIndex([Piece(9, "stone_arch", -5, 0, 90)])));
        // Half an arch, its reflection is turned half round.
        Assert.Empty(one.Mirrors([Piece(0, "stone_arch", 5, 0)], new PieceIndex([Piece(9, "stone_arch", -5, 0, 180)])));
    }

    [Fact]
    public void TheMirrorsStandingAreFound()
    {
        var one = About(SymmetryKind.OneAxis);
        var piece = Piece(0, "woodwall", 5, 3, 20);
        // A few centimetres and degrees off, or seen from behind: still its mirror.
        foreach (var there in new[] { Piece(9, "woodwall", -5, 3, -20), Piece(9, "woodwall", -5.03f, 3.03f, -22), Piece(9, "woodwall", -5, 3, 160) })
        {
            var found = Assert.Single(one.Find([piece], new PieceIndex([piece, there])));
            Assert.Equal((0, 0, 9), (found.Of, found.Repeat, found.Piece.Index));
        }
        // Too far, turned otherwise, another kind, or nothing there: no mirror, and no error.
        foreach (var other in new[] { Piece(9, "woodwall", -5.1f, 3, -20), Piece(9, "woodwall", -5, 3, 20), Piece(9, "wood_floor", -5, 3, -20) })
        {
            Assert.Empty(one.Find([piece], new PieceIndex([piece, other])));
        }
        Assert.Empty(one.Find([piece], new PieceIndex([])));
    }

    [Fact]
    public void AnOppositeOrThePieceItselfByHandIsAMirrorToo()
    {
        var one = About(SymmetryKind.OneAxis);
        var piece = Piece(0, "scale_wall_roof_26", 5, 0);
        Assert.Single(one.Find([piece], new PieceIndex([Piece(9, "scale_wall_roof_26_flipped", -5, 0)])));
        Assert.Single(one.Find([piece], new PieceIndex([Piece(9, "scale_wall_roof_26", -5, 0, 180)])));
        // Lying on its side it is not.
        var lying = Piece(9, "scale_wall_roof_26", -5, 0) with { Rotation = BlueprintFormats.FromEuler(new Vector3(90, 0, 0)) };
        Assert.Empty(one.Find([piece], new PieceIndex([lying])));
    }

    [Fact]
    public void EachMirrorIsFoundOnceAndNeverAPieceGiven()
    {
        var two = About(SymmetryKind.TwoAxes);
        List<Hammer.Placed> all = [Piece(0, "woodwall", 5, 3), Piece(1, "woodwall", -5, 3), Piece(2, "woodwall", 5, -3), Piece(3, "woodwall", -5, -3)];
        var there = new PieceIndex(all);
        Assert.Equal([1, 2, 3], two.Find([all[0]], there).Select(m => m.Piece.Index).Order());
        Assert.Equal([2, 3], two.Find([all[0], all[1]], there).Select(m => m.Piece.Index).Order());
        Assert.Empty(two.Find(all, there));
    }

    [Fact]
    public void AMirrorFollowsTheMoveAndKeepsWhatSetItApart()
    {
        var one = About(SymmetryKind.OneAxis);
        var before = Piece(0, "woodwall", 5, 3);
        // The mirror stands turned round, 3 cm off.
        var there = Piece(9, "woodwall", -5.03f, 3, 180);
        var mirror = Assert.Single(one.Find([before], new PieceIndex([there])));
        var after = Piece(0, "woodwall", 7, 4, 0, dy: 3);
        var moved = one.Follow(mirror, before, after);
        Assert.Equal(9, moved.Index);
        Near(new Vector3(-7.03f, 3, 4), From(moved));
        Assert.True(Hammer.AngleDegrees(there.Rotation, moved.Rotation) < 0.1f);
        // Turned one way, the mirror turns the other.
        var turned = one.Follow(mirror, before, before with { Rotation = BlueprintFormats.FromEuler(new Vector3(0, 30, 0)) });
        Assert.True(Hammer.AngleDegrees(BlueprintFormats.FromEuler(new Vector3(0, 150, 0)), turned.Rotation) < 0.1f);
    }

    [Fact]
    public void AnIndexFindsTheNearestPieceAcrossItsCells()
    {
        // On either side of a cell's edge.
        var index = new PieceIndex([new(1, "woodwall", new Vector3(0.99f, 0, 0), None), new(2, "woodwall", new Vector3(1.02f, 0, 0), None)]);
        var asked = new Hammer.Placed(0, "woodwall", new Vector3(1.01f, 0, 0), None);
        Assert.Equal(2, index.At(asked, (_, _) => true)!.Index);
        Assert.Equal(1, index.At(asked, (_, other) => other.Index == 1)!.Index);
        Assert.Null(index.At(asked with { Position = new Vector3(1.2f, 0, 0) }, (_, _) => true));
        index.Add(new Hammer.Placed(3, "woodwall", new Vector3(1.2f, 0, 0), None));
        Assert.Equal(3, index.At(asked with { Position = new Vector3(1.2f, 0, 0) }, (_, _) => true)!.Index);
    }
}
