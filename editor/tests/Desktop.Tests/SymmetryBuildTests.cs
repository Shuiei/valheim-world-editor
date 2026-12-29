using System.Numerics;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using TerrainEditor.Editing;
using Xunit;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// Building with symmetry: the mirror pieces shown before the click and put down with the piece, the row or the line, in
/// one undo step; and Select's moves, turns and deletes, which do the same to the mirror pieces standing there.
/// </summary>
[Collection("World files")]
public class SymmetryBuildTests
{
    /// <summary>The kind of the pieces built.</summary>
    private const string Wall = "woodwall";

    /// <summary>The Place input building walls with one axis through the area's middle (grid 64, x 32 m).</summary>
    private static PlaceInputTests.Rig Building(PlaceTool.Modes mode = PlaceTool.Modes.Brush)
    {
        var r = new PlaceInputTests.Rig(mode);
        r.T.Chosen.Clear();
        r.T.Chosen.Add(Wall);
        r.T.Building = true;
        r.W.View.Symmetry.Choose(SymmetryKind.OneAxis);
        r.W.View.Symmetry.Put();
        return r;
    }

    /// <summary>Asserts that every piece has another across the axis, as high.</summary>
    private static void AssertMirrored(IReadOnlyList<Vector3> pieces) =>
        Assert.All(pieces, p => Assert.Contains(pieces, q => Vector3.Distance(q, new Vector3(64 - p.X, p.Y, p.Z)) < 0.01f));

    /// <summary>Where the area's pieces stand.</summary>
    private static List<Vector3> Standing(EditSession s) => [.. s.Scene.Things.Where(t => !t.Gone).Select(t => t.Position)];

    [AvaloniaFact]
    public void AClickPutsThePieceAndItsMirrorDownInOneStep()
    {
        var r = Building();
        int steps = r.S.UndoList.Count;
        r.In.Moved(r.At(70, 64), r.Size);
        // Both shown before the click; the panel counts the piece alone.
        Assert.Equal(2, r.In.Shown.Length);
        Assert.Single(r.In.PreviewNow);
        AssertMirrored([.. r.In.Shown.Select(o => o.Position)]);
        r.Click(70, 64);
        Assert.Equal((2, steps + 1), (r.S.Pending.Added, r.S.UndoList.Count));
        Assert.Equal(2, Standing(r.S).Count);
        AssertMirrored(Standing(r.S));
        Assert.Equal("Placed Wood Wall. Ctrl+Z takes it back. Also 1 mirror piece(s).", r.Last);
        r.S.Undo();
        Assert.Empty(Standing(r.S));
        // On the axis: once.
        r.In.Moved(r.At(64, 64), r.Size);
        Assert.Single(r.In.Shown);
        r.Click(64, 64);
        Assert.Single(Standing(r.S));
        Assert.Equal("Placed Wood Wall. Ctrl+Z takes it back.", r.Last);
    }

    [AvaloniaFact]
    public void ThePieceWaitsWhileTheAxisFollowsThePointer()
    {
        var r = Building();
        r.In.Moved(r.At(70, 64), r.Size);
        r.W.View.Symmetry.Place();
        Assert.Empty(r.In.Shown);
        r.W.View.Symmetry.Put();
        Assert.Equal(2, r.In.Shown.Length);
        // Not building (the Place tool's trees): no mirrors.
        r.T.Building = false;
        r.T.Notify();
        Assert.Equal(r.In.PreviewNow.Count, r.In.Shown.Length);
        r.Click(70, 64);
        Assert.DoesNotContain("mirror", r.Last);
    }

    [AvaloniaFact]
    public void ARowAndALineAreMirroredToo()
    {
        var r = Building();
        r.In.Moved(r.At(70, 64), r.Size);
        r.In.Down(r.At(70, 64), r.Size, false, false, false, 1);
        r.In.Moved(r.At(80, 64), r.Size);
        int shown = r.In.Shown.Length;
        Assert.True(shown > 4);
        AssertMirrored([.. r.In.Shown.Select(o => o.Position)]);
        r.In.Up(r.At(80, 64), r.Size);
        Assert.Equal(shown, Standing(r.S).Count);
        Assert.Equal($"Built a row of {shown / 2} × Wood Wall. Also {shown / 2} mirror piece(s).", r.Last);
        Assert.Contains($"{shown}", r.S.UndoLabel);
        r.S.Undo();
        Assert.Empty(Standing(r.S));

        // Lay's line, put down with Enter.
        r = Building(PlaceTool.Modes.Line);
        r.Click(70, 60);
        r.Click(80, 60);
        r.In.Moved(r.At(80, 60), r.Size);
        int line = r.In.PreviewNow.Count;
        Assert.True(line > 1);
        Assert.Equal(2 * line, r.In.Shown.Length);
        Assert.True(r.Key(Key.Enter));
        Assert.Equal(2 * line, Standing(r.S).Count);
        AssertMirrored(Standing(r.S));
        Assert.Equal($"Placed {line} object(s). Ctrl+Z removes them. Also {line} mirror piece(s).", r.Last);
        r.S.Undo();
        Assert.Empty(Standing(r.S));
    }

    /// <summary>Two half walls across the axis from each other, in the Select tool, with one axis through the middle.</summary>
    private static SelectToolRun.View TwoWalls()
    {
        var v = SelectToolRun.Open(SelectToolRun.T(1, SelectToolRun.Wall, 40, 30, 40), SelectToolRun.T(2, SelectToolRun.Wall, 24, 30, 40));
        v.W.View.Symmetry.Choose(SymmetryKind.OneAxis);
        v.W.View.Symmetry.Put();
        return v;
    }

    [AvaloniaFact]
    public void AMoveTakesTheMirrorPieceAlong()
    {
        var v = TwoWalls();
        var said = SelectToolRun.MessageReader(v.Tool);
        int steps = v.S.UndoList.Count;
        v.Click(40, 40);
        v.Drag(KeyModifiers.None, (40, 40), (43, 42), (45, 43));
        v.Tool.Commit();
        var standing = Standing(v.S);
        Assert.Equal(2, standing.Count);
        AssertMirrored(standing);
        Assert.Contains(standing, p => MathF.Abs(p.X - 45) < 0.5f && MathF.Abs(p.Z - 43) < 0.5f);
        // The mirror piece stays out of the selection, and the next move finds it again.
        int own = Assert.Single(v.Selected);
        Assert.True(v.S.Scene.Things[own].Position.X > 32);
        Assert.Equal("Moved 1 object(s). Ctrl+Z puts them back. Also 1 mirror piece(s).", said());
        Assert.Equal(steps + 1, v.S.UndoList.Count);

        Assert.True(v.Tool.Key(Key.OemPeriod, false));
        v.Tool.Commit();
        AssertMirrored(Standing(v.S));
        var yaws = v.S.Scene.Things.Where(t => !t.Gone).Select(t => t.Rotation.Y).ToList();
        Assert.NotEqual(0, yaws[0]);
        Assert.Equal(0, MathF.IEEERemainder(yaws[0] + yaws[1], 180), 2);

        v.S.Undo();
        v.S.Undo();
        Assert.Equal([new Vector3(40, 30, 40), new Vector3(24, 30, 40)], Standing(v.S));
    }

    [AvaloniaFact]
    public void BothSidesSelectedMoveAsOne()
    {
        var v = TwoWalls();
        var said = SelectToolRun.MessageReader(v.Tool);
        v.W.View.Select([0, 1]);
        v.Tool.OnGround = false;
        v.Tool.Lift(1);
        v.Tool.Commit();
        Assert.Equal([31f, 31f], Standing(v.S).Select(p => p.Y));
        Assert.Equal(2, v.Selected.Count);
        Assert.DoesNotContain("mirror", said());
    }

    [AvaloniaFact]
    public void DelTakesTheMirrorPieceAway()
    {
        var v = TwoWalls();
        var said = SelectToolRun.MessageReader(v.Tool);
        v.W.View.Select([0]);
        v.Tool.Delete();
        Assert.Empty(Standing(v.S));
        Assert.StartsWith("Deleted 1 object(s).", said());
        Assert.EndsWith("Also 1 mirror piece(s).", said());
        v.S.Undo();
        Assert.Equal(2, Standing(v.S).Count);
        // No mirror piece there: no error, and nothing said of it.
        v.W.View.Symmetry.Turn(45);
        v.W.View.Select([0]);
        v.Tool.Delete();
        Assert.Single(Standing(v.S));
        Assert.DoesNotContain("mirror", said());
    }
}
