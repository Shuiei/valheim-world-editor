using System.Numerics;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using TerrainEditor.App;
using TerrainEditor.Editing;
using TerrainEditor.Save;
using WorldEditor.Tests;
using Xunit;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// The map's object density: the zones coloured, the legend, the heaviest zones and the picked one, the choice of what is
/// counted, and a count that is stopped, fails or is overtaken.
/// </summary>
[Collection("World files")]
public class MapPageDensityTests
{
    /// <summary>The map on its own copy of the test world, with boars and a torch added: two zones of them, one far heavier.</summary>
    private static async Task<MapPageRun> Open()
    {
        var r = new MapPageRun();
        await r.Open();
        int id = -1;
        NewObject At(string prefab, int x, int z) => new(id--, StableHash.Of(prefab), new Vector3(x * 64, 30, z * 64), Vector3.Zero, 0f,
            Data: [new ObjectField("longs", ObjectField.CreatorKey, "0")]);
        r.W.World!.Edits.AddObjects([.. Enumerable.Range(0, 60).Select(_ => At("Boar", 20, 20)), At("Boar", 22, 20), At("bonfire", 22, 20)]);
        return r;
    }

    /// <summary>Switches the density on and waits for its counts.</summary>
    private static async Task On(MapPage m)
    {
        m.DensityBox.IsChecked = true;
        await TestWindows.Until(() => m.Map.Density.Count > 0);
    }

    [AvaloniaFact]
    public async Task TheSwitchColoursTheZonesAndOffTakesThemAway()
    {
        using var r = await Open();
        Assert.Empty(r.M.Map.Density);
        await On(r.M);
        var counts = ZoneDensity.Read(r.W.World!.World, r.W.World.Edits, null, TestContext.Current.CancellationToken).Count(DensityGroup.Everything);
        Assert.Equal(counts.Zones.Count, r.M.Map.Density.Count);
        Assert.StartsWith($"{counts.Total:N0} objects in {counts.Zones.Count:N0} zones. Counted at ", r.M.DensityInfo.Text);
        Assert.EndsWith("The changes not saved yet are counted.", r.M.DensityInfo.Text);
        Assert.NotEmpty(r.M.DensityLegend.Children);
        Assert.False(r.M.DensityStopButton.IsVisible);
        r.M.DensityBox.IsChecked = false;
        Assert.Empty(r.M.Map.Density);
        Assert.Empty(r.M.DensityLegend.Children);
        Assert.Equal("", r.M.DensityInfo.Text);
    }

    [AvaloniaFact]
    public async Task WhatIsCountedIsChosenWithoutReadingAgain()
    {
        using var r = await Open();
        var m = r.M;
        await On(m);
        m.ReadDensity = (_, _, _, _) => throw new InvalidOperationException("read again");
        m.DensityWhat.SelectedIndex = 2;
        Assert.Equal([(20, 20), (22, 20)], m.Map.Density.Select(d => (d.X, d.Z)).Order());
        // The heaviest zone has the brightest colour.
        Assert.Equal(MapView.DensityColor(6, 7), m.Map.Density.Single(d => d.X == 20).Color);
        m.DensityWhat.SelectedIndex = 4;
        Assert.Equal((22, 20), m.Map.Density.Select(d => (d.X, d.Z)).Single());
        m.DensityWhat.SelectedIndex = 1;
        Assert.Empty(m.Map.Density);
        Assert.StartsWith("No zone holds any. Counted at ", m.DensityInfo.Text);
        m.DensityWhat.SelectedIndex = 0;
        string without = m.DensityInfo.Text!;
        m.DensityOwnBox.IsChecked = true;
        Assert.NotEqual(without, m.DensityInfo.Text);
    }

    [AvaloniaFact]
    public async Task AZonePickedInTheListIsShownWithItsNeighbours()
    {
        using var r = await Open();
        var m = r.M;
        await On(m);
        m.DensityWhat.SelectedIndex = 2;
        Assert.Equal("Click a zone to see what it holds.", m.DensitySpot.Text);
        Assert.Equal("20, 20   60   (with the zones around it 61)", m.DensityList.ItemsSource!.Cast<string>().First());
        m.DensityList.SelectedIndex = 0;
        Assert.Equal((20, 20), m.Spot);
        Assert.Equal(new Vector2(1280, 1280), new Vector2(m.Map.Center.X, m.Map.Center.Y));
        Assert.StartsWith("Zone 20, 20: 60 objects\n60 Boar\n61 with the zones around it (5 × 5, 25 zones)", m.DensitySpot.Text);
        // A zone with none, then places that are not in the list.
        m.Pick(40, 40);
        Assert.EndsWith("unless its simulation distance is set otherwise.", m.DensitySpot.Text);
        Assert.Contains("\n0 with the zones around it", m.DensitySpot.Text, StringComparison.Ordinal);
        m.GoToHeavy(-1);
        m.GoToHeavy(99);
        Assert.Equal((40, 40), m.Spot);
    }

    [AvaloniaFact]
    public async Task OnlyTheMostCommonKindsAreNamed()
    {
        using var r = await Open();
        string[] kinds = ["Beech1", "Birch1", "Oak1", "FirTree", "Rock_3", "Rock_4", "Bush01", "Neck", "Deer", "Greydwarf"];
        int id = -1000;
        r.W.World!.Edits.AddObjects([.. kinds.Select(k => new NewObject(id--, StableHash.Of(k), new Vector3(40 * 64, 30, 40 * 64), Vector3.Zero, 0f))]);
        await On(r.M);
        r.M.Pick(40, 40);
        Assert.Contains("+2 more", r.M.DensitySpot.Text, StringComparison.Ordinal);
    }

    [AvaloniaFact]
    public async Task TheCursorLineSaysHowManyTheZoneHolds()
    {
        using var r = await Open();
        Assert.Equal("", PrivateInvoke.Call<string>(typeof(MapPage), "DensityAt", r.M, 20, 20));
        await On(r.M);
        Assert.Equal(" · 60 objects", PrivateInvoke.Call<string>(typeof(MapPage), "DensityAt", r.M, 20, 20));
    }

    /// <summary>
    /// The map draws the forest of a zone nobody has been to: without a colour, it is told from an empty zone by what the
    /// picked zone and the cursor line say.
    /// </summary>
    [AvaloniaFact]
    public async Task AZoneNotGeneratedYetIsToldFromAnEmptyOne()
    {
        using var r = await Open();
        var generated = r.W.World!.World.Zones!.Generated;
        generated.Remove((50, 50));
        generated.Remove((22, 20));
        generated.Add((51, 50));
        await On(r.M);
        string Cursor(int x, int z) => PrivateInvoke.Call<string>(typeof(MapPage), "DensityAt", r.M, x, z);
        r.M.Pick(50, 50);
        Assert.StartsWith("Zone 50, 50: not generated yet,", r.M.DensitySpot.Text);
        Assert.Equal(" · not generated yet", Cursor(50, 50));
        r.M.Pick(51, 50);
        Assert.StartsWith("Zone 51, 50: 0 objects\n0 with the zones around it", r.M.DensitySpot.Text);
        Assert.Equal(" · 0 objects", Cursor(51, 50));
        // What was put there in the editor is counted all the same.
        Assert.Equal(" · 2 objects", Cursor(22, 20));
    }

    /// <summary>A count held until it is let go, or stopped.</summary>
    private static TaskCompletionSource<ZoneDensity> Held(MapPage m)
    {
        var held = new TaskCompletionSource<ZoneDensity>();
        m.ReadDensity = (_, _, progress, stop) =>
        {
            progress(0.42);
            stop.Register(() => held.TrySetCanceled(stop));
            return held.Task;
        };
        return held;
    }

    [AvaloniaFact]
    public async Task ACountSaysHowFarItIsAndCanBeStopped()
    {
        using var r = await Open();
        var m = r.M;
        var held = Held(m);
        m.DensityBox.IsChecked = true;
        Dispatcher.UIThread.RunJobs();
        Assert.Equal("Counting the objects of every zone… 42 %", m.DensityInfo.Text);
        Assert.True(m.DensityStopButton.IsVisible);
        m.DensityStopButton.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Avalonia.Controls.Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();
        Assert.True(held.Task.IsCanceled);
        Assert.False(m.DensityStopButton.IsVisible);
        Assert.StartsWith("The count was stopped.", m.DensityInfo.Text);
        Assert.Empty(m.Map.Density);
    }

    [AvaloniaFact]
    public async Task ACountThatFailsSaysWhyAndCanBeMadeAgain()
    {
        using var r = await Open();
        var m = r.M;
        var real = m.ReadDensity;
        m.ReadDensity = (_, _, _, _) => Task.FromException<ZoneDensity>(new IOException("the disk is gone"));
        m.DensityBox.IsChecked = true;
        await TestWindows.Until(() => m.DensityInfo.Text == "The objects could not be counted: the disk is gone");
        Assert.False(m.DensityStopButton.IsVisible);
        m.ReadDensity = real;
        m.DensityAgainButton.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Avalonia.Controls.Button.ClickEvent));
        await TestWindows.Until(() => m.Map.Density.Count > 0);
    }

    [AvaloniaFact]
    public async Task ACountOvertakenByANewerOneIsDropped()
    {
        using var r = await Open();
        var m = r.M;
        var real = m.ReadDensity;
        // One that ends all the same, one that fails once stopped.
        foreach (var end in new Action<TaskCompletionSource<ZoneDensity>, ZoneDensity>[] { (t, d) => t.SetResult(d), (t, _) => t.SetException(new IOException("late")) })
        {
            m.DensityBox.IsChecked = false;
            var late = new TaskCompletionSource<ZoneDensity>();
            m.ReadDensity = (_, _, _, _) => late.Task;
            var first = m.DensityBox;
            first.IsChecked = true;
            var old = ZoneDensity.Read(r.W.World!.World, new EditStore(r.W.World.World), null, TestContext.Current.CancellationToken);
            m.ReadDensity = real;
            await m.CountDensity();
            string? shown = m.DensityInfo.Text;
            end(late, old);
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(shown, m.DensityInfo.Text);
            Assert.Contains((20, 20), m.Map.Density.Select(d => (d.X, d.Z)));
        }
    }

    [AvaloniaFact]
    public async Task TheWorldShownAgainIsCountedAgainAndAnotherOneAnew()
    {
        using var r = await Open();
        var m = r.M;
        await On(m);
        m.DensityWhat.SelectedIndex = 2;
        var s = r.W.World!;
        s.Edits.AddObjects([new NewObject(-5000, StableHash.Of("Boar"), new Vector3(30 * 64, 30, 30 * 64), Vector3.Zero, 0f)]);
        m.Show(s);
        await TestWindows.Until(() => m.Map.Density.Any(d => d.X == 30));
        string otherDir = Fixtures.CopyFixture();
        try
        {
            using var other = WorldSession.Open(otherDir);
            m.Show(other);
            // The first world's counts go at once.
            Assert.Empty(m.Map.Density);
            await TestWindows.Until(() => m.DensityInfo.Text!.StartsWith("No zone holds any.", StringComparison.Ordinal));
            // Nothing waits in it.
            Assert.EndsWith($"from save #{other.SaveNumber}.", m.DensityInfo.Text);
            m.DensityWhat.SelectedIndex = 0;
            Assert.NotEmpty(m.Map.Density);
            m.Forget();
            Assert.Empty(m.Map.Density);
            m.Show(s);
        }
        finally
        {
            Directory.Delete(Path.GetDirectoryName(otherDir)!, recursive: true);
        }
    }

    [AvaloniaFact]
    public async Task ALiveWorldsCountsSayWhenTheGameWasRead()
    {
        using var game = new FakeGame();
        var w = new MainWindow(load: false) { Width = 1600, Height = 1000 };
        w.Show();
        await w.OpenWorld(() => WorldSession.OpenLive(new LiveBridge(game.Url, game.Token), FakeGame.Label()), "Connecting…");
        var m = w.MapPage!;
        await On(m);
        Assert.Contains("from the world as read from the game at ", m.DensityInfo.Text, StringComparison.Ordinal);
        Assert.EndsWith("Reload from the game brings in what changed there since.", m.DensityInfo.Text);
        w.World!.Edits.AddObjects([new NewObject(-1, StableHash.Of("Boar"), new Vector3(1280, 30, 1280), Vector3.Zero, 0f)]);
        await m.CountDensity();
        Assert.EndsWith("The changes not applied yet are counted.", m.DensityInfo.Text);
        m.Stop();
    }

    [AvaloniaFact]
    public async Task ThePanelShowsOnlyCatalogueTexts()
    {
        using var pseudo = new PseudoLang();
        using var r = await Open();
        await On(r.M);
        r.M.DensityList.SelectedIndex = 0;
        var world = r.W.World!.World;
        var kinds = ZoneDensity.Read(world, r.W.World.Edits, null, TestContext.Current.CancellationToken).Count(DensityGroup.Everything).Kinds(20, 20);
        Assert.Contains("Boar", r.M.DensitySpot.Text, StringComparison.Ordinal);
        Assert.Empty(PseudoLang.Untranslated(r.M.View, ["Valheim", "World Editor", world.Name, world.SeedName, .. kinds.Select(k => k.Name)]));
    }
}
