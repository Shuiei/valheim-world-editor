using System.Numerics;
using TerrainEditor.App;
using TerrainEditor.Editing;
using Xunit;
using static WorldEditor.Tests.HammerTestScene;

namespace WorldEditor.Tests;

/// <summary>
/// The mirror images of the game's pieces (PieceMirror): which side each is flipped on, the game's opposite piece where
/// there is one, the snap points landing where the reflection has them, and the pieces no turn is the image of.
/// </summary>
public class PieceMirrorTests
{
    /// <summary>A turn from Euler degrees.</summary>
    private static Quaternion Turn(float x, float y, float z) => BlueprintFormats.FromEuler(new Vector3(x, y, z));

    /// <summary>A piece's snap points in the world.</summary>
    private static List<Vector3> Snaps(Hammer.Placed p) => [.. Hammer.Get(p.Prefab)!.Snaps.Select(s => p.Position + Vector3.Transform(s, p.Rotation))];

    [Theory]
    [InlineData("woodwall", "LeftRight")]
    [InlineData("wood_floor", "LeftRight")]
    [InlineData("wood_roof_icorner", "Diagonal")]
    [InlineData("wood_roof_ocorner", "Diagonal")]
    [InlineData("darkwood_roof_icorner_67", "Diagonal")]
    [InlineData("wood_beam_45", "FrontBack")]
    [InlineData("wood_wall_roof", "FrontBack")]
    [InlineData("wood_door", "FrontBack")]
    [InlineData("darkwood_gate", "FrontBack")]
    public void APieceIsFlippedOnASideItIsAlikeOn(string prefab, string side)
    {
        var image = PieceMirror.Of(prefab);
        Assert.Equal((prefab, side, true), (image.Prefab, image.Side.ToString(), image.True));
        Assert.True(PieceMirror.IsTrue(prefab));
    }

    [Theory]
    [InlineData("scale_wall_roof_26", "scale_wall_roof_26_flipped")]
    [InlineData("scale_wall_roof_45_upsidedown", "scale_wall_roof_45_upsidedown_flipped")]
    public void APieceAlikeOnNoSideIsMirroredByItsOpposite(string prefab, string opposite)
    {
        Assert.Equal([opposite], PieceMirror.Opposites(prefab));
        Assert.Equal((opposite, true), (PieceMirror.Of(prefab).Prefab, PieceMirror.Of(prefab).True));
        Assert.Equal((prefab, true), (PieceMirror.Of(opposite).Prefab, PieceMirror.Of(opposite).True));
    }

    [Fact]
    public void APieceWithNoImageKeepsItsFrontInFront()
    {
        var portal = PieceMirror.Of("portal_wood");
        Assert.Equal(("portal_wood", PieceMirror.Side.LeftRight, false), (portal.Prefab, portal.Side, portal.True));
        Assert.False(PieceMirror.IsTrue("portal_wood"));
        // A smelter is barely nearer to itself front to back: its front stays in front all the same.
        Assert.Equal(PieceMirror.Side.LeftRight, PieceMirror.Of("smelter").Side);
        // A piece the editor knows nothing of is turned as one alike left and right.
        var unknown = PieceMirror.Of("no_such_piece");
        Assert.Equal((PieceMirror.Side.LeftRight, true), (unknown.Side, unknown.True));
    }

    [Theory]
    [InlineData("woodwall")]
    [InlineData("wood_roof_icorner")]
    [InlineData("wood_roof_icorner_45")]
    [InlineData("wood_beam_26")]
    [InlineData("wood_door")]
    [InlineData("scale_wall_roof_45")]
    [InlineData("darkwood_roof_icorner_67")]
    [InlineData("stone_arch")]
    public void TheSnapPointsLandWhereTheReflectionHasThem(string prefab)
    {
        var at = new Vector3(3, 0, -2);
        foreach (float mirror in new[] { 0f, 45, 77 })
        {
            var normal = Vector3.Transform(Vector3.UnitX, Turn(0, mirror, 0));
            foreach (var turn in new[] { Turn(0, 0, 0), Turn(0, 30, 0), Turn(0, 90, 0), Turn(20, 200, 40) })
            {
                var piece = new Hammer.Placed(7, prefab, new Vector3(5, Ground + 1, 4), turn);
                var mirrored = PieceMirror.Reflected(piece, at, normal);
                Assert.Equal(7, mirrored.Index);
                var there = Snaps(mirrored);
                Assert.All(Snaps(piece), s =>
                {
                    var want = at + PieceMirror.Reflect(s - at, normal);
                    Assert.Contains(there, t => Vector3.Distance(t, want) < 0.03f);
                });
                // Reflected twice, the piece is back.
                var back = PieceMirror.Reflected(mirrored, at, normal);
                Assert.Equal(prefab, back.Prefab);
                Near(piece.Position, back.Position);
                Assert.True(Hammer.AngleDegrees(piece.Rotation, back.Rotation) < 0.1f);
            }
        }
    }

    [Fact]
    public void APieceOffItsOriginIsFlippedAboutItsMiddle()
    {
        // The hooded lantern hangs 20 cm beside its origin: its middle is what is reflected.
        var middle = PieceMirror.MiddleOf("piece_hoodedlantern");
        Assert.True(MathF.Abs(middle.X) > 0.15f);
        Assert.Equal(Vector3.Zero, PieceMirror.MiddleOf("woodwall"));
        Assert.Equal(Vector3.Zero, PieceMirror.MiddleOf("no_such_piece"));
        Assert.Equal(Vector3.Zero, PieceMirror.Middle(Hammer.Get("raise")!));
        var piece = new Hammer.Placed(0, "piece_hoodedlantern", new Vector3(4, Ground, 0), None);
        var mirrored = PieceMirror.Reflected(piece, Vector3.Zero, Vector3.UnitX);
        Near(PieceIndex.MiddleOf(piece) * new Vector3(-1, 1, 1), PieceIndex.MiddleOf(mirrored));
    }

    [Fact]
    public void TurnedEastToWestIsThePastesRule()
    {
        foreach (var euler in new[] { new Vector3(0, 30, 0), new Vector3(20, 110, -15), new Vector3(-40, 250, 70) })
        {
            var want = PieceMirror.Turned(BlueprintFormats.FromEuler(euler), Vector3.UnitX, Vector3.UnitX);
            Assert.True(Hammer.AngleDegrees(want, BlueprintFormats.FromEuler(PieceMirror.EastWest(euler))) < 0.1f, $"{euler}");
        }
    }

    [Fact]
    public void SomePiecesLookTheSameTurned()
    {
        // A wall from behind; not from its side, nor a few degrees off.
        Assert.True(PieceMirror.LooksTheSame("woodwall", Turn(0, 10, 0), Turn(0, 190, 0)));
        Assert.True(PieceMirror.LooksTheSame("woodwall", Turn(0, 10, 0), Turn(0, 13, 0)));
        Assert.False(PieceMirror.LooksTheSame("woodwall", Turn(0, 10, 0), Turn(0, 100, 0)));
        Assert.False(PieceMirror.LooksTheSame("woodwall", Turn(0, 10, 0), Turn(0, 20, 0)));
        // A floor at every quarter turn; a roof corner at none.
        Assert.True(PieceMirror.LooksTheSame("wood_floor", None, Turn(0, 270, 0)));
        Assert.False(PieceMirror.LooksTheSame("wood_roof_icorner", None, Turn(0, 90, 0)));
        // One the editor knows nothing of: at its own turn only.
        Assert.True(PieceMirror.LooksTheSame("no_such_piece", None, None));
        Assert.False(PieceMirror.LooksTheSame("no_such_piece", None, Turn(0, 180, 0)));
    }

    [Fact]
    public void ThePiecesOppositeIsFoundByItsName()
    {
        Assert.Equal(PieceMirror.Stem("piece_grausten_roof_45_corner"), PieceMirror.Stem("piece_grausten_roof_45_corner2"));
        Assert.Equal(PieceMirror.Stem("blackmarble_stair_corner"), PieceMirror.Stem("blackmarble_stair_corner_left"));
        Assert.NotEqual(PieceMirror.Stem("scale_wall_roof_26"), PieceMirror.Stem("scale_wall_roof_45"));
        Assert.Empty(PieceMirror.Opposites("woodwall"));
    }

    [Fact]
    public void HowDifferentTwoPiecesAreIsMeasuredFromTheirShapesAndSnapPoints()
    {
        static Vector3 As(Vector3 v) => v;
        static Hammer.Data Of(Hammer.Shape[] colliders, params Vector3[] snaps) => Hammer.Get("woodwall")! with { Colliders = colliders, Snaps = snaps };
        static float Differ(Hammer.Data a, Hammer.Data b) => PieceMirror.Differ(a, b, As, Vector3.Zero, Vector3.Zero);
        var ball = Of([new Hammer.Sphere(Vector3.Zero, 1)]);
        var post = Of([new Hammer.Capsule(new Vector3(0, -1, 0), new Vector3(0, 1, 0), 0.2f)]);
        Assert.Equal(0, Differ(ball, ball), 3);
        Assert.Equal(0, Differ(post, post), 3);
        Assert.True(Differ(ball, post) > 0.5f);
        // Without colliders only the snap points count: as many, at the same places.
        var one = Of([], Vector3.UnitX);
        Assert.Equal(0, Differ(one, one), 3);
        Assert.Equal(0, Differ(Of([]), Of([])), 3);
        Assert.Equal(0.25f, Differ(one, Of([], Vector3.UnitZ)), 3);
        Assert.Equal(0.25f, Differ(one, Of([], Vector3.UnitX, Vector3.UnitZ)), 3);
    }
}
