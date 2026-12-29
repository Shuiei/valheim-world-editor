using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.LogicalTree;
using TerrainEditor.App;
using Xunit;
using static TerrainEditor.Desktop.Tests.NewWorldPageTests;
using K = TerrainEditor.App.MasterMap.Kind;
using T = TerrainEditor.Desktop.MasterMapCanvas.Tool;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// Drawing a world with the mouse: the brush, the fill, the start point and the markers, each an undo step; and the
/// view moved and zoomed over it.
/// </summary>
public class DrawWorldPaintTests
{
    [AvaloniaFact]
    public void ADragPaintsOneStrokeThatUndoTakesBackAndRedoMakesAgain()
    {
        using var r = new DrawWorldRun();
        Assert.False(r.P.UndoButton.IsEnabled);
        Assert.False(r.P.Unsaved);
        r.Drag((-2000, 500), (2000, 500));
        // One move of the mouse, and yet a line without gaps, as wide as the brush.
        for (int x = -2000; x <= 2000; x += 50)
        {
            Assert.Equal(K.Meadows, r.KindAt(x, 500));
        }
        Assert.Equal(K.Meadows, r.KindAt(0, 500 + 350));
        Assert.Equal(K.DeepSea, r.KindAt(0, 500 + 450));
        Assert.True(r.P.Unsaved);
        Assert.True(r.P.UndoButton.IsEnabled);
        Assert.False(r.P.RedoButton.IsEnabled);
        // The stroke is one step.
        r.Press("Undo");
        Assert.Equal(K.DeepSea, r.KindAt(0, 500));
        Assert.False(r.P.UndoButton.IsEnabled);
        Assert.True(r.P.RedoButton.IsEnabled);
        r.Press("Redo");
        Assert.Equal(K.Meadows, r.KindAt(0, 500));
        Assert.False(r.P.RedoButton.IsEnabled);
        // Nothing left to make again, then nothing left to undo: the drawing stays.
        r.P.Redo();
        Assert.Equal(K.Meadows, r.KindAt(0, 500));
        r.P.Undo();
        r.P.Undo();
        Assert.Equal(K.DeepSea, r.KindAt(0, 500));
    }

    [AvaloniaFact]
    public void AStrokeOfTheKindAlreadyThereKeepsNoUndoStep()
    {
        using var r = new DrawWorldRun();
        r.Press("Deep sea");
        r.Drag((0, 0), (1000, 0));
        Assert.False(r.P.UndoButton.IsEnabled);
        Assert.False(r.P.Unsaved);
    }

    [AvaloniaFact]
    public void UndoKeepsTheLastThirtySteps()
    {
        using var r = new DrawWorldRun();
        for (int i = 0; i < 31; i++)
        {
            r.ClickMap(-7000 + i * 450, 0);
        }
        for (int i = 0; i < 40; i++)
        {
            r.P.Undo();
        }
        // The first of 31 is past what Undo keeps; the second is taken back.
        Assert.Equal(K.Meadows, r.KindAt(-7000, 0));
        Assert.Equal(K.DeepSea, r.KindAt(-7000 + 2 * 450, 0));
        Assert.False(r.P.UndoButton.IsEnabled);
    }

    [AvaloniaFact]
    public void TheFillPaintsTheWholeAreaClickedAndTheLegendShowsItsShare()
    {
        using var r = new DrawWorldRun();
        r.Press("Fill");
        r.Press("Swamp");
        // Choosing a kind leaves the fill chosen.
        Assert.Equal((T.Fill, K.Swamp), (r.P.Canvas.Using, r.P.Canvas.Paint));
        r.ClickMap(3000, 3000);
        Assert.Equal((K.Swamp, K.Swamp, K.Swamp), (r.KindAt(-9000, 9000), r.KindAt(0, 0), r.KindAt(9000, -9000)));
        Assert.Contains("100%", Texts(r.ButtonOf("Swamp")));
        Assert.DoesNotContain("%", Texts(r.ButtonOf("Deep sea")));
        // Clicked again: it is all Swamp already, and no step is kept.
        r.ClickMap(3000, 3000);
        r.P.Undo();
        Assert.Equal(K.DeepSea, r.KindAt(3000, 3000));
        Assert.False(r.P.UndoButton.IsEnabled);
    }

    [AvaloniaFact]
    public void ASpeckOfAKindShowsAsLessThanATenthOfAPercent()
    {
        using var r = new DrawWorldRun();
        r.P.Canvas.BrushMetres = 1;
        r.Press("Lake");
        r.ClickMap(1000, 1000);
        Assert.Contains("<0.1%", Texts(r.ButtonOf("Lake")));
    }

    [AvaloniaFact]
    public void TheSizeSliderGoesFromTenMetresToThreeKilometres()
    {
        using var r = new DrawWorldRun();
        var size = Assert.Single(r.P.ToolsCard.GetLogicalDescendants().OfType<Slider>());
        Assert.Contains("400 m", Texts(r.P.ToolsCard));
        size.Value = 2;
        Assert.Equal(100, r.P.Canvas.BrushMetres, 2);
        Assert.Contains("100 m", Texts(r.P.ToolsCard));
        // Never under half a cell nor over 3 km, whatever is asked.
        r.P.Canvas.BrushMetres = 0;
        Assert.Equal(MasterMap.CellMetres / 2, r.P.Canvas.BrushMetres);
        r.P.Canvas.BrushMetres = 9000;
        Assert.Equal(3000, r.P.Canvas.BrushMetres);
    }

    [AvaloniaFact]
    public void TheStartPointGoesWhereClickedAsOneStep()
    {
        using var r = new DrawWorldRun();
        r.Map.StartsDrawn = 3;
        r.Press("Start point");
        r.ClickMap(1500, -2500);
        DrawWorldRun.AssertCell(1500, -2500, r.Map.Start);
        // The player's start: the picture's others are gone.
        Assert.Equal(0, r.Map.StartsDrawn);
        // Put where it is already: no step.
        r.ClickMap(1500, -2500);
        r.P.Undo();
        Assert.Null(r.Map.Start);
        Assert.False(r.P.UndoButton.IsEnabled);
        // A kind chosen goes back to the brush.
        r.Press("Plains");
        Assert.Equal((T.Brush, K.Plains), (r.P.Canvas.Using, r.P.Canvas.Paint));
    }

    [AvaloniaFact]
    public void AMarkerIsPutMovedAndRemoved()
    {
        using var r = new DrawWorldRun();
        r.Map.MarkedTwice.Add(MasterMap.Marker.Haldor);
        r.Press("Haldor");
        Assert.Equal((T.Marker, MasterMap.Marker.Haldor), (r.P.Canvas.Using, r.P.Canvas.Marking));
        r.ClickMap(2000, 2000);
        r.ClickMap(-3000, 1000);
        DrawWorldRun.AssertCell(-3000, 1000, Assert.Single(r.Map.Marked).Value);
        Assert.Empty(r.Map.MarkedTwice);
        r.Press("Remove marker");
        Assert.Empty(r.Map.Marked);
        // Not on the map any more: removing it again changes nothing.
        r.P.Undo();
        r.P.Redo();
        r.Press("Remove marker");
        Assert.Empty(r.Map.Marked);
        r.P.Undo();
        Assert.Equal(MasterMap.Marker.Haldor, Assert.Single(r.Map.Marked).Key);
    }

    [AvaloniaFact]
    public void TheRightButtonMovesTheMapAndADoubleClickShowsAllOfIt()
    {
        using var r = new DrawWorldRun();
        var c = r.P.Canvas;
        float all = c.MetersPerPixel;
        Assert.Equal(2 * MasterMap.Half / Math.Min(c.Bounds.Width, c.Bounds.Height), all, 3);
        var at = r.At(0, 0);
        r.W.MouseDown(at, MouseButton.Right);
        r.W.MouseMove(at + new Vector(40, 20));
        r.W.MouseUp(at + new Vector(40, 20), MouseButton.Right);
        Assert.Equal(-40 * all, c.CenterX, 1);
        Assert.Equal(20 * all, c.CenterZ, 1);
        // Released: the mouse no longer moves it, and nothing was painted.
        r.W.MouseMove(at);
        Assert.Equal(-40 * all, c.CenterX, 1);
        Assert.Equal(K.DeepSea, r.KindAt(0, 0));
        Assert.False(r.P.UndoButton.IsEnabled);
        // Away from the last click, so that the two are a double click of their own.
        var p = at + new Vector(-150, -150);
        for (int i = 0; i < 2; i++)
        {
            r.W.MouseDown(p, MouseButton.Right);
            r.W.MouseUp(p, MouseButton.Right);
        }
        Assert.Equal((0f, 0f), (c.CenterX, c.CenterZ));
    }

    [AvaloniaFact]
    public void TheWheelAndTheButtonsZoomAndThePointerIsRead()
    {
        using var r = new DrawWorldRun();
        var c = r.P.Canvas;
        float all = c.MetersPerPixel;
        // The wheel up: closer, the ground under the pointer staying there.
        var at = r.At(3000, 2000);
        r.W.MouseMove(at);
        Assert.Matches(@"^-?\d+, -?\d+$", r.P.Readout.Text);
        r.W.MouseWheel(at, new Vector(0, 1));
        Assert.Equal(all / 1.25f, c.MetersPerPixel, 3);
        var (x, z) = c.WorldAt(r.W.TranslatePoint(at, c)!.Value);
        Assert.Equal(3000, x, 0);
        Assert.Equal(2000, z, 0);
        r.Press("+");
        Assert.Equal(all / 1.25f / 1.6f, c.MetersPerPixel, 3);
        r.Press("−");
        Assert.Equal(all / 1.25f, c.MetersPerPixel, 3);
        // Far out: held at a little more than the whole world.
        for (int i = 0; i < 9; i++)
        {
            r.Press("−");
        }
        Assert.Equal(all * 1.25f, c.MetersPerPixel, 2);
        // Close up: held at half a metre a pixel.
        c.Zoom(1e-9);
        Settle();
        Assert.Equal(0.5f, c.MetersPerPixel);
        r.Press("⤢");
        Assert.Equal((0f, 0f, all), (c.CenterX, c.CenterZ, c.MetersPerPixel));
        // All in view: a smaller window keeps it so.
        r.W.Height = 700;
        Settle();
        Assert.Equal(2 * MasterMap.Half / Math.Min(c.Bounds.Width, c.Bounds.Height), c.MetersPerPixel, 3);
        Assert.True(c.MetersPerPixel > all);
        // The pointer gone from the map: what it last read stays.
        string? read = r.P.Readout.Text;
        r.W.MouseMove(new Point(2, 2));
        Assert.Equal(read, r.P.Readout.Text);
    }

    [AvaloniaFact]
    public void NewStartsAgainOnABlankSeaAndUndoBringsTheDrawingBack()
    {
        using var r = new DrawWorldRun();
        r.ClickMap(0, 0);
        r.Press("New");
        Assert.Equal(K.DeepSea, r.KindAt(0, 0));
        Assert.False(r.P.Unsaved);
        r.Press("Undo");
        Assert.Equal(K.Meadows, r.KindAt(0, 0));
        Assert.True(r.P.Unsaved);
    }
}
