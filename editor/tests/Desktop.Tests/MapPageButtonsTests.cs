using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.LogicalTree;
using TerrainEditor.App;
using TerrainEditor.Save;
using ValheimGen;
using WorldEditor.Tests;
using Xunit;
using static TerrainEditor.Desktop.Tests.SharedButtons;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// The map page's buttons and what each asks for, with and without anyone listening; the zones to generate; the
/// players a game tells about badly; and the alt biomes the cursor line gains once they are laid out.
/// </summary>
[Collection("World files")]
public class MapPageButtonsTests
{
    [AvaloniaFact]
    public void EachButtonAsksForItsOwn()
    {
        var m = new MapPage();
        var worlds = m.View.GetLogicalDescendants().OfType<Button>().First(b => b.GetLogicalDescendants().OfType<TextBlock>().Any(t => t.Text == Lang.T("map.label.worlds")));
        Button[] buttons = [worlds, m.SaveButton, m.DiscardButton, m.ReloadButton, m.SettingsButton];
        List<string> asked = [];
        // Nobody listening yet, then each with its own.
        Array.ForEach(buttons, Click);
        m.BackToWorlds += () => asked.Add("worlds");
        m.SaveRequested += () => asked.Add("save");
        m.DiscardRequested += () => asked.Add("discard");
        m.ReloadRequested += () => asked.Add("reload");
        m.SettingsRequested += () => asked.Add("settings");

        Array.ForEach(buttons, Click);

        Assert.Equal(["worlds", "save", "discard", "reload", "settings"], asked);
        m.Dispose();
    }

    [AvaloniaFact]
    public void EditIn3DNeedsAPickedSpot()
    {
        var m = new MapPage();
        List<(int X, int Z, int Size)> asked = [];
        Click(m.EditButton);
        m.Pick(3, -2);
        Click(m.EditButton);
        m.EditRequested += (x, z, size) => asked.Add((x, z, size));
        Click(m.EditButton);

        Assert.Equal([(3, -2, m.Size)], asked);
        m.Dispose();
    }

    [AvaloniaFact]
    public async Task WithoutAWorldNoZoneIsGeneratedAndTheCursorSaysNothing()
    {
        var m = new MapPage();
        List<IReadOnlyList<(int X, int Z)>> asked = [];
        List<string> told = [];
        m.Tell = t => { told.Add(t); return Task.CompletedTask; };
        m.GenerateRequested += asked.Add;

        await m.GenerateMatching();
        await m.UnmarkMatching();
        m.GenerateRadius.Value = 2;

        Assert.Equal("", m.HoverAt(10, 10));
        Assert.Empty(asked);
        Assert.Empty(told);
        Assert.Empty(m.Map.ToGenerate);
        m.Dispose();
    }

    [AvaloniaFact]
    public async Task ZonesFoundForAWorldNoLongerShownAreNotGenerated()
    {
        using var r = new MapPageRun();
        await r.Open();
        string otherDir = Fixtures.CopyFixture();
        try
        {
            var other = WorldSession.Open(otherDir);
            var m = new MapPage();
            List<IReadOnlyList<(int X, int Z)>> asked = [];
            m.GenerateRequested += asked.Add;
            m.Show(r.W.World!);
            m.RMaxBox.Text = "128";
            Task generating = m.GenerateMatching();
            m.Show(other);
            await generating;
            Assert.Empty(asked);
            m.Dispose();
        }
        finally
        {
            Directory.Delete(Path.GetDirectoryName(otherDir)!, recursive: true);
        }
    }

    [AvaloniaFact]
    public async Task ARadiusEmptiedIsTheSpotsOwnZone()
    {
        using var r = new MapPageRun();
        await r.Open();
        var m = new MapPage();
        m.Show(r.W.World!);
        m.Pick(5, -3);
        // Nobody listening: nothing to do.
        m.GenerateSpot();
        m.RMaxBox.Text = "128";
        await m.GenerateMatching();
        IReadOnlyList<(int X, int Z)>? asked = null;
        m.GenerateRequested += z => asked = z;

        m.GenerateRadius.Value = null;
        Assert.Equal([(5, -3)], m.Map.ToGenerate);
        Click(m.GenerateSpotButton);

        Assert.Equal([(5, -3)], asked);
        m.Dispose();
    }

    [AvaloniaFact]
    public void TheHelpBesideTheRadiusTellsHowToGenerate()
    {
        var m = new MapPage();
        var help = ((StackPanel)m.GenerateSpotButton.Parent!).Children.OfType<Button>().Last();

        Click(help);

        var shown = HelpWindow.Current;
        Assert.NotNull(shown);
        Assert.Equal(HelpTopics.Generate, shown.Shown);
        shown.Close();
        m.Dispose();
    }

    [AvaloniaFact]
    public async Task EnterInTheSearchBoxSearches()
    {
        using var r = new MapPageRun();
        await r.Open();
        r.M.SearchBox.Text = "Beech1";
        r.M.SearchBox.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.A });
        Assert.Null(r.M.Hits.ItemsSource);

        r.M.SearchBox.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Enter });

        await TestWindows.Until(() => r.M.Hits.ItemsSource != null);
        Assert.NotEmpty(r.M.Hits.ItemsSource!.Cast<MapPage.HitRow>());
    }

    [AvaloniaTheory]
    [InlineData("null", 0)]
    [InlineData("""[null, {"x":3}, {"name":"Cyd","x":1.5,"z":-2}]""", 1)]
    public async Task PlayersToldAboutBadlyAreLeftOut(string answer, int players)
    {
        using var game = new FakeGame { Players = answer };
        using var world = await WorldSessionRun.OpenLive(game);
        var m = new MapPage();
        m.Show(world);
        m.Stop();
        string said = players == 0 ? Lang.T("map.live.players", 0) : Lang.T("map.live.playersNamed", 1, "Cyd");

        await TestWindows.Until(() => m.LiveText.Text == said);

        Assert.Equal(players == 0 ? [] : [("Cyd", 1.5f, -2f)], m.Map.Players.Select(p => (p.Name, p.X, p.Z)));
        m.Dispose();
    }

    [AvaloniaFact]
    public async Task TheCursorLineGainsTheAltBiomesOnceTheyAreLaidOut()
    {
        string dir = Fixtures.CopyFixture();
        try
        {
            var read = WorldSave.Load(dir);
            // One that every area of every biome has.
            var everywhere = new AltBiomeRule
            {
                Name = "Made-up glade",
                Biome = -1,
                MinDistanceFromCenter = 0f,
                MinAmountSpawned = 100000,
                MaxAmountSpawned = 100000,
                Chance = 1f,
                MinEdgeSize = 0,
                MaxEdgeSize = int.MaxValue,
                MinAvgHeight = -1e9f,
                MaxAvgHeight = 1e9f,
            };
            // A world a seventh as wide, its biome map a fiftieth of the game's: laid out at once under coverage too, which
            // slows that work, done on every core, many times.
            read.Rules = new WorldRules { Radius = 1000f, DataInstalled = true, Locations = new LocationRuleSet { AltBiomes = [everywhere] } };
            var opened = WorldSession.Open(dir);
            var session = new WorldSession { World = read, Edits = opened.Edits, Modifiers = opened.Modifiers, Terrain = new TerrainService(read) };
            using var m = new MapPage();
            m.Show(session);
            string glade = Lang.T("map.label.altBiomes", "Made-up glade");

            Assert.DoesNotContain(glade, m.HoverAt(32, 32));
            await TestWindows.Until(() => m.Cursor.Text!.Contains(glade, StringComparison.Ordinal), 60000);

            // Kept: the next point has its own at once.
            Assert.Contains(glade, m.HoverAt(-32, -32));
        }
        finally
        {
            Directory.Delete(Path.GetDirectoryName(dir)!, recursive: true);
        }
    }
}
