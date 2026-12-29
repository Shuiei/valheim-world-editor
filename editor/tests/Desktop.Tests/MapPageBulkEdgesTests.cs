using System.Numerics;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.LogicalTree;
using TerrainEditor.App;
using TerrainEditor.Editing;
using TerrainEditor.Save;
using ValheimWorldEditor.Sdk;
using WorldEditor.Tests;
using Xunit;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// The bulk changes of the map's search results where they stop: a question left unanswered, nothing to change, a mod's
/// rules, a change while another is asked about, a running game that does not answer; and the ticks of the list's rows.
/// Runs alone (the extensions in use are shared).
/// </summary>
[Collection("DataDir")]
public sealed class MapPageBulkEdgesTests : IDisposable
{
    private static readonly int Beech = StableHash.Of("Beech1"), Fence = StableHash.Of("wood_fence"), Health = StableHash.Of("health");

    /// <summary>Forgets the extensions in use.</summary>
    public void Dispose() => ModExtensions.Forget();

    /// <summary>The questions asked before a change, each answered the same.</summary>
    private static List<string> Asked(MapPage m, bool answer = true)
    {
        var asked = new List<string>();
        m.Confirm = q => { asked.Add(q); return Task.FromResult(answer); };
        return asked;
    }

    /// <summary>Searches for a text among the kinds (0), items (1) or texts (2), and ticks all that is found.</summary>
    private static async Task FindAll(MapPage m, string text, int what = 0)
    {
        m.SearchWhat.SelectedIndex = what;
        m.SearchBox.Text = text;
        await m.Search();
        m.TickAll(true);
    }

    /// <summary>Adds an object with this data near the world's middle, as an edit, under an id the world gives it.</summary>
    private static void Add(WorldSession s, string prefab, Action<ZdoData> data)
    {
        int id = s.NextId();
        var z = new ZdoData { Prefab = StableHash.Of(prefab), Position = new Vector3(5, 45, 5) };
        data(z);
        s.Edits.AddObjects([new NewObject(id, z.Prefab, z.Position, Vector3.Zero, 0, Fresh: false, Raw: z.Serialize())]);
    }

    /// <summary>The list's first row.</summary>
    private static MapPage.HitRow FirstRow(MapPage m) => m.Hits.ItemsSource!.Cast<MapPage.HitRow>().First();

    [AvaloniaFact]
    public async Task NothingTickedOrFoundIsNotAskedAbout()
    {
        var empty = new MapPage();
        var askedEmpty = Asked(empty);
        await empty.BulkDelete();
        await empty.Step(redo: false);
        Assert.Empty(askedEmpty);
        using var r = new MapPageRun();
        await r.Open();
        var asked = Asked(r.M);
        await r.M.BulkDelete();
        await FindAll(r.M, "Beech1");
        r.M.TickAll(false);
        await r.M.BulkDelete();

        Assert.Empty(asked);
        Assert.Null(r.W.World!.NextUndo);
        Assert.Equal("", r.M.BulkInfo.Text ?? "");
    }

    [AvaloniaFact]
    public async Task AQuestionLeftUnansweredChangesNothing()
    {
        using var r = new MapPageRun();
        await r.Open();
        var asked = Asked(r.M);
        Add(r.W.World!, "sign", z => z.SetString(StableHash.Of("text"), "North tower"));
        Add(r.W.World!, "piece_chest_wood", z =>
        {
            var inv = new InventoryData();
            inv.Items.Add(new InventoryData.Item { Prefab = StableHash.Of("AmberPearl"), Stack = 2 });
            z.SetBytes(ObjectData.ItemsKey, inv.Write());
        });

        r.M.AskReplaceText = _ => Task.FromResult<(string, string, bool)?>(null);
        await FindAll(r.M, "north", 2);
        await r.M.BulkText();
        Assert.Equal(1, r.M.TickedCount);
        r.M.AskStack = () => Task.FromResult<int?>(null);
        await FindAll(r.M, "AmberPearl", 1);
        await r.M.BulkStack();
        Assert.Equal(1, r.M.TickedCount);

        Assert.Empty(asked);
        Assert.Null(r.W.World!.NextUndo);
    }

    [AvaloniaFact]
    public async Task AValueAlreadySoChangesNothingAndSaysWhy()
    {
        using var r = new MapPageRun();
        await r.Open();
        Add(r.W.World!, "wood_fence", z => z.SetFloat(Health, 10));
        await FindAll(r.M, "wood_fence");
        int fences = r.M.TickedCount;
        var asked = Asked(r.M);
        r.M.AskValue = _ => Task.FromResult<BulkEdits.ValueChange?>(new("floats", Health, "10"));

        await r.M.BulkValue();

        Assert.Empty(asked);
        Assert.StartsWith(Lang.T("bulk.msg.nothing"), r.M.BulkInfo.Text);
        Assert.Contains(BulkSummary.Why(BulkSkip.Same, 1).Shown, r.M.BulkInfo.Text);
        Assert.Null(r.W.World!.NextUndo);
        Assert.Equal(fences, r.M.TickedCount);
    }

    [AvaloniaFact]
    public async Task AValueTakenAwayIsAskedAboutAsSuch()
    {
        using var r = new MapPageRun();
        await r.Open();
        Add(r.W.World!, "wood_fence", z => z.SetFloat(Health, 10));
        await FindAll(r.M, "wood_fence");
        var asked = Asked(r.M);
        r.M.AskValue = _ => Task.FromResult<BulkEdits.ValueChange?>(new("floats", Health, null));

        await r.M.BulkValue();

        Assert.StartsWith(Lang.T("bulk.ask.valueGone", 1, 1, InspectorPanel.NameOf(Health)), Assert.Single(asked));
        var s = r.W.World!;
        var fence = Assert.Single(s.Edits.Added, n => n.Prefab == Fence);
        Assert.Null(ObjectData.TextOf(ZdoData.Parse(ObjectData.Bytes(s.World, s.Edits, fence.Id)!), "floats", Health));
    }

    [AvaloniaFact]
    public async Task ManyItemsAreNamedShortly()
    {
        using var r = new MapPageRun();
        await r.Open();
        Add(r.W.World!, "piece_chest_wood", z =>
        {
            var inv = new InventoryData();
            string[] metals = ["FlametalOreNew", "FlametalNew", "Flametal", "BlackMetalScrap", "BlackMetal"];
            inv.Items.AddRange(metals.Select((name, i) => new InventoryData.Item { Prefab = StableHash.Of(name), Stack = 1, X = i }));
            z.SetBytes(ObjectData.ItemsKey, inv.Write());
        });
        await FindAll(r.M, "metal", 1);
        Assert.Equal(5, r.M.TickedCount);
        var asked = Asked(r.M, answer: false);

        await r.M.BulkTake();

        Assert.StartsWith(Lang.T("bulk.ask.take", 5, "BlackMetal, BlackMetalScrap, Flametal, FlametalNew, " + Lang.T("map.msg.more", 1), 1, 1), Assert.Single(asked));
    }

    /// <summary>An extension that has a say in every object made.</summary>
    private sealed class Rules : IWorldEditorExtension, ICreationRules
    {
        public void Register(IExtensionRegistry registry) => registry.AddCreationRules(this);

        public bool Covers(string prefab) => true;

        public void Created(ICreation made)
        {
        }
    }

    [AvaloniaFact]
    public async Task WithAModsRulesForNewObjectsNothingIsReplaced()
    {
        using var r = new MapPageRun();
        await r.Open();
        await FindAll(r.M, "Beech1");
        int all = r.M.TickedCount;
        var asked = Asked(r.M);
        r.M.AskKind = _ => Task.FromResult<(int, string)?>((Fence, "wood_fence"));
        ModExtensions.UseForTests(("Test", new Rules()));

        await r.M.BulkReplace();

        Assert.Equal([Lang.T("bulk.msg.modRules")], r.Told);
        Assert.Empty(asked);
        Assert.Null(r.W.World!.NextUndo);
        Assert.Equal(all, r.M.TickedCount);
    }

    [AvaloniaFact]
    public async Task OneChangeIsAskedAboutAtATime()
    {
        using var r = new MapPageRun();
        await r.Open();
        await FindAll(r.M, "Beech1");
        var asked = new List<string>();
        var answer = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        r.M.Confirm = q => { asked.Add(q); return answer.Task; };
        Task first = r.M.BulkDelete();
        await TestWindows.Until(() => asked.Count == 1);
        Assert.False(r.M.BulkDeleteButton.IsEnabled);

        await r.M.BulkDelete();
        await r.M.Step(redo: false);

        Assert.Single(asked);
        answer.SetResult(false);
        await first;
        Assert.True(r.M.BulkDeleteButton.IsEnabled);
        Assert.Null(r.W.World!.NextUndo);
    }

    [AvaloniaFact]
    public async Task ARowsBoxTicksItsResult()
    {
        using var r = new MapPageRun();
        await r.Open();
        await FindAll(r.M, "Beech1");
        int all = r.M.TickedCount;
        var row = FirstRow(r.M);
        var box = r.M.Hits.ItemTemplate!.Build(row)!.GetLogicalDescendants().OfType<CheckBox>().Single();
        Assert.True(box.IsChecked);

        box.IsChecked = false;
        Assert.Equal((all - 1, false), (r.M.TickedCount, row.Ticked));
        // Neither ticked nor not: the result stays as it was.
        box.IsChecked = null;
        Assert.Equal((all - 1, false), (r.M.TickedCount, row.Ticked));
        // Ticked again, all are.
        box.IsChecked = true;
        Assert.Equal((all, true), (r.M.TickedCount, row.Ticked));
        Assert.True(r.M.AllHitsBox.IsChecked);
        // The box follows the list's own All box.
        r.M.AllHitsBox.IsChecked = false;
        Assert.False(box.IsChecked);
        Assert.Equal(0, r.M.TickedCount);
    }

    [AvaloniaFact]
    public async Task AStepThatIsNoLongerTheLastIsNotUndone()
    {
        using var r = new MapPageRun();
        await r.Open();
        await FindAll(r.M, "Beech1");
        Asked(r.M);
        var s = r.W.World!;
        int[] beeches = [.. s.World.Objects.Where(o => o.Prefab == Beech).Select(o => o.Id).Take(2)];
        s.CommitWorld("One", [beeches[0]], []);
        // Another step is made while the question about the first is open.
        r.M.AllowEarlier = _ =>
        {
            s.CommitWorld("Two", [beeches[1]], []);
            return Task.FromResult(true);
        };

        await r.M.Step(redo: false);
        // And there is nothing to do again.
        await r.M.Step(redo: true);

        Assert.Equal("Two", s.NextUndo!.Label);
        Assert.Superset(beeches.ToHashSet(), s.Edits.Deleted.ToHashSet());
    }

    /// <summary>A live world of the stand-in game with one fence of its own added, and its map page.</summary>
    private static async Task<MapPage> Live(FakeGame game)
    {
        var w = new MainWindow(load: false) { Width = 1600, Height = 1000 };
        w.Show();
        await w.OpenWorld(() => WorldSessionRun.OpenLive(game), "Connecting…");
        var m = w.MapPage!;
        m.Stop();
        m.Tell = _ => Task.CompletedTask;
        Add(w.World!, "wood_fence", z => z.SetFloat(Health, 10));
        m.AskValue = _ => Task.FromResult<BulkEdits.ValueChange?>(new("floats", Health, "50"));
        await FindAll(m, "wood_fence");
        return m;
    }

    [AvaloniaFact]
    public async Task APluginTooOldToTellWhatChangedIsSaidInTheQuestion()
    {
        using var game = new FakeGame();
        game.Fail["/watch"] = 404;
        var m = await Live(game);
        var asked = Asked(m);

        await m.BulkValue();

        Assert.EndsWith(Lang.T("bulk.sum.oldPlugin"), Assert.Single(asked));
        // Changed here, not in the game yet.
        Assert.Equal(Lang.T("bulk.msg.doneLive", Lang.T("bulk.undo.value", InspectorPanel.NameOf(Health), 1)), m.BulkInfo.Text);
    }

    [AvaloniaFact]
    public async Task AGameThatCannotBeReadStopsTheChange()
    {
        using var game = new FakeGame();
        game.Fail["/watch"] = 500;
        var m = await Live(game);
        var asked = Asked(m);

        await m.BulkValue();

        Assert.Empty(asked);
        Assert.StartsWith(Lang.T("bulk.msg.failed", ""), m.BulkInfo.Text);
        Assert.Contains("500", m.BulkInfo.Text);
        Assert.True(m.BulkValueButton.IsEnabled);
    }
}
