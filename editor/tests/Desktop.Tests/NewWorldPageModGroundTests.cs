using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.LogicalTree;
using Avalonia.Media;
using TerrainEditor.App;
using ValheimGen;
using ValheimWorldEditor.Sdk;
using Xunit;

using static TerrainEditor.Desktop.Tests.NewWorldPageTests;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// The New world page on a made-up world generation mod's ground, with location rules of its own: a seed, a search or
/// the dungeons that fail are said and can be tried again; a world with one altar, or with no location rules, says so;
/// the dungeons of the last twenty seeds are kept; and leaving drops the seed being made.
/// </summary>
[Collection("DataDir")]
public sealed class NewWorldPageModGroundTests
{
    /// <summary>A flat ground of one biome, 5 m above the sea; its forests cannot be told while it is broken.</summary>
    private sealed class Flat(Heightmap.Biome biome) : IGroundLayout
    {
        /// <summary>Whether asking for the forest fails.</summary>
        public volatile bool NoForest;

        public int Biome(float x, float z) => (int)biome;

        public float Height(float x, float z, out System.Numerics.Vector4 mask)
        {
            mask = new System.Numerics.Vector4(0f, 0f, 0f, 1f);
            return 35f;
        }

        public float Forest(float x, float z) => NoForest ? throw new InvalidOperationException("the forest is lost") : 2f;
    }

    /// <summary>A page whose worlds a mod lays out (until told to fail), with these location rules.</summary>
    private sealed class Run : IDisposable
    {
        private volatile bool _fails;

        public Flat Ground { get; }

        public NewWorldPage P { get; }

        /// <summary>Whether the mod fails to lay a seed out.</summary>
        public bool Fails { get => _fails; set => _fails = value; }

        public Run(Heightmap.Biome biome, LocationRuleSet locations, bool fails = false)
        {
            Ground = new Flat(biome);
            _fails = fails;
            var mod = new GeneratorRules("test.flat", "Flat", "1.0.0", "")
            {
                LayOut = _ => _fails ? throw new InvalidOperationException("no ground today") : Ground,
            };
            // Made on the window's thread, as the app makes it: its background work comes back there.
            NewWorldPage? page = null;
            OnUi(() => page = new NewWorldPage([], previewSize: 16, rules: new WorldRules { Generator = mod, Locations = locations }));
            P = page!;
        }

        /// <summary>Shows this seed and waits until its world is shown.</summary>
        public async Task Look(string seed)
        {
            OnUi(() => P.ShowSeed(seed));
            await TestWindows.Until(() => P.Shown?.Seed == seed && !P.Loading.IsVisible, SeedWait);
        }

        /// <summary>Shows this seed and waits until its dungeons are known too; them.</summary>
        public async Task<List<SeedPreview.Landmark>> DungeonsOf(string seed)
        {
            await Look(seed);
            await TestWindows.Until(() => P.DungeonMarks != null, SeedWait);
            return P.DungeonMarks!;
        }

        /// <inheritdoc/>
        public void Dispose() => P.Dispose();
    }

    /// <summary>A location kind of the Meadows, laid out from the middle out.</summary>
    private static LocationRule Kind(string prefab, int quantity, bool first) => new()
    {
        Prefab = prefab,
        Name = prefab,
        Enable = 1,
        Biome = (int)Heightmap.Biome.Meadows,
        BiomeArea = 3,
        Quantity = quantity,
        Prioritized = first ? 1 : 0,
        CenterFirst = 1,
        ExteriorRadius = 10f,
        MaxTerrainDelta = 10f,
        MaximumVegetation = 1f,
        MaxAltitude = 1000f,
    };

    /// <summary>The start, one Eikthyr altar, and three crypts that only stand in a forest.</summary>
    private static LocationRuleSet Few()
    {
        var crypts = Kind("SunkenCrypt4", 3, first: false);
        crypts.InForest = 1;
        crypts.ForestTresholdMax = 5f;
        return new LocationRuleSet { Locations = [Kind("StartTemple", 1, first: true), Kind("Eikthyrnir", 1, first: true), crypts] };
    }

    [AvaloniaFact]
    public async Task ASeedThatCannotBeLaidOutIsSaidAndCanBeTriedAgain()
    {
        using var r = new Run(Heightmap.Biome.Meadows, Few());
        await r.Look("abc");
        r.Fails = true;
        r.P.SeedBox.Text = "other";
        Click(r.P.Generate);
        string said = Lang.T("newWorld.error.seedFailed", "no ground today");
        await TestWindows.Until(() => Texts(r.P.Info) == said, SeedWait);
        Assert.False(r.P.Loading.IsVisible);
        // The world on the map is still the last one, and the seed in the box can be asked for again.
        Assert.Equal("abc", r.P.Shown!.Seed);
        Assert.True(r.P.Generate.IsEnabled);
        r.Fails = false;
        Click(r.P.Generate);
        await TestWindows.Until(() => r.P.Shown?.Seed == "other", SeedWait);
        Assert.False(r.P.Generate.IsEnabled);
    }

    [AvaloniaFact]
    public async Task ASearchThatFailsIsSaidAndCanBeStartedAgain()
    {
        using var r = new Run(Heightmap.Biome.Meadows, Few(), fails: true);
        // No seed shown: the box is empty.
        OnUi(() => r.P.ShowSeed(""));
        r.P.Count.SelectedIndex = 0;
        Click(r.P.Find);
        await TestWindows.Until(() => r.P.Find.IsEnabled, SeedWait);
        string said = Texts(r.P.Found);
        Assert.StartsWith("The search failed: ", said, StringComparison.Ordinal);
        Assert.Contains("no ground today", said);
        Assert.False(r.P.Stop.IsVisible || r.P.Progress.IsVisible);
        Assert.Empty(r.P.Results);
        // Nothing to stop now: nothing happens.
        Click(r.P.Stop);
        Assert.Equal(said, Texts(r.P.Found));
        r.Fails = false;
        Click(r.P.Find);
        await TestWindows.Until(() => r.P.Find.IsEnabled, SeedWait);
        // The twelve best, none of them the world shown (there is none).
        Assert.Equal(12, r.P.Results.Count);
        Assert.Null(r.P.Shown);
        var found = r.P.Found.Children.OfType<Button>().ToList();
        Assert.Equal(12, found.Count);
        Assert.All(found, b => Assert.Equal(Brushes.Transparent, b.BorderBrush));
    }

    [AvaloniaFact]
    public async Task DungeonsThatCannotBeFoundAreSaidAndLookedForAgain()
    {
        using var r = new Run(Heightmap.Biome.Meadows, Few());
        r.Ground.NoForest = true;
        await r.Look("abc");
        string said = Lang.T("newWorld.error.dungeons", "the forest is lost");
        await TestWindows.Until(() => Texts(r.P.Info).Contains(said, StringComparison.Ordinal), SeedWait);
        Assert.Null(r.P.DungeonMarks);
        // A kind switched on looks for them again.
        r.Ground.NoForest = false;
        OnUi(() => r.P.ShowDungeons["Sunken crypts"].IsChecked = true);
        await TestWindows.Until(() => r.P.DungeonMarks != null, SeedWait);
        Assert.False(r.P.Loading.IsVisible);
        Assert.Equal(["Sunken crypts", "Sunken crypts", "Sunken crypts"], r.P.DungeonMarks!.Select(m => m.Name));
        Assert.Equal(3, r.P.Map.Dots.Count);
        Assert.DoesNotContain(said, Texts(r.P.Info));
        Assert.Contains("3 in the world", Texts(r.P.Info));
    }

    [AvaloniaFact]
    public async Task ABossWithOneAltarAndTheOnesWithNoneAreSaid()
    {
        using var r = new Run(Heightmap.Biome.Meadows, Few());
        await r.Look("abc");
        Assert.Equal(["Eikthyr", "The start"], r.P.Shown!.Landmarks!.Select(m => m.Name).Order(StringComparer.Ordinal));
        string info = Texts(r.P.Info);
        Assert.Contains("Eikthyr | 1 altar | ", info);
        Assert.Contains("The Elder | none", info);
        Assert.Contains("Haldor | none", info);
        Assert.Contains(Lang.T("newWorld.hint.temple"), info);
    }

    [AvaloniaFact]
    public async Task AWorldWithNoLocationRulesHasNoLandmarksAndNoDungeons()
    {
        // Plains only: the Meadows, where the game starts, are listed all the same.
        using var r = new Run(Heightmap.Biome.Plains, new LocationRuleSet());
        OnUi(() => r.P.ShowDungeons["Frost caves"].IsChecked = true);
        await r.Look("abc");
        Assert.Null(r.P.Shown!.Landmarks);
        string info = Texts(r.P.Info);
        Assert.Contains(Lang.T("newWorld.hint.noLandmarks"), info);
        Assert.Contains(Lang.T("newWorld.hint.startLikely"), info);
        Assert.Contains("Meadows | 0 % of the land", info);
        Assert.Contains("Plains | 100 % of the land", info);
        Assert.DoesNotContain("Black Forest", info);
        // Nothing looked for, nothing waited for, no mark on the map.
        Assert.Null(r.P.DungeonMarks);
        Assert.False(r.P.Loading.IsVisible);
        Assert.Empty(r.P.Marks.Children);
    }

    [AvaloniaFact]
    public async Task OnlyTheLastSeedsDungeonsAreKept()
    {
        using var r = new Run(Heightmap.Biome.Meadows, Few());
        var first = await r.DungeonsOf("s0");
        await r.DungeonsOf("s1");
        // Known already: the same list, not looked for again.
        Assert.Same(first, await r.DungeonsOf("s0"));
        for (int i = 2; i <= 20; i++)
        {
            await r.DungeonsOf($"s{i}");
        }
        // More than twenty seeds since: looked for again, found where they were.
        var again = await r.DungeonsOf("s0");
        Assert.NotSame(first, again);
        Assert.Equal(first, again);
    }

    [AvaloniaFact]
    public async Task AnEmptySeedBoxIsAskedToBeFilled()
    {
        using var r = new Run(Heightmap.Biome.Meadows, Few());
        await r.Look("abc");
        OnUi(() => r.P.SeedBox.Text = null);
        Assert.True(r.P.Generate.IsEnabled);
        OnUi(() => r.P.SeedBox.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Enter }));
        Assert.Equal(Lang.T("newWorld.error.seedLength"), Texts(r.P.Info));
        Assert.Null(r.P.Shown);
        Assert.False(r.P.Generate.IsEnabled);
        await r.Look("abc");
        Click(r.P.Generate);
        Assert.Equal(Lang.T("newWorld.error.seedLength"), Texts(r.P.Info));
        Assert.Null(r.P.Shown);
    }

    [AvaloniaFact]
    public async Task LeavingDropsTheSeedBeingMade()
    {
        using var r = new Run(Heightmap.Biome.Meadows, Few());
        await r.Look("abc");
        var back = r.P.View.GetLogicalDescendants().OfType<Button>().Single(b => Tips.KeyOf(b) == "newWorld.back");
        OnUi(() =>
        {
            r.P.ShowSeed("later");
            Assert.True(r.P.Loading.IsVisible);
            back.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            Assert.False(r.P.Loading.IsVisible);
        });
        await TestWindows.Until(() => r.P.Pending.IsCompleted, SeedWait);
        Assert.Equal("abc", r.P.Shown!.Seed);
    }
}
