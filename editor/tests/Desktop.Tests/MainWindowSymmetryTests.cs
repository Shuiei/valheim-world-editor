using System.Numerics;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using TerrainEditor.Editing;
using TerrainEditor.Save;
using Xunit;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// The window's side of symmetry: the building bar's list and buttons, the keys and the wheel while the axis follows the
/// pointer, the click that puts it down, a piece taken away with its mirror, and the axis kept in the world's areas.
/// </summary>
[Collection("World files")]
public class MainWindowSymmetryTests
{
    /// <summary>Two walls across the area's middle from each other.</summary>
    private static WorldScene.Thing[] TwoWalls =>
        [new(1, StableHash.Of("woodwall"), new Vector3(40, 31, 40), Vector3.Zero, 0, true), new(2, StableHash.Of("woodwall"), new Vector3(24, 31, 40), Vector3.Zero, 0, true)];

    /// <summary>Clicks a button of the bar.</summary>
    private static void Click(Button button) => button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

    [AvaloniaFact]
    public void TheBarChoosesPutsAndTurnsTheAxis()
    {
        var (w, _) = TestWindows.EditingFlat();
        var bar = w.BuildingBar;
        var symmetry = w.View.Symmetry;
        w.Tools.ChooseBuild();
        Assert.Equal((0, false, false), (bar.SymmetryBox.SelectedIndex, bar.AxisButton.IsVisible, bar.AxisTurn.IsVisible));
        Assert.Equal(Enum.GetValues<SymmetryKind>().Length, bar.SymmetryBox.ItemCount);

        bar.SymmetryBox.SelectedIndex = (int)SymmetryKind.TwoAxes;
        Assert.Equal(SymmetryKind.TwoAxes, symmetry.Now.Kind);
        Assert.True(bar.AxisButton.IsVisible && bar.AxisTurn.IsVisible);
        Assert.Contains("on", bar.AxisButton.Classes);
        Assert.StartsWith("Click where the axis goes", w.MessageText.Text);
        Click(bar.AxisButton);
        Assert.False(symmetry.Placing);
        Assert.DoesNotContain("on", bar.AxisButton.Classes);
        Click(bar.AxisTurn);
        Assert.Equal(45, symmetry.Now.Turn);

        // Round a point there is nothing to turn.
        bar.SymmetryBox.SelectedIndex = (int)SymmetryKind.Around8;
        Assert.Equal(8, symmetry.Now.Times);
        Assert.True(bar.AxisButton.IsVisible);
        Assert.False(bar.AxisTurn.IsVisible);
        // The axis goes by the bar's grid.
        bar.GridBox.SelectedIndex = 2;
        Assert.Equal(1, symmetry.GridStep);
        bar.SymmetryBox.SelectedIndex = 0;
        Assert.False(symmetry.Now.On);
        Assert.Equal("Symmetry is off.", w.MessageText.Text);
    }

    [AvaloniaFact]
    public void BuildAndSelectHaveSymmetryPasteHasNot()
    {
        var (w, _) = TestWindows.EditingFlat();
        var bar = w.BuildingBar;
        var part = (Control)bar.SymmetryBox.Parent!;
        w.Tools.ChooseBuild();
        Assert.True(part.IsVisible);
        Assert.True(w.View.UsesSymmetry);
        w.Tools.ChooseSelect();
        Assert.True(part.IsVisible);
        Assert.True(w.View.UsesSymmetry);
        bar.Show(BuildingBar.Uses.Paste, builder: true);
        Assert.False(part.IsVisible);
        w.Tools.Choose(BrushTool.Raise);
        Assert.False(w.View.UsesSymmetry);
    }

    [AvaloniaFact]
    public void TheKeysTurnTheAxisWhileItFollowsThePointer()
    {
        var (w, _) = TestWindows.EditingFlat();
        var symmetry = w.View.Symmetry;
        w.Tools.ChooseSelect();
        w.BuildingBar.TurnBox.SelectedIndex = 2;
        symmetry.Choose(SymmetryKind.OneAxis);
        void Press(Key key, PhysicalKey physical, RawInputModifiers mods = RawInputModifiers.None) => w.KeyPress(key, mods, physical, null);
        Press(Key.OemPeriod, PhysicalKey.Period);
        Assert.Equal(22.5f, symmetry.Now.Turn);
        Press(Key.OemComma, PhysicalKey.Comma, RawInputModifiers.Shift);
        Assert.Equal(21.5f, symmetry.Now.Turn);
        Press(Key.R, PhysicalKey.R);
        Assert.Equal(111.5f, symmetry.Now.Turn);
        Assert.True(w.AltWheel(Key.OemComma, false));
        Assert.Equal(89, symmetry.Now.Turn);
        // Esc is the axis's, not the tool's: Select stays.
        Press(Key.Escape, PhysicalKey.Escape);
        Assert.False(symmetry.Now.On);
        Assert.True(w.Tools.SelectMode);
        // Put down, the keys are the tool's again.
        symmetry.Choose(SymmetryKind.OneAxis);
        symmetry.Put();
        Press(Key.OemPeriod, PhysicalKey.Period);
        Assert.Equal(0, symmetry.Now.Turn);
    }

    [AvaloniaFact]
    public void AClickPutsTheAxisDownAndIsNotTheTools()
    {
        var b = new BareGlView(TestScenes.Flat(2, TwoWalls));
        b.V.SetBoxes([(0, new Vector3(7, 30, -8.15f), new Vector3(9, 32, -7.85f))]);
        b.V.Mode = ToolMode.Select;
        b.V.Symmetry.Choose(SymmetryKind.OneAxis);
        var at = b.At(5, 30, -3);
        b.W.MouseMove(at, RawInputModifiers.None);
        Assert.Equal(new Vector3(37, 30, 35), b.V.Symmetry.Now.Centre);
        // On a wall: the axis goes to it, and the wall is not selected.
        b.Click(b.At(8, 32, -8));
        Assert.False(b.V.Symmetry.Placing);
        Assert.InRange(b.V.Symmetry.Now.Centre.X, 38.9f, 41.1f);
        Assert.Empty(b.V.Selected);
        // The next click is the tool's.
        b.Click(b.At(8, 32, -8));
        Assert.Equal([0], b.V.Selected);
    }

    [AvaloniaFact]
    public void APieceIsTakenAwayWithItsMirror()
    {
        var (w, s) = TestWindows.EditingFlat(TwoWalls);
        w.Tools.ChooseBuild();
        w.View.Symmetry.Choose(SymmetryKind.OneAxis);
        w.View.Symmetry.Put();
        w.RemoveClicked(0);
        Assert.All(s.Scene.Things, t => Assert.True(t.Gone));
        Assert.Equal("Took away Wood Wall. Ctrl+Z brings it back. Also 1 mirror piece(s).", w.MessageText.Text);
        s.Undo();
        Assert.All(s.Scene.Things, t => Assert.False(t.Gone));
    }

    [AvaloniaFact]
    public async Task TheAxisStaysInTheWorldsAreasThatHoldIt()
    {
        using var r = new WorldWindowRun();
        await r.Open();
        var symmetry = r.W.View.Symmetry;
        symmetry.Choose(SymmetryKind.OneAxis);
        symmetry.Put();
        var now = symmetry.Now;
        await r.W.EditArea(0, 0, 2);
        Assert.Equal(now, symmetry.Now);
        await r.W.EditArea(4, 0, 1);
        Assert.False(symmetry.Now.On);
    }
}
