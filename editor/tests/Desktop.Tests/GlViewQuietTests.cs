using System.Numerics;
using Avalonia;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using TerrainEditor.Save;
using Xunit;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// The 3D view with no area shown, which answers nothing, and what its clicks ask, first with nobody listening (a view
/// of its own in a plain window), then with someone: the clicks and the change of eye do their own part either way.
/// Also Alt while building, and the mouse turning the view when it walks.
/// </summary>
public class GlViewQuietTests
{
    /// <summary>A bare view on a flat area with a wall at view 5, 30, -5 (its box 1 × 2 × 1), and the point over it.</summary>
    private static (BareGlView B, EditSession S, Point On) Wall()
    {
        var s = TestScenes.Flat(2, new WorldScene.Thing(1, StableHash.Of("wood_wall_half"), new Vector3(37, 30, 37), Vector3.Zero, 0, true));
        var b = new BareGlView(s);
        b.V.SetBoxes([(0, new Vector3(4.5f, 30, -5.5f), new Vector3(5.5f, 32, -4.5f))]);
        return (b, s, b.At(5, 31.9f, -5));
    }

    [AvaloniaFact]
    public void WithNoAreaTheViewAnswersNothing()
    {
        var v = new GlView();
        var size = BareGlView.ViewSize;
        var at = new Point(400, 300);
        var before = v.Camera;

        Assert.Equal(0, v.GridHeight(new Vector2(3, 3)));
        Assert.Equal(0, v.GroundHeight(3, 3));
        Assert.Null(v.ScreenOfGrid(new Vector2(3, 3)));
        Assert.Null(v.WorldRay(at, size));
        Assert.Empty(v.ObjectsAt(at, size));
        Assert.False(v.FrameSelection());
        v.Orbit(10, 10, 20, 30, 40);
        Assert.Equal(before, v.Camera);
        Assert.Equal("no frame drawn yet; no area shown, its ground not on the graphics card, 0 model(s) being read, 0 read and not uploaded, not all in yet", v.PictureWaiting());
    }

    // An area shown in a view that has no size yet (its window not laid out): no point of it is on the screen.
    [AvaloniaFact]
    public void AViewWithNoSizeHasNoPointOfTheScreen()
    {
        var v = new GlView();
        v.Show(TestScenes.Flat(2).Scene, null);
        Assert.Null(v.ScreenOfGrid(new Vector2(64, 64)));
        Assert.Null(v.GridAt(new Point(0, 0), default));
        Assert.Equal(30, v.GridHeight(new Vector2(64, 64)), 3);
    }

    // Building's clicks on a piece: Shift + right to take it away, middle for its kind. They ask, whoever listens, and
    // change nothing themselves.
    [AvaloniaFact]
    public void BuildingsClicksAskWhoeverListensAndLeaveThePiece()
    {
        var (b, s, on) = Wall();
        b.V.Place = new PlaceInput(b.V, new PlaceTool { Scene = () => b.Scene, Building = true });
        b.V.Mode = ToolMode.Place;
        void Both(Point to)
        {
            b.W.MouseDown(on, MouseButton.Right, RawInputModifiers.Shift);
            b.W.MouseUp(to, MouseButton.Right, RawInputModifiers.Shift);
            b.W.MouseDown(on, MouseButton.Middle);
            b.W.MouseUp(to, MouseButton.Middle);
        }
        Both(on);
        var asked = new List<string>();
        b.V.RemoveAsked += i => asked.Add($"remove {i}");
        b.V.KindAsked += i => asked.Add($"kind {i}");
        Both(on);
        Assert.Equal(["remove 0", "kind 0"], asked);
        // Not a click: let go elsewhere, the pointer taken away, or a button let go that was not pressed here.
        Both(on + new Point(20, 0));
        b.W.MouseDown(on, MouseButton.Middle);
        b.Surface.RaiseEvent(new PointerCaptureLostEventArgs(b.Surface, new Pointer(Pointer.GetNextFreeId(), PointerType.Mouse, true)));
        b.W.MouseUp(on, MouseButton.Middle);
        // Beside the piece, a left click, and when not building.
        var beside = b.At(-20, 30, 20);
        b.W.MouseDown(beside, MouseButton.Right, RawInputModifiers.Shift);
        b.W.MouseUp(beside, MouseButton.Right, RawInputModifiers.Shift);
        b.W.MouseDown(beside, MouseButton.Middle);
        b.W.MouseUp(beside, MouseButton.Middle);
        b.V.Place.Tool.Building = false;
        Both(on);
        b.V.Place = null;
        Both(on);
        b.V.Mode = ToolMode.View;
        Both(on);
        Assert.Equal(2, asked.Count);
        Assert.False(b.Scene.Things[0].Gone);
        Assert.Empty(s.UndoList);
    }

    [AvaloniaFact]
    public void PickingAHeightStartsNoStrokeAndNoPathWhoeverListens()
    {
        var (b, s, _) = Wall();
        var spot = b.At(-5, 30, 5);
        void Pick()
        {
            b.V.Tool = BrushTool.Raise;
            b.Click(spot, RawInputModifiers.Alt);
            Assert.False(b.V.BrushDown);
            b.V.Tool = null;
            b.V.Mode = ToolMode.Path;
            b.Click(spot, RawInputModifiers.Alt | RawInputModifiers.Shift);
            b.V.Mode = ToolMode.View;
        }
        Pick();
        var picked = new List<(float Height, bool Mask)>();
        b.V.BrushAltClick += (h, mask) => picked.Add((h, mask));
        Pick();
        Assert.Equal([(30f, false), (30f, true)], picked);
        Assert.Empty(s.UndoList);
        Assert.Empty(b.V.Path.Points);
    }

    [AvaloniaFact]
    public void ADoubleClickPicksTheObjectWhoeverListens()
    {
        var (b, _, on) = Wall();
        var beside = b.At(-20, 30, 20);
        void DoubleClick(ToolMode mode)
        {
            b.V.Mode = mode;
            // A click beside it first: nothing selected, and the next click is a first one.
            b.Click(beside);
            Assert.Empty(b.V.Selected);
            b.Click(on);
            b.Click(on);
            Dispatcher.UIThread.RunJobs();
            Assert.Equal([0], b.V.Selected);
        }
        DoubleClick(ToolMode.View);
        DoubleClick(ToolMode.Select);
        var asked = new List<string>();
        b.V.SelectToolAsked += () => asked.Add("select tool");
        b.V.InspectAsked += () => asked.Add("inspector");
        DoubleClick(ToolMode.View);
        Assert.Equal(["select tool"], asked);
        DoubleClick(ToolMode.Select);
        Assert.Equal(["select tool", "inspector"], asked);
    }

    [AvaloniaFact]
    public void TheEyeChangesWhoeverListens()
    {
        var (b, _, _) = Wall();
        void WalkAndBack()
        {
            b.V.CycleEye();
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(GlView.EyeMode.Walk, b.V.Eye);
            b.V.ResetCamera();
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(GlView.EyeMode.Orbit, b.V.Eye);
        }
        WalkAndBack();
        var told = new List<GlView.EyeMode>();
        b.V.EyeChanged += told.Add;
        WalkAndBack();
        // Round a point already: nothing to tell.
        b.V.ResetCamera();
        Dispatcher.UIThread.RunJobs();
        Assert.Equal([GlView.EyeMode.Walk, GlView.EyeMode.Orbit], told);
    }

    // Alt held while building snaps finely (either Alt key), and stops when it is let go; in another tool, or with no
    // Place tool, it does nothing.
    [AvaloniaFact]
    public void AltHeldWhileBuildingIsFine()
    {
        var (b, _, _) = Wall();
        var tool = new PlaceTool { Scene = () => b.Scene, Building = true };
        b.V.Mode = ToolMode.Place;
        void Hold(Key key, PhysicalKey physical, bool fine)
        {
            b.W.KeyPress(key, RawInputModifiers.Alt, physical, null);
            Assert.Equal(fine, tool.Fine);
            b.W.KeyRelease(key, RawInputModifiers.None, physical, null);
            Assert.False(tool.Fine);
        }
        Hold(Key.LeftAlt, PhysicalKey.AltLeft, fine: false);
        b.V.Place = new PlaceInput(b.V, tool);
        Hold(Key.LeftAlt, PhysicalKey.AltLeft, fine: true);
        Hold(Key.RightAlt, PhysicalKey.AltRight, fine: true);
        Hold(Key.W, PhysicalKey.W, fine: false);
        b.V.Mode = ToolMode.View;
        Hold(Key.LeftAlt, PhysicalKey.AltLeft, fine: false);
    }

    // Round a point, the view never looks from under the ground, and the left and middle buttons slide it; walking, it
    // looks up as well as down (not quite straight), and those buttons move nothing. A mouse's side button never does.
    [AvaloniaFact]
    public void DraggingTurnsAndSlidesTheViewRoundAPointAndOnlyTurnsTheHeadWalking()
    {
        var (b, _, _) = Wall();
        var from = new Point(300, 100);
        void Drag(MouseButton button, RawInputModifiers held, Point by)
        {
            b.W.MouseDown(from, button);
            b.W.MouseMove(from + by, held);
            b.W.MouseUp(from + by, button);
        }
        void Slides(MouseButton button, RawInputModifiers held, bool slides)
        {
            var target = b.V.Camera.Target;
            Drag(button, held, new Point(40, 0));
            Assert.Equal(slides, target != b.V.Camera.Target);
        }
        Drag(MouseButton.Right, RawInputModifiers.RightMouseButton, new Point(0, 400));
        Assert.Equal(1.55f, b.V.Camera.Pitch, 4);
        Slides(MouseButton.Middle, RawInputModifiers.MiddleMouseButton, slides: true);
        Slides(MouseButton.Left, RawInputModifiers.LeftMouseButton, slides: true);
        Slides(MouseButton.XButton1, RawInputModifiers.XButton1MouseButton, slides: false);
        b.V.CycleEye();
        Drag(MouseButton.Right, RawInputModifiers.RightMouseButton, new Point(0, 400));
        Assert.Equal(1.45f, b.V.Camera.Pitch, 4);
        Slides(MouseButton.Middle, RawInputModifiers.MiddleMouseButton, slides: false);
        Slides(MouseButton.Left, RawInputModifiers.LeftMouseButton, slides: false);
    }
}
