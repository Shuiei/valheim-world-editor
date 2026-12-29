using TerrainEditor.App;
using TerrainEditor.Save;

namespace TerrainEditor.Desktop;

/// <summary>
/// The changes of the ticked results: each is worked out from the world as it is now (BulkEdits), told in full, and
/// made as one undo step once the player agrees.
/// </summary>
public sealed partial class MapPage
{
    /// <summary>What the results shown were found in: they are acted on only while it is the same.</summary>
    /// <param name="World">The world as read.</param>
    /// <param name="Version">Its edits' objects then.</param>
    /// <param name="Query">The text searched.</param>
    /// <param name="What">What was searched: "kinds", "items" or "texts".</param>
    private sealed record FoundIn(WorldSave World, int Version, string Query, string What);

    /// <summary>What the results shown were found in.</summary>
    private FoundIn? _found;

    /// <summary>A bulk change is being asked for or made: no other starts.</summary>
    private bool _changing;

    /// <summary>How many zones are asked of the game at once.</summary>
    private const int ZonesAtOnce = 100;

    /// <summary>Asks which kind to put in, of those given (prefab hash and name); null: cancelled. The window sets it.</summary>
    internal Func<IReadOnlyList<(int Prefab, string Name)>, Task<(int Prefab, string Name)?>> AskKind { get; set; } = _ => Task.FromResult<(int, string)?>(null);
    /// <summary>Asks which value to change, of those the objects have, and to what; null: cancelled. The window sets it.</summary>
    internal Func<IReadOnlyList<BulkEdits.SharedValue>, Task<BulkEdits.ValueChange?>> AskValue { get; set; } = _ => Task.FromResult<BulkEdits.ValueChange?>(null);
    /// <summary>Asks how many a stack is to hold; null: cancelled. The window sets it.</summary>
    internal Func<Task<int?>> AskStack { get; set; } = () => Task.FromResult<int?>(null);
    /// <summary>Asks for the text to find (the search's to start with) and what to put in its place; null: cancelled. The window sets it.</summary>
    internal Func<string, Task<(string Find, string With, bool MatchCase)?>> AskReplaceText { get; set; } = _ => Task.FromResult<(string, string, bool)?>(null);

    /// <summary>Deletes the ticked objects.</summary>
    internal Task BulkDelete() => Change(false, (s, hits) => Task.FromResult<Asked?>(new Asked(
        () => BulkEdits.Delete(s.World, s.Edits, Ids(hits)),
        p => Lang.T("bulk.ask.delete", p.Remove.Count, p.Zones.Count),
        p => Lang.T("bulk.undo.deleted", p.Remove.Count))));

    /// <summary>Replaces the ticked objects by the kind chosen.</summary>
    internal Task BulkReplace() => Change(false, async (s, hits) =>
    {
        var kinds = s.World.Creatable.Where(p => BulkEdits.Offered(s.World, p)).Select(p => (Prefab: p, Name: Terrain.PrefabCatalog.DisplayName(p)!))
            .OrderBy(k => k.Name, StringComparer.OrdinalIgnoreCase).ToList();
        if (await AskKind(kinds) is not var (prefab, name))
        {
            return null;
        }
        // What a mod does to an object placed (its rules, its values) needs the ground around it: an open area's.
        if (ModExtensions.HasCreationRules || ModExtensions.HasPlacer(prefab))
        {
            await Tell(Lang.T("bulk.msg.modRules"));
            return null;
        }
        return new Asked(
            () => BulkEdits.Replace(s.World, s.Edits, Ids(hits), prefab),
            p => Lang.T("bulk.ask.replace", p.Remove.Count, p.Zones.Count, name),
            p => Lang.T("bulk.undo.replaced", p.Remove.Count, name));
    });

    /// <summary>Changes a value of the ticked objects.</summary>
    internal Task BulkValue() => Change(true, async (s, hits) =>
    {
        var values = await Task.Run(() => BulkEdits.Shared(s.World, s.Edits, Ids(hits)).Where(v => !InspectorPanel.IsReadOnly(v.Key)).ToList());
        if (values.Count == 0)
        {
            await Tell(Lang.T("bulk.msg.noValues"));
            return null;
        }
        if (await AskValue(values) is not { } change)
        {
            return null;
        }
        string name = InspectorPanel.NameOf(change.Key);
        return new Asked(
            () => BulkEdits.Edit(s.World, s.Edits, s.InGame, Ids(hits), BulkEdits.SetValues([change])),
            p => change.Value == null ? Lang.T("bulk.ask.valueGone", p.Remove.Count, p.Zones.Count, name) : Lang.T("bulk.ask.value", p.Remove.Count, p.Zones.Count, name, change.Value),
            p => Lang.T("bulk.undo.value", name, p.Remove.Count));
    });

    /// <summary>Takes the ticked items out of the containers holding them.</summary>
    internal Task BulkTake() => Change(true, (s, hits) =>
    {
        var items = ItemsOf(hits);
        return Task.FromResult<Asked?>(new Asked(
            () => BulkEdits.Edit(s.World, s.Edits, s.InGame, items.Keys, BulkEdits.TakeItems(items)),
            p => Lang.T("bulk.ask.take", p.Amount, NamesOf(items), p.Remove.Count, p.Zones.Count),
            p => Lang.T("bulk.undo.took", NamesOf(items), p.Remove.Count)));
    });

    /// <summary>Changes how many the ticked items' stacks hold.</summary>
    internal Task BulkStack() => Change(true, async (s, hits) =>
    {
        if (await AskStack() is not { } stack)
        {
            return null;
        }
        var items = ItemsOf(hits);
        return new Asked(
            () => BulkEdits.Edit(s.World, s.Edits, s.InGame, items.Keys, BulkEdits.SetStacks(items, stack)),
            p => Lang.T("bulk.ask.stack", p.Amount, NamesOf(items), stack, p.Remove.Count, p.Zones.Count),
            p => Lang.T("bulk.undo.stack", NamesOf(items), stack, p.Remove.Count));
    });

    /// <summary>Finds and replaces a text in the ticked signs and portals.</summary>
    internal Task BulkText() => Change(true, async (s, hits) =>
    {
        if (await AskReplaceText(_found?.Query ?? "") is not var (find, with, matchCase))
        {
            return null;
        }
        return new Asked(
            () => BulkEdits.Edit(s.World, s.Edits, s.InGame, Ids(hits), BulkEdits.ReplaceText(find, with, matchCase)),
            p => Lang.T("bulk.ask.text", find, with, p.Amount, p.Zones.Count),
            p => Lang.T("bulk.undo.text", find, with, p.Remove.Count));
    });

    /// <summary>A change the player asked for.</summary>
    /// <param name="Plan">Works it out (off the window's thread).</param>
    /// <param name="Question">The question that opens its summary.</param>
    /// <param name="Label">The history's name for it.</param>
    private sealed record Asked(Func<BulkPlan> Plan, Func<BulkPlan, string> Question, Func<BulkPlan, string> Label);

    /// <summary>
    /// Changes the ticked results: finds them again as they are now (every match, not only those pinned), asks what the
    /// change needs, works it out, tells how many objects of which kinds in how many zones, and makes it as one undo
    /// step when the player agrees and nothing changed meanwhile.
    /// </summary>
    /// <param name="writes">It writes objects' data: live, what players changed is read from the game first.</param>
    /// <param name="ask">Asks what the change needs, given the ticked results; null: cancelled.</param>
    private async Task Change(bool writes, Func<WorldSession, List<WorldSearch.Hit>, Task<Asked?>> ask)
    {
        if (_session is not { } s || _found is not { } found || _changing || TickedCount == 0)
        {
            return;
        }
        _changing = true;
        ShowTicks();
        try
        {
            string? said = null;
            if (await Fresh(s, found))
            {
                BulkInfo.Text = Lang.T("bulk.msg.working");
                said = await Work(s, found, writes, ask);
            }
            if (_session == s && said != null)
            {
                BulkInfo.Text = said;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or InvalidOperationException or HttpRequestException or TaskCanceledException or System.Text.Json.JsonException)
        {
            Log.Caught(ex, "changing the search's results");
            BulkInfo.Text = Lang.T("bulk.msg.failed", ex.Message);
        }
        finally
        {
            _changing = false;
            ShowTicks();
        }
    }

    /// <summary>The change itself, once the results are known to be of the world as it is.</summary>
    /// <returns>What to say of it ("" for nothing: cancelled).</returns>
    private async Task<string> Work(WorldSession s, FoundIn found, bool writes, Func<WorldSession, List<WorldSearch.Hit>, Task<Asked?>> ask)
    {
        // The ticks as they are now: another search may start meanwhile.
        bool all = _all;
        var except = _except.ToHashSet();
        // Every result, those neither listed nor pinned too, as the world is now; and the ticked ones of them.
        Task<List<WorldSearch.Hit>> Results() => Task.Run(() => WorldSearch.Search(s.World, s.Edits, found.Query, found.What, int.MaxValue).Hits);
        List<WorldSearch.Hit> Ticked(List<WorldSearch.Hit> of) => [.. of.Where(h => all != except.Contains(KeyOf(h)))];
        var results = await Results();
        string note = "";
        if (writes && s.IsLive)
        {
            var before = results;
            note = await ReadGame(s, Ticked(before));
            int version = s.Edits.ObjectsVersion;
            results = await Results();
            // Reading the game counts as a change of the objects even when nothing came in: the results shown, the same
            // still, stay good to act on (after a cancel).
            if (_found == found && results.SequenceEqual(before))
            {
                _found = found with { Version = version };
            }
        }
        var hits = Ticked(results);
        if (_session != s || await ask(s, hits) is not { } asked || _session != s)
        {
            return "";
        }
        var plan = await Task.Run(asked.Plan);
        if (plan.Empty)
        {
            return string.Join("\n", BulkSummary.Left(plan).Prepend(Lang.T("bulk.msg.nothing")));
        }
        if (!await Confirm(BulkSummary.Of(plan, asked.Question(plan), s.IsLive) + note) || _session != s)
        {
            return "";
        }
        if (!plan.Current(s.World, s.Edits))
        {
            string stale = Lang.T("bulk.msg.stale");
            await ShowChanged(s, stale);
            return stale;
        }
        string label = asked.Label(plan);
        s.CommitWorld(label, plan.Remove, plan.Add);
        string done = Lang.T(s.IsLive ? "bulk.msg.doneLive" : "bulk.msg.done", label);
        // The buttons stay off until the results shown are those of now.
        await ShowChanged(s, done);
        return done;
    }

    /// <summary>
    /// Whether the results are of the world as it is. If not (an undo, an edit, the world read again), they are searched
    /// again and the player told to look at them first: a tick was put on what was there then.
    /// </summary>
    private async Task<bool> Fresh(WorldSession s, FoundIn found)
    {
        if (s.World == found.World && s.Edits.ObjectsVersion == found.Version)
        {
            return true;
        }
        await Search();
        BulkInfo.Text = Lang.T("bulk.msg.stale");
        return false;
    }

    /// <summary>
    /// Live: what players changed in the results' zones since they were read, taken into the world, so a chest is changed
    /// as it is now and not as it was.
    /// </summary>
    /// <returns>A line for the summary when the server's plugin cannot tell (one from before 1.17.0); else "".</returns>
    private static async Task<string> ReadGame(WorldSession s, List<WorldSearch.Hit> hits)
    {
        try
        {
            foreach (var zones in hits.Select(h => ChunkMath.SectorOf(h.X, h.Z)).Distinct().Chunk(ZonesAtOnce))
            {
                if (await s.FetchGame(zones) is { } fetched && s.MergeGame(fetched) == null)
                {
                    throw new InvalidOperationException(Lang.T("bulk.error.busy"));
                }
            }
            return "";
        }
        catch (InvalidOperationException ex) when (ex.Message.Contains("too old", StringComparison.Ordinal))
        {
            Log.CaughtBrief(ex, "reading what the game changed before a bulk change");
            return "\n\n" + Lang.T("bulk.sum.oldPlugin");
        }
    }

    /// <summary>The objects of some results, each once.</summary>
    private static List<int> Ids(List<WorldSearch.Hit> hits) => [.. hits.Select(h => h.Id).Distinct()];

    /// <summary>The items of an items search's results, by the container that holds them (those the game's files do not name left out).</summary>
    private static Dictionary<int, HashSet<string>> ItemsOf(List<WorldSearch.Hit> hits) =>
        hits.Where(h => h.Item != null).GroupBy(h => h.Id).ToDictionary(g => g.Key, g => g.Select(h => h.Item!).ToHashSet(StringComparer.Ordinal));

    /// <summary>The items' names, the first few when there are many.</summary>
    private static string NamesOf(Dictionary<int, HashSet<string>> items)
    {
        var names = items.Values.SelectMany(n => n).Distinct().Order(StringComparer.OrdinalIgnoreCase).ToList();
        return string.Join(", ", names.Count > 4 ? names.Take(4).Append(Lang.T("map.msg.more", names.Count - 4)) : names);
    }
}
