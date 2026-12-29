using System.Numerics;
using Avalonia.Headless.XUnit;
using TerrainEditor.App;
using TerrainEditor.Editing;
using TerrainEditor.Save;
using WorldEditor.Tests;
using Xunit;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// The bulk changes of the map's search results: ticking them, past the list's end too; deleting, replacing, changing a
/// value, items and texts, each as one step undone from the map; a cancelled one, and a list gone stale.
/// </summary>
[Collection("World files")]
public class MapPageBulkTests
{
    private static readonly int Beech = StableHash.Of("Beech1"), Fence = StableHash.Of("wood_fence");

    /// <summary>The questions asked before a change, each answered with yes.</summary>
    private static List<string> Asked(MapPageRun r, bool answer = true)
    {
        var asked = new List<string>();
        r.M.Confirm = q => { asked.Add(q); return Task.FromResult(answer); };
        return asked;
    }

    /// <summary>Searches for a text among the kinds (0), items (1) or texts (2).</summary>
    private static async Task Find(MapPageRun r, string text, int what = 0)
    {
        r.M.SearchWhat.SelectedIndex = what;
        r.M.SearchBox.Text = text;
        await r.M.Search();
    }

    /// <summary>The list's rows.</summary>
    private static List<MapPage.HitRow> Rows(MapPageRun r) => [.. r.M.Hits.ItemsSource!.Cast<MapPage.HitRow>()];

    /// <summary>How many objects of this kind the world has now, with its edits.</summary>
    private static int Count(MapPageRun r, int prefab)
    {
        var s = r.W.World!;
        var gone = s.Edits.Deleted;
        return s.World.Objects.Count(o => o.Prefab == prefab && !gone.Contains(o.Id)) + s.Edits.Added.Count(n => n.Prefab == prefab);
    }

    /// <summary>Adds an object with this data near the world's middle, as an edit, under an id the world gives it.</summary>
    private static void Add(MapPageRun r, string prefab, Action<ZdoData>? data = null)
    {
        int id = r.W.World!.NextId();
        var z = new ZdoData { Prefab = StableHash.Of(prefab), Position = new Vector3(id % 30, 45, 5) };
        data?.Invoke(z);
        r.W.World.Edits.AddObjects([new NewObject(id, z.Prefab, z.Position, Vector3.Zero, 0, Fresh: false, Raw: z.Serialize())]);
    }

    [AvaloniaFact]
    public async Task ResultsAreTickedOneByOneOrAll()
    {
        using var r = new MapPageRun();
        await r.Open();
        await Find(r, "Beech1");
        int all = Count(r, Beech);
        Assert.Equal((0, false), (r.M.TickedCount, r.M.AllHitsBox.IsChecked));
        Assert.False(r.M.BulkDeleteButton.IsEnabled);

        r.M.Tick(Rows(r)[0], true);
        Assert.Equal((1, null), (r.M.TickedCount, r.M.AllHitsBox.IsChecked));
        Assert.True(r.M.BulkDeleteButton.IsEnabled);

        r.M.AllHitsBox.IsChecked = true;
        Assert.Equal(all, r.M.TickedCount);
        Assert.All(Rows(r), row => Assert.True(row.Ticked), throwIfEmpty: true);
        r.M.Tick(Rows(r)[0], false);
        Assert.Equal((all - 1, null), (r.M.TickedCount, r.M.AllHitsBox.IsChecked));
        // Items have changes of their own.
        Assert.True(r.M.BulkReplaceButton.IsVisible);
        Assert.False(r.M.BulkTakeButton.IsVisible);
    }

    [AvaloniaFact]
    public async Task DeletingIsToldFirstAndUndoneFromTheMap()
    {
        using var r = new MapPageRun();
        await r.Open();
        await Find(r, "Beech1");
        int all = Count(r, Beech);
        var asked = Asked(r);
        r.M.TickAll(true);
        r.M.Tick(Rows(r)[0], false);

        await r.M.BulkDelete();

        string question = Assert.Single(asked);
        Assert.StartsWith($"Delete {all - 1} object(s) in 1 zone(s)?", question);
        Assert.Contains($"{all - 1} Beech1", question);
        Assert.Equal(1, Count(r, Beech));
        // The list is searched again, nothing ticked.
        Assert.Single(Rows(r));
        Assert.Equal(0, r.M.TickedCount);
        Assert.True(r.M.UndoButton.IsVisible);
        Assert.False(r.M.RedoButton.IsVisible);

        await r.M.Step(redo: false);
        Assert.Equal(all, Count(r, Beech));
        Assert.Equal(all, Rows(r).Count);
        Assert.False(r.M.UndoButton.IsVisible);
        await r.M.Step(redo: true);
        Assert.Equal(1, Count(r, Beech));
    }

    [AvaloniaFact]
    public async Task ACancelledChangeChangesNothing()
    {
        using var r = new MapPageRun();
        await r.Open();
        await Find(r, "Beech1");
        int all = Count(r, Beech);
        Asked(r, answer: false);
        r.M.TickAll(true);

        await r.M.BulkDelete();
        // No kind or value given either.
        r.M.AskKind = _ => Task.FromResult<(int, string)?>(null);
        r.M.AskValue = _ => Task.FromResult<BulkEdits.ValueChange?>(null);
        await r.M.BulkReplace();
        await r.M.BulkValue();

        Assert.Equal(all, Count(r, Beech));
        Assert.Null(r.W.World!.NextUndo);
        // The ticks stay, to try again.
        Assert.Equal(all, r.M.TickedCount);
    }

    [AvaloniaFact]
    public async Task ResultsPastTheListAreChangedToo()
    {
        using var r = new MapPageRun();
        await r.Open();
        for (int i = 0; i < MapPage.MaxRows + 10; i++)
        {
            Add(r, "wood_fence");
        }
        await Find(r, "wood_fence");
        int all = Count(r, Fence);
        Assert.Equal(MapPage.MaxRows, Rows(r).Count);
        Asked(r);
        r.M.TickAll(true);
        Assert.Equal(all, r.M.TickedCount);

        await r.M.BulkDelete();

        Assert.Equal(0, Count(r, Fence));
    }

    [AvaloniaFact]
    public async Task AListOfTheWorldAsItWasIsSearchedAgainFirst()
    {
        using var r = new MapPageRun();
        await r.Open();
        await Find(r, "Beech1");
        var asked = Asked(r);
        int all = Count(r, Beech);
        r.M.TickAll(true);
        // One goes another way meanwhile.
        r.W.World!.CommitWorld("Elsewhere", [Rows(r)[0].Hit.Id], []);

        await r.M.BulkDelete();

        Assert.Empty(asked);
        Assert.Equal(all - 1, Count(r, Beech));
        Assert.Equal((all - 1, 0), (Rows(r).Count, r.M.TickedCount));
        Assert.Equal(Lang.T("bulk.msg.stale"), r.M.BulkInfo.Text);
    }

    [AvaloniaFact]
    public async Task AWorldChangedWhileAskingIsLeft()
    {
        using var r = new MapPageRun();
        await r.Open();
        await Find(r, "Beech1");
        int all = Count(r, Beech);
        r.M.TickAll(true);
        r.M.Confirm = _ =>
        {
            Add(r, "wood_fence");
            return Task.FromResult(true);
        };

        await r.M.BulkDelete();

        Assert.Equal(all, Count(r, Beech));
        Assert.Equal(Lang.T("bulk.msg.stale"), r.M.BulkInfo.Text);
    }

    [AvaloniaFact]
    public async Task ResultsAreReplacedByAnotherKind()
    {
        using var r = new MapPageRun();
        await r.Open();
        await Find(r, "Beech1");
        int all = Count(r, Beech), fences = Count(r, Fence);
        var asked = Asked(r);
        IReadOnlyList<(int Prefab, string Name)> offered = [];
        r.M.AskKind = kinds => { offered = kinds; return Task.FromResult<(int, string)?>((Fence, "wood_fence")); };
        r.M.TickAll(true);

        await r.M.BulkReplace();

        Assert.StartsWith($"Replace {all} object(s) in 1 zone(s) with wood_fence?", Assert.Single(asked));
        Assert.Equal((0, fences + all), (Count(r, Beech), Count(r, Fence)));
        Assert.Contains(offered, k => k.Prefab == Fence);
        Assert.DoesNotContain(offered, k => k.Name.StartsWith('_'));
        await r.M.Step(redo: false);
        Assert.Equal((all, fences), (Count(r, Beech), Count(r, Fence)));
    }

    [AvaloniaFact]
    public async Task AValueOfTheResultsIsChanged()
    {
        using var r = new MapPageRun();
        await r.Open();
        int health = StableHash.Of("health");
        Add(r, "wood_fence", z => z.SetFloat(health, 10));
        Add(r, "wood_fence", z => z.SetFloat(health, 20));
        await Find(r, "wood_fence");
        Asked(r);
        r.M.AskValue = values =>
        {
            Assert.Null(values.Single(v => v.Key == health).Value);
            return Task.FromResult<BulkEdits.ValueChange?>(new("floats", health, "50"));
        };
        r.M.TickAll(true);

        await r.M.BulkValue();

        var s = r.W.World!;
        Assert.All(s.Edits.Added.Where(n => n.Prefab == Fence && n.Remakes != null),
            n => Assert.Equal("50", ObjectData.TextOf(ZdoData.Parse(ObjectData.Bytes(s.World, s.Edits, n.Id)!), "floats", health)), throwIfEmpty: true);
        Assert.StartsWith("Changed", s.NextUndo!.Label);
    }

    [AvaloniaFact]
    public async Task ItemsAreTakenOutAndStacksSet()
    {
        using var r = new MapPageRun();
        await r.Open();
        Add(r, "piece_chest_wood", z =>
        {
            var inv = new InventoryData();
            inv.Items.Add(new InventoryData.Item { Prefab = StableHash.Of("Ruby"), Stack = 3 });
            inv.Items.Add(new InventoryData.Item { Prefab = StableHash.Of("AmberPearl"), Stack = 2, X = 1 });
            z.SetBytes(ObjectData.ItemsKey, inv.Write());
        });
        Asked(r);
        // The items the only new chest holds now.
        List<(int, int)> Holds()
        {
            var s = r.W.World!;
            int chest = s.Edits.Added.Single(n => n.Prefab == StableHash.Of("piece_chest_wood")).Id;
            return [.. InventoryData.Read(ZdoData.Parse(ObjectData.Bytes(s.World, s.Edits, chest)!).GetBytes(ObjectData.ItemsKey)!).Items.Select(i => (i.Prefab, i.Stack))];
        }

        await Find(r, "AmberPearl", 1);
        Assert.True(r.M.BulkTakeButton.IsVisible);
        Assert.False(r.M.BulkDeleteButton.IsVisible);
        r.M.AskStack = () => Task.FromResult<int?>(7);
        r.M.TickAll(true);
        await r.M.BulkStack();
        Assert.Equal([(StableHash.Of("Ruby"), 3), (StableHash.Of("AmberPearl"), 7)], Holds());

        r.M.TickAll(true);
        await r.M.BulkTake();
        Assert.Equal([(StableHash.Of("Ruby"), 3)], Holds());
        Assert.Null(r.M.Hits.ItemsSource);
    }

    [AvaloniaFact]
    public async Task ATextIsFoundAndReplaced()
    {
        using var r = new MapPageRun();
        await r.Open();
        int text = StableHash.Of("text");
        Add(r, "sign", z => z.SetString(text, "North tower"));
        await Find(r, "north", 2);
        Assert.True(r.M.BulkTextButton.IsVisible);
        Asked(r);
        string start = "";
        r.M.AskReplaceText = find => { start = find; return Task.FromResult<(string, string, bool)?>((find, "South", false)); };
        r.M.TickAll(true);

        await r.M.BulkText();

        var s = r.W.World!;
        Assert.Equal("north", start);
        Assert.Equal("South tower", ObjectData.TextOf(ZdoData.Parse(ObjectData.Bytes(s.World, s.Edits, Assert.Single(s.Edits.Added, n => n.Prefab == StableHash.Of("sign")).Id)!), "strings", text));
    }

    [AvaloniaFact]
    public async Task AnEarlierSessionsStepIsAskedAbout()
    {
        using var r = new MapPageRun();
        await r.Open();
        await Find(r, "Beech1");
        int all = Count(r, Beech);
        Asked(r);
        r.M.TickAll(true);
        await r.M.BulkDelete();
        r.M.AllowEarlier = _ => Task.FromResult(false);

        await r.M.Step(redo: false);

        Assert.NotEqual(all, Count(r, Beech));
    }

    // Live, a change of data reads the results' zones from the game first. With nothing new in them the results are as
    // good as before, and a second try after a cancel is not told that the world changed.
    [AvaloniaFact]
    public async Task ReadingAnUnchangedGameLeavesTheResultsGoodToActOn()
    {
        using var game = new FakeGame();
        var w = new MainWindow(load: false) { Width = 1600, Height = 1000 };
        w.Show();
        await w.OpenWorld(() => WorldSessionRun.OpenLive(game), "Connecting…");
        var m = w.MapPage!;
        game.Zones[(0, 0)] = (1, LiveFollowSetup.AsRead(w.World!.World, (0, 0)));
        var told = new List<string>();
        m.Tell = t => { told.Add(t); return Task.CompletedTask; };
        m.SearchBox.Text = "Beech1";
        await m.Search();
        m.TickAll(true);
        int ticked = m.TickedCount;

        // The game's birches hold no value: each time the change gets as far as saying so.
        await m.BulkValue();
        await m.BulkValue();

        Assert.Equal(1, game.ZoneReads);
        Assert.Equal([Lang.T("bulk.msg.noValues"), Lang.T("bulk.msg.noValues")], told);
        Assert.Equal((6, 6), (ticked, m.TickedCount));
        m.Stop();
    }
}
