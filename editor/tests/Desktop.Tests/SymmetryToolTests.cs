using System.Numerics;
using Avalonia.Headless.XUnit;
using TerrainEditor.App;
using TerrainEditor.Editing;
using TerrainEditor.Save;
using Xunit;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// Symmetry's setting in the view: chosen, its axis put, turned, moved and given back, on a piece's points and on the
/// ground's grid; the mirror pieces of what is put down, those outside the area left out, and what is said of them.
/// </summary>
public class SymmetryToolTests
{
    /// <summary>The kind of the pieces in these tests.</summary>
    private const string Wall = "woodwall";

    /// <summary>The middle of the flat 2 × 2 zone area: where an axis starts.</summary>
    private static readonly Vector3 Middle = new(32, 30, 32);

    /// <summary>A view on a flat area with these things, its symmetry and what that said.</summary>
    private static (BareGlView B, SymmetryTool Tool, List<string> Said) Open(params WorldScene.Thing[] things)
    {
        var b = new BareGlView(TestScenes.Flat(2, things));
        var said = new List<string>();
        b.V.Symmetry.Message += t => said.Add(t.Shown);
        return (b, b.V.Symmetry, said);
    }

    /// <summary>A piece standing at a place of the world.</summary>
    private static WorldScene.Thing Standing(int id, string prefab, float x, float y, float z) => new(id, StableHash.Of(prefab), new Vector3(x, y, z), Vector3.Zero, 0, true);

    /// <summary>A piece to put down at a place of the world.</summary>
    private static PlaceTool.Placement Put(string prefab, float x, float z, float yaw = 0) => new(prefab, new Vector3(x, 31, z), new Vector3(0, yaw, 0), 1, new Vector2(x + 32, z + 32));

    /// <summary>The axis follows the pointer to a point of the world.</summary>
    private static void Point(BareGlView b, float x, float y, float z, bool fine = false) => b.V.Symmetry.Moved(b.At(x - 32, y, 32 - z), BareGlView.ViewSize, fine);

    [AvaloniaFact]
    public void AnAxisIsChosenPutTurnedAndGivenBack()
    {
        var (_, tool, said) = Open();
        int changes = 0;
        tool.Changed += () => changes++;
        // Off: there is no axis to put, turn or give back.
        tool.Choose(SymmetryKind.Off);
        tool.Place();
        tool.Turn(45);
        tool.Put();
        tool.Cancel();
        Assert.Equal((Symmetry.None, 0), (tool.Now, changes));
        Assert.Empty(said);

        // Chosen, it follows the pointer from the area's middle; Esc then means no symmetry.
        tool.Choose(SymmetryKind.OneAxis);
        Assert.True(tool.Placing);
        Assert.Equal(new Symmetry(SymmetryKind.OneAxis, Middle, 0), tool.Now);
        Assert.StartsWith("Click where the axis goes", said[^1]);
        tool.Cancel();
        Assert.Equal((Symmetry.None, false), (tool.Now, tool.Placing));
        Assert.Equal("Symmetry is off.", said[^1]);

        // Another kind meanwhile keeps the axis where it is, still following.
        tool.Choose(SymmetryKind.OneAxis);
        tool.Choose(SymmetryKind.TwoAxes);
        Assert.True(tool.Placing);
        tool.Put();
        Assert.False(tool.Placing);
        Assert.StartsWith("The axis is set", said[^1]);
        tool.Turn(-45);
        Assert.Equal(315, tool.Now.Turn);
        tool.Turn(90);
        Assert.Equal(45, tool.Now.Turn);

        // Moved again: Esc puts it back as it was, Place axis once more puts it down.
        tool.Place();
        Assert.True(tool.Placing);
        tool.Turn(45);
        tool.Cancel();
        Assert.Equal(new Symmetry(SymmetryKind.TwoAxes, Middle, 45), tool.Now);
        Assert.Equal("The axis is back where it was.", said[^1]);
        tool.Place();
        tool.Place();
        Assert.False(tool.Placing);
        tool.Choose(SymmetryKind.Off);
        Assert.Equal(Symmetry.None, tool.Now);
        Assert.Equal("Symmetry is off.", said[^1]);
    }

    [AvaloniaFact]
    public void WithoutAnAreaThereIsNothingToMirror()
    {
        var tool = new GlView().Symmetry;
        tool.Choose(SymmetryKind.OneAxis);
        Assert.False(tool.Now.On);
        Assert.Empty(tool.StandingMirrors([0]));
        Assert.Equal(SymmetryTool.Mirrored.None, tool.MirrorsOf([Put(Wall, 37, 35)]));
        Assert.Equal(Said.Empty, tool.Told([Wall], SymmetryTool.Mirrored.None));
    }

    [AvaloniaFact]
    public void AnotherAreaKeepsTheAxisOnlyInTheSameWorld()
    {
        var (b, tool, _) = Open();
        tool.Choose(SymmetryKind.OneAxis);
        tool.Put();
        // An area of no world the editor holds open: another place, no symmetry.
        b.V.Show(TestScenes.Flat(2).Scene, null);
        Assert.False(tool.Now.On);
        // Off already: nothing changes.
        int changes = 0;
        tool.Changed += () => changes++;
        b.V.Show(TestScenes.Flat(2).Scene, null);
        Assert.Equal(0, changes);
    }

    [AvaloniaFact]
    public void OnTheGroundTheAxisGoesByTheGrid()
    {
        var (b, tool, _) = Open();
        tool.Choose(SymmetryKind.OneAxis);
        Point(b, 37.3f, 30, 39.4f);
        Assert.Equal(new Vector3(37, 30, 39), tool.Now.Centre);
        // The building bar's grid, counted from the area's middle; Alt: a quarter metre.
        tool.GridStep = 2;
        Point(b, 37.3f, 30, 39.4f);
        Assert.Equal(new Vector3(38, 30, 40), tool.Now.Centre);
        Point(b, 37.3f, 30, 39.4f, fine: true);
        Assert.Equal(new Vector3(37.25f, 30, 39.5f), tool.Now.Centre);
        // At the area's edge, or once it is put down: it stays.
        Point(b, -31.8f, 30, 32);
        Assert.Equal(new Vector3(37.25f, 30, 39.5f), tool.Now.Centre);
        tool.Put();
        Point(b, 32, 30, 32);
        Assert.Equal(new Vector3(37.25f, 30, 39.5f), tool.Now.Centre);
    }

    [AvaloniaFact]
    public void OnAPieceTheAxisGoesToASnapPointOrItsMiddle()
    {
        var gone = Standing(3, Wall, 44, 31, 40) with { Gone = true };
        var (b, tool, _) = Open(Standing(1, Wall, 40, 31, 40), new WorldScene.Thing(2, StableHash.Of("Beech1"), new Vector3(20, 30, 20), Vector3.Zero, 1, false), gone);
        tool.Choose(SymmetryKind.Around6);
        // The wall's top by its end; its face by its middle.
        Point(b, 40.9f, 32, 40);
        Assert.True(Vector3.Distance(new Vector3(41, 32, 40), tool.Now.Centre) < 1e-3f, $"{tool.Now.Centre}");
        Point(b, 40, 31, 39.85f);
        Assert.True(Vector3.Distance(new Vector3(40, 31, 40), tool.Now.Centre) < 1e-3f, $"{tool.Now.Centre}");
        // A piece taken away and a tree are no pieces: the ground under them.
        Point(b, 44, 30, 40);
        Assert.Equal(new Vector3(44, 30, 40), tool.Now.Centre);
        Point(b, 20, 30, 20);
        Assert.Equal(new Vector3(20, 30, 20), tool.Now.Centre);
    }

    [AvaloniaFact]
    public void ThePiecesPutDownGetTheirMirrors()
    {
        var (b, tool, _) = Open(Standing(1, Wall, 20, 31, 20));
        var pieces = new[] { Put(Wall, 37, 35, 30), Put(Wall, 32, 40), Put(Wall, 44, 20) };
        Assert.Empty(tool.MirrorsOf(pieces).Placed);
        tool.Choose(SymmetryKind.OneAxis);
        tool.Put();
        Assert.Equal(SymmetryTool.Mirrored.None, tool.MirrorsOf([]));
        // One on the axis has none, and one whose place is taken by the same piece neither.
        var mirrored = tool.MirrorsOf(pieces);
        var mirror = Assert.Single(mirrored.Placed);
        Assert.Equal(0, mirrored.Outside);
        Assert.Equal((Wall, 1f), (mirror.Name, mirror.Scale));
        Assert.True(Vector3.Distance(new Vector3(27, 31, 35), mirror.Position) < 1e-3f);
        Assert.Equal(330, (mirror.Rotation.Y % 360 + 360) % 360, 2);
        Assert.True(Vector2.Distance(new Vector2(59, 67), mirror.G) < 1e-3f);
        // By the area's edge the other side is outside it.
        tool.Place();
        Point(b, 90, 30, 32);
        tool.Put();
        mirrored = tool.MirrorsOf([Put(Wall, 80, 35), Put(Wall, 88, 35)]);
        Assert.Equal((1, 1), (mirrored.Placed.Count, mirrored.Outside));
        Assert.Equal("Also 1 mirror piece(s). 1 mirror piece(s) would be outside the area: left out.", tool.Told([Wall], mirrored).Shown);
    }

    [AvaloniaFact]
    public void APieceWithNoMirrorImageIsToldOnce()
    {
        var (_, tool, _) = Open();
        tool.Choose(SymmetryKind.OneAxis);
        tool.Put();
        var mirrored = tool.MirrorsOf([Put("portal_wood", 37, 35)]);
        Assert.EndsWith("has no true mirror image in the game: its mirror pieces are turned as near as can be.", tool.Told(["portal_wood", "portal_wood"], mirrored).Shown);
        Assert.Equal("Also 1 mirror piece(s).", tool.Told(["portal_wood"], mirrored).Shown);
        Assert.Equal(Said.Empty, tool.Told([Wall], SymmetryTool.Mirrored.None));
        // Round a point pieces are only turned: nothing to say.
        tool.Choose(SymmetryKind.Off);
        tool.Choose(SymmetryKind.Around4);
        Assert.Equal("Also 3 mirror piece(s).", tool.Told(["portal_wood"], tool.MirrorsOf([Put("portal_wood", 37, 35)])).Shown);
    }

    [AvaloniaFact]
    public void TheMirrorsStandingAreFoundButForALinkedGroupsParts()
    {
        var session = TestScenes.Flat(2, Standing(1, Wall, 40, 31, 50), Standing(2, Wall, 24, 31, 50), Standing(3, "wood_floor", 24, 30, 38), Standing(4, "wood_floor", 40, 30, 60));
        var ship = TestScenes.AddShip(session);
        var tool = new BareGlView(session).V.Symmetry;
        Assert.Empty(tool.StandingMirrors([0]));
        tool.Choose(SymmetryKind.OneAxis);
        tool.Put();
        var found = Assert.Single(tool.StandingMirrors([0]));
        Assert.Equal((0, 1), (found.Of, found.Piece.Index));
        Assert.Empty(tool.StandingMirrors([0, 1]));
        // Nothing stands across from it; a ship's floor does, but never goes alone.
        Assert.Empty(tool.StandingMirrors([3]));
        Assert.True(Vector3.Distance(new Vector3(40, 30, 38), session.Scene.Things[ship[1]].Position) < 1e-3f);
        Assert.Empty(tool.StandingMirrors([2]));
    }

    [Theory]
    [InlineData(SymmetryKind.OneAxis, 1)]
    [InlineData(SymmetryKind.TwoAxes, 2)]
    [InlineData(SymmetryKind.Around3, 0)]
    public void TheMarksShowEachAxisOnTheGround(SymmetryKind kind, int planes)
    {
        var s = TestScenes.Flat(2).Scene;
        var symmetry = new Symmetry(kind, Middle, 30);
        (float[] lines, float[] triangles) = GlView.SymmetryMarks(s, symmetry, outlined: false);
        Assert.Equal(planes * 18, triangles.Length);
        Assert.Equal(0, lines.Length % 6);
        // Within the area, near the ground but for the post in the middle.
        Assert.All(Enumerable.Range(0, lines.Length / 3), i =>
        {
            Assert.InRange(lines[3 * i], -64.01f, 64.01f);
            Assert.InRange(lines[3 * i + 1], 29.9f, 36.2f);
            Assert.InRange(lines[3 * i + 2], -64.01f, 64.01f);
        });
        // The planes' outlines are drawn only while the axis is put.
        Assert.Equal(lines.Length + planes * 18, GlView.SymmetryMarks(s, symmetry, outlined: true).Lines.Length);
        // In a dungeon the marks are at the point's own height.
        float[] indoors = GlView.SymmetryMarks(s, symmetry with { Centre = new Vector3(32, 5000, 32) }, outlined: false).Lines;
        Assert.All(Enumerable.Range(0, indoors.Length / 3), i => Assert.InRange(indoors[3 * i + 1], 4999.9f, 5006.1f));
    }
}
