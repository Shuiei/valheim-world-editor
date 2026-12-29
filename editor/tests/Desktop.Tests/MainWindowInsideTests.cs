using System.Numerics;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using TerrainEditor.App;
using TerrainEditor.Editing;
using TerrainEditor.Save;
using WorldEditor.Tests;
using Xunit;

using static TerrainEditor.Desktop.Tests.SharedButtons;
using static TerrainEditor.Desktop.Tests.TestWindows;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// Looking inside a dungeon in the window: going up to its rooms with the roofs cut, inspecting it, going to what is in
/// it, walking with the roofs shown, and leaving it with the View panel as it was; from an entrance clicked in the 3D
/// view and from the map.
/// </summary>
[Collection("World files")]
public class MainWindowInsideTests
{
    /// <summary>A window on the made crypt, with its stand-in models.</summary>
    private static (MainWindow W, EditSession S, Vector3 At) Open()
    {
        var (s, at) = MadeCrypt.Flat();
        var w = TestWindows.Editing(s);
        w.View.Show(s.Scene, MadeCrypt.Models());
        Dispatcher.UIThread.RunJobs();
        return (w, s, at);
    }

    /// <summary>The kinds switched on in the View panel.</summary>
    private static List<ObjectKind> Shown(MainWindow w) => [.. w.KindBoxes.Where(b => b.Value.IsChecked == true).Select(b => b.Key)];

    [AvaloniaFact]
    public async Task GoingToADungeonCutsItsRoofsAndLeavingPutsTheViewBack()
    {
        var (w, _, at) = Open();
        // Off by default: switched on and off again, the user's choice is remembered.
        w.KindBoxes[ObjectKind.Pickables].IsChecked = true;
        w.KindBoxes[ObjectKind.Pickables].IsChecked = false;
        w.KindBoxes[ObjectKind.SpawnPoints].IsChecked = false;
        var before = Shown(w);
        await w.LookInside(at, inspect: false);
        // Over the level a player arrives on, cut 2 m over its floor.
        Assert.Equal(at.Y + 4996, w.View.Camera.Target.Y, 0.01f);
        Assert.Equal(at.Y + 4998, w.View.CutY!.Value, 0.01f);
        Assert.False(w.DungeonInfo.Card.IsVisible);
        // What is in it is shown, but not what makes creatures; and none of it is remembered.
        Assert.Contains(ObjectKind.Pickables, Shown(w));
        Assert.DoesNotContain(ObjectKind.SpawnPoints, Shown(w));
        Assert.False(w.Prefs.Get($"view.show.{ObjectKind.Pickables}", true));
        await w.LookInside(at, inspect: true);
        Click(w.DungeonInfo.Back);
        Assert.True(w.View.Camera.Target.Y < 100);
        Assert.Null(w.View.CutY);
        // The entrance is one of the ruins: shown while one looks at it.
        Assert.Equal(before.Append(ObjectKind.Ruins).Distinct().Order(), Shown(w).Order());
    }

    [AvaloniaFact]
    public async Task ThePanelTakesTheViewToALevelAndToAThing()
    {
        var (w, s, at) = Open();
        await w.LookInside(at, inspect: true);
        var panel = w.DungeonInfo;
        Assert.True(panel.Card.IsVisible);
        Assert.False(w.ViewPanelCard.IsVisible);
        // Inspecting moves nothing.
        Assert.True(w.View.Camera.Target.Y < 100);
        Click(panel.Go);
        Assert.Equal(at.Y + 4996, w.View.Camera.Target.Y, 0.01f);
        Click((Button)panel.Levels.Children[1]);
        Assert.Equal(at.Y + 5008, w.View.Camera.Target.Y, 0.01f);
        Assert.Equal(at.Y + 5010, w.View.CutY!.Value, 0.01f);
        // The filled chest's line: the view on it, and it is selected.
        Click(panel.Lists.Children.OfType<Button>().First());
        int chest = s.Scene.Things.FindIndex(t => t.Position == at + MadeCrypt.Chest);
        Assert.Equal((at + MadeCrypt.Chest).Y, w.View.Camera.Target.Y, 0.01f);
        Assert.Equal([chest], w.View.Selected);
        Assert.True(w.View.CutY > at.Y + MadeCrypt.Chest.Y);
        // Taken away meanwhile: nothing to go to.
        var site = panel.Site!;
        Click(panel.Go);
        var target = w.View.Camera.Target;
        s.Scene.Things[chest] = s.Scene.Things[chest] with { Gone = true };
        Click(panel.Lists.Children.OfType<Button>().First());
        Assert.Equal(target, w.View.Camera.Target);
        Assert.Same(site, panel.Site);
    }

    [AvaloniaFact]
    public async Task WalkingShowsTheRoofsAndTheCutComesBackAfter()
    {
        var (w, _, at) = Open();
        await w.LookInside(at, inspect: false);
        w.View.CycleEye();
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(GlView.EyeMode.Walk, w.View.Eye);
        Assert.False(w.ViewCut.On);
        w.View.StopWalking();
        Dispatcher.UIThread.RunJobs();
        Assert.True(w.ViewCut.On);
        Assert.Equal(at.Y + 4998, w.View.CutY!.Value, 0.01f);
        // With no cut on, walking leaves it off.
        w.ViewCut.Off();
        w.View.CycleEye();
        Dispatcher.UIThread.RunJobs();
        w.View.StopWalking();
        Dispatcher.UIThread.RunJobs();
        Assert.False(w.ViewCut.On);
    }

    [AvaloniaFact]
    public async Task WhereThereIsNothingToLookIntoItSaysWhy()
    {
        var s = TestScenes.Flat();
        s.Commit("Entrance", null, [], [MadeCrypt.Location("Crypt2", new(0, 30, 0))]);
        var w = TestWindows.Editing(s);
        var target = w.View.Camera.Target;
        await w.LookInside(new(64, 30, 64), inspect: true);
        Assert.Equal("There is no dungeon here.", w.StatusMessage);
        Assert.False(w.DungeonInfo.Card.IsVisible);
        await w.LookInside(new(0, 30, 0), inspect: false);
        Assert.StartsWith("The game has not laid this dungeon out yet", w.StatusMessage);
        Assert.Equal(target, w.View.Camera.Target);
        // Inspected, the panel says it.
        await w.LookInside(new(0, 30, 0), inspect: true);
        Assert.True(w.DungeonInfo.Card.IsVisible);
        Assert.StartsWith("The game has not laid this dungeon out yet", w.DungeonInfo.Summary.Text);
        // Without an area there is nothing to read.
        var none = new MainWindow(load: false);
        await none.LookInside(Vector3.Zero, inspect: true);
        Assert.Null(none.DungeonInfo.Site);
    }

    [AvaloniaFact]
    public async Task ADungeonThatCannotBeReadIsSaid()
    {
        var s = TestScenes.Flat();
        var at = new Vector3(0, 30, 0);
        var w = TestWindows.Editing(s);
        // What opening the area asked for is done first: it reads the objects too.
        Dispatcher.UIThread.RunJobs();
        // A location whose data is cut short.
        s.Edits.AddObjects([new NewObject(-900, WorldSave.LocationProxyPrefab, at, Vector3.Zero, 0, null, false, [1, 2, 3])]);
        await w.LookInside(at, inspect: true);
        Assert.StartsWith("The dungeon could not be read:", w.StatusMessage);
        Assert.False(w.DungeonInfo.Card.IsVisible);
    }

    [AvaloniaFact]
    public async Task ThePanelFollowsEditsAndGoesWithTheDungeon()
    {
        var (w, s, at) = Open();
        await w.LookInside(at, inspect: true);
        Assert.Equal(2, w.DungeonInfo.Site!.Found.Count(f => f.Group == DungeonContents.Group.Chest));
        s.Delete([w.DungeonInfo.Site.Found.First(f => f.Items != null).Index]);
        await Until(() => w.DungeonInfo.Site!.Found.Count(f => f.Group == DungeonContents.Group.Chest) == 1);
        Assert.True(s.Undo());
        // The step that made it, undone: there is none any more.
        Assert.True(s.Undo());
        await Until(() => w.DungeonInfo.Site == null);
        Assert.False(w.DungeonInfo.Card.IsVisible);
        Assert.Equal("There is no dungeon here.", w.StatusMessage);
    }

    [AvaloniaFact]
    public async Task AnotherAreaLeavesTheDungeon()
    {
        var (w, _, at) = Open();
        w.KindBoxes[ObjectKind.Pickables].IsChecked = false;
        await w.LookInside(at, inspect: true);
        Click(w.DungeonInfo.Go);
        Assert.True(w.KindBoxes[ObjectKind.Pickables].IsChecked);
        var other = TestScenes.Flat();
        w.View.Show(other.Scene, null);
        w.Edit(other);
        Assert.Null(w.DungeonInfo.Site);
        Assert.False(w.DungeonInfo.Card.IsVisible);
        Assert.False(w.KindBoxes[ObjectKind.Pickables].IsChecked);
    }

    [AvaloniaFact]
    public async Task ClosingThePanelBringsTheOneBeforeBack()
    {
        var (w, _, at) = Open();
        w.ShowRight(w.HelpCard);
        await w.LookInside(at, inspect: true);
        Assert.False(w.HelpCard.IsVisible);
        w.UpdateLayout();
        Click(CloseOf(w.DungeonInfo));
        Assert.True(w.HelpCard.IsVisible);
        Assert.False(w.DungeonInfo.Card.IsVisible);
    }

    /// <summary>The panel's close button.</summary>
    private static Button CloseOf(DungeonInfoPanel panel) =>
        Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(panel.Card).OfType<Button>().First(b => b.HorizontalAlignment == Avalonia.Layout.HorizontalAlignment.Right);

    [AvaloniaFact]
    public async Task TheMapOpensTheAreaAndTheDungeonOfTheZonePicked()
    {
        using var r = new MapPageRun();
        await r.Open();
        var world = r.W.World!.World;
        var at = new Vector3(0, 60, 0);
        // Its entrance, and its place in the save's list.
        r.W.World.Edits.AddObjects([new NewObject(-900, WorldSave.LocationProxyPrefab, at, Vector3.Zero, 0, null, false, MadeObjects.Location(at, MadeCrypt.Entrance))]);
        world.Locations.Add((at, MadeCrypt.Entrance));
        r.M.RuinsBox.IsChecked = false;
        r.M.Pick(0, 0);
        // Not given away: the same words for every zone.
        Assert.StartsWith("Switch on Show ruins", r.M.DungeonText.Text);
        Assert.False(r.M.DungeonInspect.IsEffectivelyVisible);
        r.M.RuinsBox.IsChecked = true;
        Assert.Equal("Dungeon here: Burial Chambers", r.M.DungeonText.Text);
        Assert.True(r.M.DungeonInspect.IsEffectivelyVisible);
        Click(r.M.DungeonInspect);
        await Until(() => r.W.DungeonInfo.Card.IsVisible);
        Assert.Equal(at, r.W.DungeonInfo.Site!.Entrance);
        Assert.True(r.W.View.Camera.Target.Y < 3000);
        Assert.True(r.W.KindBoxes[ObjectKind.Ruins].IsChecked);
        // The entrance clicked in the 3D view offers the same.
        r.W.DungeonInfo.Clear();
        r.W.EntranceCard.Show(DungeonEntrances.NameBehind(MadeCrypt.Entrance), at, new(10, 10), new(800, 600));
        Click(r.W.EntranceCard.Inspect);
        await Until(() => r.W.DungeonInfo.Card.IsVisible);
        // Asked for while another area is opened by then: nothing.
        r.W.DungeonInfo.Clear();
        await r.W.LookInsideFromMap(0, 0, 1, new Vector3(640, 60, 640), inspect: true);
        Assert.Null(r.W.DungeonInfo.Site);
    }

    [AvaloniaFact]
    public async Task TheMapSaysWhenADungeonIsNotMadeYetAndNothingWhereThereIsNone()
    {
        using var r = new MapPageRun();
        await r.Open();
        var world = r.W.World!.World;
        r.M.RuinsBox.IsChecked = true;
        r.M.Pick(500, 500);
        Assert.False(r.M.DungeonText.IsVisible);
        world.Zones!.Locations.Add((MadeCrypt.Entrance, new Vector3(500 * 64, 40, 500 * 64), false));
        r.M.Pick(500, 500);
        Assert.StartsWith("Dungeon here: Burial Chambers\nThe game has not laid this dungeon out yet", r.M.DungeonText.Text);
        Assert.False(r.M.DungeonGo.IsEffectivelyVisible);
        // Asked for all the same (no entrance is known): nothing.
        bool asked = false;
        r.M.DungeonRequested += (_, _, _, _, _) => asked = true;
        Click(r.M.DungeonGo);
        Assert.False(asked);
    }
}
