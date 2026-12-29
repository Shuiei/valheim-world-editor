using System.Numerics;
using Avalonia;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using TerrainEditor.App;
using TerrainEditor.Editing;
using TerrainEditor.Save;
using WorldEditor.Tests;
using Xunit;
using static TerrainEditor.Desktop.Tests.SelectToolRun;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// The Select tool of a view on its own, each action done first with nobody listening and then with every message
/// read: the same is done, and what is said is what was done (linked groups by their name and number too).
/// </summary>
[Collection("World files")]
public class SelectToolToldTests
{
    private static readonly Size Size = new(800, 600);
    private static readonly Point Middle = new(400, 300);

    /// <summary>
    /// A view showing a flat 2 × 2 zone area with these objects, their boxes known, looking straight down on world
    /// point (40, 40); and its edit session.
    /// </summary>
    private static (GlView V, EditSession S) View(params WorldScene.Thing[] things)
    {
        var v = new GlView();
        var s = TestScenes.Flat(2, things);
        v.Show(s.Scene, null);
        Look(v, s);
        return (v, s);
    }

    /// <summary>Every object's box given to the view, and its camera put 40 m above world point (40, 40).</summary>
    private static void Look(GlView v, EditSession s)
    {
        v.SetBoxes(Enumerable.Range(0, s.Scene.Things.Count).Select(i => Box(s.Scene, i)));
        var c = new Vector3(40 - s.Scene.Cx, 30, -(40 - s.Scene.Cz));
        v.SetCamera(c + new Vector3(0, 40, 0.01f), c, (float)Size.AspectRatio);
    }

    /// <summary>What the tool says from now on, with whether it is a warning.</summary>
    private static List<(string, bool)> Told(GlView v)
    {
        var told = new List<(string, bool)>();
        v.SelectTool.Message += (m, warn) => told.Add((m.Shown, warn));
        return told;
    }

    /// <summary>A second ship, with its own id: a root at (x, 30, z) and a floor on it.</summary>
    private static List<int> AddSmallShip(EditSession s, float x, float z)
    {
        const int Id = 600;
        var at = new Vector3(x, 30, z);
        int floor = StableHash.Of("wood_floor");
        return s.Commit("A small ship", null, [],
        [
            (new NewObject(0, TestScenes.ShipRoot, at, Vector3.Zero, 0, null, false, MadeObjects.VehicleRoot("stone_wall_2x1", at, Vector3.Zero, Id)), true),
            (new NewObject(0, floor, at, Vector3.Zero, 0, null, false, MadeObjects.VehiclePart("wood_floor", at, Id, new Vector3(2, 0, 0), Vector3.Zero)), true),
        ]);
    }

    [AvaloniaFact]
    public void AllNoneHiddenAndShown()
    {
        new GlView().SelectTool.SelectAll();
        var (v, _) = View(T(1, Beech, 30, 30, 30, false), T(2, Beech, 50, 30, 50, false), T(3, Wall, 60, 30, 60));
        var tool = v.SelectTool;
        void Act()
        {
            tool.SelectAll();
            Assert.Equal([0, 1, 2], v.Selected.Order());
            tool.SelectNone();
            Assert.Empty(v.Selected);
            tool.HideSelected();
            tool.Frame();
            v.Select([1]);
            tool.HideSelected();
            tool.SelectAll();
            Assert.Equal([0, 2], v.Selected.Order());
            tool.ShowHidden();
            tool.SelectNone();
            tool.SelectAll();
            Assert.Equal([0, 1, 2], v.Selected.Order());
        }
        Act();
        var told = Told(v);
        Act();
        Assert.Equal(
        [
            (Lang.T("select.msg.all", 3), false),
            (Lang.T("select.msg.none"), false),
            (Lang.T("select.msg.hideFirst"), true),
            (Lang.T("select.msg.frameFirst"), true),
            (Lang.T("select.msg.hidden", 1), false),
            (Lang.T("select.msg.all", 2), false),
            (Lang.T("select.msg.shown", 1), false),
            (Lang.T("select.msg.none"), false),
            (Lang.T("select.msg.all", 3), false),
        ], told);
    }

    [AvaloniaFact]
    public void SameKindInvertedAndWholeBuilding()
    {
        var (v, _) = View(T(1, Beech, 30, 30, 30, false), T(2, Beech, 50, 30, 50, false), T(3, Wall, 60, 30, 60));
        var tool = v.SelectTool;
        void Act()
        {
            v.Select([]);
            tool.SameKind();
            tool.WholeBuilding();
            Assert.Empty(v.Selected);
            v.Select([0]);
            tool.SameKind();
            Assert.Equal([0, 1], v.Selected.Order());
            tool.Invert();
            Assert.Equal([2], v.Selected);
            tool.WholeBuilding();
            Assert.Equal([2], v.Selected);
        }
        Act();
        var told = Told(v);
        Act();
        Assert.Equal(
        [
            (Lang.T("select.msg.sameFirst"), true),
            (Lang.T("select.msg.buildingFirst"), true),
            (Lang.T("select.msg.same", 2), false),
            (Lang.T("select.msg.inverted", 1), false),
            (Lang.T("select.msg.building", 1), false),
        ], told);
    }

    [AvaloniaFact]
    public void DroppedOntoTheGroundOrLeftAsHighPastTheAreasEdge()
    {
        static void Act(Action<GlView> listen)
        {
            var (v, s) = View(T(1, Beech, 40, 36, 40, false), T(2, Beech, 120, 36, 40, false));
            listen(v);
            v.Select([0, 1]);
            v.SelectTool.Drop();
            v.SelectTool.Commit();
            Assert.Equal([(40f, 30f), (120f, 36f)], s.Scene.Things.Where(t => !t.Gone).Select(t => (t.Position.X, MathF.Round(t.Position.Y, 2))).Order());
        }
        Act(_ => { });
        List<(string, bool)> told = [];
        Act(v => told = Told(v));
        Assert.Contains((Lang.T("select.msg.dropped", 2, 0, 2), false), told);
    }

    // The ships are moved, dropped and deleted whole, by one of their parts.
    [AvaloniaTheory]
    [InlineData(1)]
    [InlineData(2)]
    public void WholeShipsAreMovedAndDeleted(int ships)
    {
        int parts = ships == 1 ? 5 : 7;
        void Act(Action<GlView> listen)
        {
            var (v, s) = View();
            List<int> chosen = [TestScenes.AddShip(s)[1]];
            if (ships == 2)
            {
                chosen.Add(AddSmallShip(s, 20, 20)[0]);
            }
            listen(v);
            var tool = v.SelectTool;
            v.Select(chosen);
            // A ship keeps its height; the move this began is dropped.
            tool.Drop();
            Assert.True(tool.Cancel());
            tool.Lift(1);
            tool.Commit();
            Assert.Equal(parts, v.Selected.Count);
            var roots = s.Scene.Things.Where(t => !t.Gone && t.Prefab == TestScenes.ShipRoot).ToList();
            Assert.Equal(ships, roots.Count);
            Assert.All(roots, t => Assert.Equal(31, t.Position.Y, 2));
            tool.Delete();
            Assert.All(s.Scene.Things, t => Assert.True(t.Gone), throwIfEmpty: true);
        }
        Act(_ => { });
        List<(string Text, bool Warn)> told = [];
        Act(v => told = Told(v));
        string Whole(string how) => ships == 1
            ? Lang.T("select.msg.wholeGroup." + how, "vehicle")
            : Lang.T("select.msg.wholeGroups." + how, "vehicle", 2);
        Assert.Equal((Lang.T("select.msg.noDrop", "vehicle"), true), told[0]);
        Assert.Equal((Lang.T("select.msg.cancelled"), false), told[1]);
        Assert.StartsWith(Lang.T("select.msg.moving", parts, Whole("move"), 0f, "", Lang.T("select.msg.lifted", 1f), ""), told[2].Text);
        Assert.Equal((Lang.T("select.msg.moved", parts, Whole("move")), false), told[3]);
        Assert.Equal((Lang.T("select.msg.deleted", parts, Whole("go")), false), told[4]);
        Assert.Equal(5, told.Count);
    }

    [AvaloniaFact]
    public void ADoubleClickTakesTheWholeShipOrTheWholeBuilding()
    {
        var (v, s) = View();
        var ship = TestScenes.AddShip(s);
        Look(v, s);
        v.SelectTool.Down(Middle, Size, KeyModifiers.None, 2);
        Assert.Equal(ship.Order(), v.Selected.Order());
        v.Select([]);
        var told = Told(v);
        v.SelectTool.Down(Middle, Size, KeyModifiers.None, 2);
        Assert.Equal(ship.Order(), v.Selected.Order());
        Assert.Equal([(Lang.T("select.msg.wholeLinked", "vehicle", 5), false)], told);

        // A wall of no ship: the building; looked at only (no edit session to know the ships by), too.
        (v, s) = View(T(1, Floor, 40, 30, 40), T(2, Floor, 42, 30, 40), T(3, Floor, 60, 30, 40));
        v.SelectTool.Down(Middle, Size, KeyModifiers.None, 2);
        Assert.Equal([0, 1], v.Selected.Order());
        v.Select([]);
        s.Scene.Session = null;
        v.SelectTool.Down(Middle, Size, KeyModifiers.None, 2);
        Assert.Equal([0, 1], v.Selected.Order());
    }

    [AvaloniaFact]
    public void AZoneOnTheGroundStartsOnTheGroundOnly()
    {
        var (v, s) = View(T(1, Beech, 60, 30, 60, false));
        var tool = v.SelectTool;
        tool.ZoneOnGround = true;
        tool.Down(Middle, Size, KeyModifiers.None, 1);
        tool.Moved(new Point(430, 300), Size);
        Assert.Equal(2, tool.Lasso!.Length);
        tool.Up(new Point(430, 300), Size, KeyModifiers.None);
        Assert.Null(tool.Lasso);
        // Looking at the sky: no zone, a click on nothing, which clears the selection.
        v.Select([0]);
        var eye = new Vector3(40 - s.Scene.Cx, 40, -(40 - s.Scene.Cz));
        v.SetCamera(eye, eye + new Vector3(1, 1, 0), (float)Size.AspectRatio);
        tool.Down(Middle, Size, KeyModifiers.None, 1);
        tool.Moved(new Point(430, 300), Size);
        Assert.Null(tool.Lasso);
        Assert.Empty(v.Selected);
    }

    [AvaloniaFact]
    public void ABoxOnScreenIsDrawnOnceThePointerHasGoneFarEnough()
    {
        var (v, _) = View(T(1, Beech, 40, 30, 40, false));
        var tool = v.SelectTool;
        void Act()
        {
            tool.Down(new Point(100, 100), Size, KeyModifiers.None, 1);
            tool.Moved(new Point(103, 100), Size);
            Assert.Null(tool.ScreenBox);
            tool.Moved(new Point(500, 400), Size);
            Assert.Equal(new Rect(100, 100, 400, 300), tool.ScreenBox);
            // Drawn small again, it is still a box.
            tool.Moved(new Point(102, 100), Size);
            Assert.Equal(new Rect(100, 100, 2, 0), tool.ScreenBox);
            tool.Up(new Point(102, 100), Size, KeyModifiers.None);
            Assert.Null(tool.ScreenBox);
            Assert.Empty(v.Selected);
        }
        Act();
        var told = Told(v);
        Act();
        Assert.Equal([(Lang.T("select.msg.zoneEmpty"), false)], told);
    }

    [AvaloniaFact]
    public void ADragMovesTheSelectionAndThePointerAloneDoesNot()
    {
        var (v, s) = View(T(1, Beech, 40, 30, 40, false));
        var tool = v.SelectTool;
        tool.Moved(new Point(500, 300), Size);
        Assert.False(tool.Moving);
        v.Select([0]);
        tool.Down(Middle, Size, KeyModifiers.None, 1);
        tool.Moved(new Point(500, 300), Size);
        Assert.True(tool.Moving);
        tool.Up(new Point(500, 300), Size, KeyModifiers.None);
        Assert.False(tool.Moving);
        // The top of the view is north: to the right is east.
        var moved = Assert.Single(s.Scene.Things, t => !t.Gone).Position;
        Assert.True(moved.X > 42, moved.ToString());
        Assert.Equal(40, moved.Z, 1);
    }

    [AvaloniaFact]
    public void TheKeysLiftByTheStepAndByAFifthOfItWithShift()
    {
        var (v, s) = View(T(1, Beech, 40, 30, 40, false));
        v.Select([0]);
        Assert.True(v.SelectTool.Key(Key.PageUp, shift: false));
        Assert.True(v.SelectTool.Key(Key.PageUp, shift: true));
        v.SelectTool.Commit();
        Assert.Equal(30 + v.SelectTool.LiftStep * 1.2f, Assert.Single(s.Scene.Things, t => !t.Gone).Position.Y, 2);
    }

    [AvaloniaFact]
    public void ARunestoneIsNotMovedAndATreeGoesWithTheFloorThatSnaps()
    {
        var stone = new WorldScene.Thing(4, StableHash.Of("Runestone_Meadows"), new Vector3(40, 30, 40), Vector3.Zero, 1, false);
        var (v, _) = View(stone);
        v.Select([0]);
        v.SelectTool.Lift(1);
        var told = Told(v);
        v.SelectTool.Lift(1);
        Assert.False(v.SelectTool.Moving);
        Assert.Equal([(Lang.T("select.msg.runestones"), true)], told);

        // A floor lifted beside another snaps back to its corner, and the tree moved with it goes along.
        var (view, s) = View(T(1, Beech, 40, 30, 44, false), T(2, Floor, 40, 30, 40), T(3, Floor, 42.3f, 30, 40));
        view.Select([0, 1]);
        view.SelectTool.Lift(0.1f);
        view.SelectTool.Commit();
        var tree = s.Scene.Things.Last(t => !t.Gone && t.Prefab == Beech).Position;
        var floor = s.Scene.Things.Last(t => !t.Gone && t.Prefab == Floor).Position;
        Assert.Equal((40.3f, 30f, 40f), (MathF.Round(floor.X, 2), MathF.Round(floor.Y, 2), MathF.Round(floor.Z, 2)));
        Assert.Equal((40.3f, 44f), (MathF.Round(tree.X, 2), MathF.Round(tree.Z, 2)));
    }
}
