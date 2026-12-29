using System.Numerics;
using TerrainEditor.App;
using TerrainEditor.Save;
using Xunit;
using static TerrainEditor.Desktop.Tests.SharedPlaceTool;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// Where the Place tool lays things: the outlines of rectangles and circles with and without whole pieces, a row's
/// direction, a kind picked by weight, a piece beside others near and far, the hammer's snapping modes, and the points
/// outside the area or refused by the Mask.
/// </summary>
public class PlaceToolLayingTests
{
    private const string Wall = "woodwall", Floor = "wood_floor";

    [Fact]
    public void ARectanglesOutlineIsOneRunOrFourEndToEnd()
    {
        var (t, _) = Tool();
        ChooseWallLine(t, Wall, PlaceTool.LineShapes.Rect);
        t.EndToEnd = false;
        t.FigA = new Vector2(40, 40);
        // Too thin either way: no rectangle yet.
        t.FigB = new Vector2(40.4f, 50);
        Assert.Empty(t.LineRuns());
        t.FigB = new Vector2(50, 40.4f);
        Assert.Empty(t.LineRuns());
        t.FigB = new Vector2(50, 46);
        Assert.Equal([new Vector2(40, 40), new(50, 40), new(50, 46), new(40, 46), new(40, 40)], Assert.Single(t.LineRuns()));
        t.EndToEnd = true;
        var sides = t.LineRuns();
        Assert.Equal(4, sides.Count);
        Assert.All(sides, side => Assert.Equal(2, side.Count));
        Assert.Equal(sides[0][0], sides[3][1]);
    }

    [Fact]
    public void ACircleHasAPointAPieceEndToEndAndIsSmoothOtherwise()
    {
        var (t, _) = Tool();
        ChooseWallLine(t, Wall, PlaceTool.LineShapes.Circle);
        t.FigA = new Vector2(50, 50);
        t.FigB = new Vector2(56, 50);
        t.EndToEnd = false;
        // Every metre and a half: 2π × 6 / 1.5 is 25.1.
        Assert.Equal(27, Assert.Single(t.LineRuns()).Count);
        t.EndToEnd = true;
        int pieces = (int)MathF.Round(MathF.Tau * 6 / t.EndsOf(Wall)!.Len);
        var run = Assert.Single(t.LineRuns());
        Assert.Equal(pieces + 1, run.Count);
        Assert.Equal(t.EndsOf(Wall)!.Len, Vector2.Distance(run[0], run[1]), 2);
        // No kind chosen: nothing to go end to end.
        t.Chosen.Clear();
        Assert.Equal(27, Assert.Single(t.LineRuns()).Count);
    }

    [Fact]
    public void ARowGoesWhereItIsDraggedAndIsOnePieceWithNoDrag()
    {
        var first = new PlaceTool.Placement(Floor, new Vector3(10, 35, 20), Vector3.Zero, 0, new Vector2(42, 52));
        Assert.Equal([first], PlaceTool.Row(first, first.Position));
        Assert.Equal([10f, 12, 14], PlaceTool.Row(first, first.Position + new Vector3(4, 0, 0.5f)).Select(o => o.Position.X));
        Assert.Equal([20f, 18, 16], PlaceTool.Row(first, first.Position + new Vector3(0.5f, 0, -4)).Select(o => o.Position.Z));
    }

    [Fact]
    public void AKindIsPickedByItsWeight()
    {
        var t = new PlaceTool();
        t.Weights["Beech1"] = 3;
        string[] names = ["Beech1", "Oak1"];
        Assert.Equal("Beech1", t.PickName(names, 0));
        Assert.Equal("Beech1", t.PickName(names, 0.74f));
        Assert.Equal("Oak1", t.PickName(names, 0.76f));
        // The very end is the last one's.
        Assert.Equal("Oak1", t.PickName(names, 1));
    }

    [Fact]
    public void APieceSnapsToWallsWithinReachOnly()
    {
        // A wall standing at grid (64, 64), facing north.
        var (t, _) = Tool(new WorldScene.Thing(1, StableHash.Of(Wall), new Vector3(32, 30, 32), Vector3.Zero, 0, true));
        NameWallAndBeech(t);
        t.Chosen.Clear();
        t.Chosen.Add(Wall);
        t.AutoSnap();
        t.Preview(new Vector2(66.3f, 64.2f));
        Assert.Equal(PlaceTool.SnapWays.Beside, t.Snapped?.Way);
        // Near it with no snap point in reach, and too far off either way: where the cursor is.
        foreach (var at in new[] { new Vector2(72, 64), new Vector2(80, 64), new Vector2(64, 80) })
        {
            Assert.Equal(at, Assert.Single(t.Preview(at)).G);
            Assert.Null(t.Snapped);
        }
    }

    [Fact]
    public void TheHammerSnapsUnlessItIsToldNotTo()
    {
        // A floor at grid (64, 64); another aimed at the ground 2.2 m east of it: 20 cm past where they meet.
        var (t, s) = Tool(new WorldScene.Thing(1, StableHash.Of(Floor), new Vector3(32, 30, 32), Vector3.Zero, 0, true));
        t.NameOf = h => h == StableHash.Of(Floor) ? Floor : null;
        t.Chosen.Clear();
        t.Chosen.Add(Floor);
        t.Building = true;
        t.GridStep = 0;
        var at = new Vector2(66.2f, 64);
        float? X()
        {
            var placed = t.Preview(at);
            return placed.Count == 0 ? null : placed[0].Position.X;
        }
        Assert.Null(X());
        t.AimRay = (new Vector3(34.2f, 100, 32), -Vector3.UnitY, 70);
        Assert.Equal(34, X()!.Value, 3);
        Assert.Equal(PlaceTool.SnapWays.To, t.Snapped?.Way);
        Assert.Null(t.ActiveSnap);

        t.SnapMode = PlaceTool.SnapModes.Free;
        Assert.Equal(34.2f, X()!.Value, 3);
        Assert.Null(t.Snapped);
        t.SnapMode = PlaceTool.SnapModes.Auto;
        t.SnapTo = false;
        Assert.Equal(34.2f, X()!.Value, 3);
        t.SnapTo = true;
        // Alt: a quarter of a metre from the area's middle, and no snapping.
        t.Fine = true;
        Assert.Equal(34.25f, X()!.Value, 3);
        Assert.Null(t.Snapped);
        t.Fine = false;
        t.SnapMode = PlaceTool.SnapModes.Manual;
        t.SnapPoint = -1;
        Assert.NotNull(X());
        Assert.Equal((4, 4), (t.ActiveSnap!.Value.Number, t.ActiveSnap.Value.Count));

        // Aimed at the sky: nothing there to build on.
        t.AimRay = (new Vector3(34.2f, 100, 32), Vector3.UnitY, null);
        Assert.Null(X());
        Assert.Single(s.Scene.Things);
    }

    [Fact]
    public void NothingGoesOutsideTheAreaOrWhereTheMaskRefuses()
    {
        var (t, _) = Tool();
        t.OneAtATime = true;
        Assert.Single(t.Preview(new Vector2(50, 50)));
        Assert.Empty(t.Preview(new Vector2(0.5f, 50)));
        t.Mask = () => _ => 0;
        Assert.Empty(t.Preview(new Vector2(50, 50)));
    }

    [Fact]
    public void ALoadedPresetSaysWhatWasLeftOut()
    {
        var t = new PlaceTool();
        var berries = PlaceTool.BuiltIn[3];
        Assert.Equal(Lang.T("place.msg.preset", PlaceTool.ShownName(berries), "RaspberryBush 2, BlueberryBush 1"), t.Load(berries, _ => true).Shown);
        Assert.Equal(Lang.T("place.msg.presetLeftOut", PlaceTool.ShownName(berries), "RaspberryBush 2", 1), t.Load(berries, n => n == "RaspberryBush").Shown);
        Assert.Equal(["RaspberryBush"], t.Chosen);
    }

    [Fact]
    public void OnlyAWholeShapeIsTurned()
    {
        var t = new PlaceTool { Mode = PlaceTool.Modes.Zone };
        Assert.False(t.TurnShape(90));
        t.Points.AddRange([new(0, 0), new(4, 0), new(4, 2)]);
        Assert.True(t.TurnShape(90));
        Assert.Equal(90, t.ShapeTurn);
        // Round the middle of what is drawn, clockwise seen from above.
        Assert.True(Vector2.Distance(new Vector2(1, 3), t.Xf(new Vector2(0, 0))) < 1e-4f);

        t = new PlaceTool { Mode = PlaceTool.Modes.Grid };
        Assert.False(t.TurnShape(90));
        t.GridA = new Vector2(0, 0);
        Assert.False(t.TurnShape(90));
        t.GridB = new Vector2(10, 4);
        Assert.True(t.TurnShape(-45));
        Assert.Equal(-45, t.ShapeTurn);
    }
}
