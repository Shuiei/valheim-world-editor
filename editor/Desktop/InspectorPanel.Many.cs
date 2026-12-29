using Avalonia.Controls;
using Avalonia.Media;
using TerrainEditor.App;
using TerrainEditor.Save;
using TerrainEditor.Terrain;

namespace TerrainEditor.Desktop;

/// <summary>
/// The Inspector on several objects: the values they share, "mixed" where they differ, and the shortcuts (repair, fill
/// fuel, change builder). A change goes to all of them that have the value, as one undo step.
/// </summary>
public sealed partial class InspectorPanel
{
    /// <summary>The things shown when they are several (indices into the scene's things); null with one, or closed.</summary>
    internal IReadOnlyList<int>? Many { get; private set; }

    /// <summary>The area the several things are of.</summary>
    private WorldScene? _manyIn;

    /// <summary>Gives pieces their full health back.</summary>
    internal Button RepairButton { get; } = new() { Content = Lang.T("inspect.label.repair"), FontSize = 12 };
    /// <summary>Fills fires, torches and smelters.</summary>
    internal Button FuelButton { get; } = new() { Content = Lang.T("inspect.label.fillFuel"), FontSize = 12 };
    /// <summary>Makes the pieces another player's.</summary>
    internal Button BuilderButton { get; } = new() { Content = Lang.T("inspect.label.builder"), FontSize = 12 };
    /// <summary>The shortcuts, shown with several objects.</summary>
    internal StackPanel ManyBox { get; } = new() { Spacing = 4, IsVisible = false };

    /// <summary>After a change of several objects: the ones shown now, the copies in the place of those changed (to select them).</summary>
    public event Action<IReadOnlyCollection<int>>? ManyReplaced;

    /// <summary>Asks for the player the pieces are to be built by (id, and name when known); null: cancelled. The window sets it.</summary>
    internal Func<Task<(long Id, string? Name)?>> AskBuilder { get; set; } = () => Task.FromResult<(long, string?)?>(null);

    /// <summary>Where the documentation speaks of what is shown: one object, or several.</summary>
    internal HelpTarget Topic => Many != null ? HelpTopics.InspectorMany : HelpTopics.Inspector;

    /// <summary>Wires the shortcuts.</summary>
    private void WireMany()
    {
        RepairButton.Tip("inspect.repair").Click += (_, _) => ChangeMany(BulkEdits.Repair, n => Said.Of("inspect.undo.repaired", n));
        FuelButton.Tip("inspect.fillFuel").Click += (_, _) => ChangeMany(BulkEdits.FillFuel, n => Said.Of("inspect.undo.filled", n));
        BuilderButton.Tip("inspect.builder").Click += async (_, _) => await ChangeBuilder();
        ManyBox.Children.Add(new WrapPanel { ItemSpacing = 4, LineSpacing = 4, Children = { RepairButton, FuelButton, BuilderButton } });
        ManyBox.Children.Add(new TextBlock { Text = Lang.T("inspect.hint.many"), FontSize = 11, Foreground = Ui.Muted, TextWrapping = TextWrapping.Wrap });
    }

    /// <summary>Whether these things are the ones shown.</summary>
    /// <param name="things">Indices into the scene's things.</param>
    internal bool Shows(IReadOnlyCollection<int> things) =>
        Many is { } many ? many.Count == things.Count && many.All(things.Contains) : things.Count == 1 && things.First() == Index;

    /// <summary>
    /// Opens on several things of the scene, runestones left out (the game makes them again from its own data); on the
    /// one left when there is one.
    /// </summary>
    /// <param name="things">Indices into the scene's things.</param>
    /// <returns>False when there is nothing to show.</returns>
    public bool OpenMany(IReadOnlyCollection<int> things)
    {
        if (_session() is not { Scene.World: not null } s)
        {
            return false;
        }
        var many = things.Where(i => i >= 0 && i < s.Scene.Things.Count && s.Scene.Things[i] is { Gone: false, Runestone: false }).Order().ToList();
        if (many.Count < 2)
        {
            return many.Count == 1 && Open(many[0]);
        }
        Index = null;
        _z = null;
        _bytes = null;
        Items = null;
        Stand = null;
        Many = many;
        _manyIn = s.Scene;
        ResetMany();
        Card.IsVisible = true;
        return true;
    }

    /// <summary>The several objects' ids, those gone since left out.</summary>
    private static Dictionary<int, int> IdsOf(EditSession s, IReadOnlyList<int> many) =>
        many.Where(i => !s.Scene.Things[i].Gone).GroupBy(i => s.Scene.Things[i].Id).ToDictionary(g => g.Key, g => g.First());

    /// <summary>
    /// After a change of the area: closes when the object shown is gone (its change undone), and shows the ones left
    /// when some of several are.
    /// </summary>
    internal void DropGone()
    {
        if (!IsOpen || _session() is not { } s)
        {
            return;
        }
        bool Gone(int i) => i >= s.Scene.Things.Count || s.Scene.Things[i].Gone;
        if (Many is { } many ? many.Any(Gone) && !OpenMany([.. many.Where(i => !Gone(i))]) : Index is { } one && Gone(one))
        {
            Close();
        }
    }

    /// <summary>Back to the values the several objects have, nothing changed.</summary>
    private void ResetMany()
    {
        if (Many is not { } many || Current() is not { } s)
        {
            return;
        }
        var ids = IdsOf(s, many);
        FieldList = [.. BulkEdits.Shared(s.Scene.World!, s.Edits, ids.Keys).Select(v => new Field
        {
            Section = v.Section,
            Key = v.Key,
            Name = ZdoKeys.NameOf(v.Key),
            Value = v.Value ?? "",
            Now = v.Value ?? "",
            Mixed = v.Value == null,
            Note = NoteOf(v, ids.Count),
        })];
        Added.Clear();
        Render();
    }

    /// <summary>Under a value of several objects: what a hash names, and how many have it when not all do.</summary>
    /// <param name="v">The value.</param>
    /// <param name="all">How many objects are shown.</param>
    private static string? NoteOf(BulkEdits.SharedValue v, int all)
    {
        string? name = v.Section == "ints" && int.TryParse(v.Value, System.Globalization.CultureInfo.InvariantCulture, out int hash) ? PrefabCatalog.NameOf(hash) : null;
        string? some = v.Count < all ? Lang.T("inspect.haveIt", v.Count, all) : null;
        return name != null && some != null ? $"{name} · {some}" : name ?? some;
    }

    /// <summary>The card's head with several objects: how many, and of which kinds.</summary>
    private void RenderMany()
    {
        ItemsBox.Children.Clear();
        if (Many is not { } many || Current() is not { } s)
        {
            return;
        }
        _title.Text = Lang.T("inspect.head.many", many.Count);
        var kinds = many.GroupBy(i => s.Scene.Things[i].Prefab).OrderByDescending(g => g.Count()).ToList();
        var named = kinds.Take(6).Select(g => Lang.T("map.msg.count", g.Count(), PrefabCatalog.DisplayName(g.Key) ?? Lang.T("inspect.prefab", g.Key)));
        _where.Text = string.Join(" · ", kinds.Count > 6 ? named.Append(Lang.T("map.msg.more", kinds.Count - 6)) : named);
    }

    /// <summary>The session, when its area is still the one the several things are of.</summary>
    private EditSession? Current() => _session() is { Scene.World: not null } s && s.Scene == _manyIn ? s : null;

    /// <summary>Writes the values typed to all the objects: those in the list to the ones that have them, those added to all.</summary>
    internal void ApplyMany()
    {
        var changes = new List<BulkEdits.ValueChange>();
        foreach (var f in FieldList.Where(f => (f.Removed || f.Edited) && !IsReadOnly(f.Key)))
        {
            changes.Add(new BulkEdits.ValueChange(f.Section, f.Key, f.Removed ? null : f.Now));
        }
        foreach (var (section, key, value) in Added.Where(a => !ReadOnlyKey(a.Key)))
        {
            changes.Add(new BulkEdits.ValueChange(section, ZdoKeys.Parse(key), value, Everywhere: true));
        }
        if (changes.Find(c => c.Value != null && !ZdoData.Valid(c.Section, c.Value)) is { } bad)
        {
            Message?.Invoke(Said.Of("inspect.msg.badValue", bad.Value!, NameOf(bad.Key)));
            return;
        }
        ChangeMany(BulkEdits.SetValues(changes), n => Said.Of("inspect.undo.manyEdited", n));
    }

    /// <summary>Change builder: asks for the player, then makes the pieces theirs.</summary>
    internal async Task ChangeBuilder()
    {
        if (await AskBuilder() is var (id, name))
        {
            ChangeMany(BulkEdits.SetBuilder(id, name), n => Said.Of("inspect.undo.builder", n));
        }
    }

    /// <summary>
    /// Changes the several objects as they are now, in one undo step, says how many changed and how many were left and
    /// why, and shows the copies in their place.
    /// </summary>
    /// <param name="change">The change.</param>
    /// <param name="done">What was done to how many objects: the history's name for it, and the message.</param>
    private void ChangeMany(BulkEdits.Change change, Func<int, Said> done)
    {
        if (Many is not { } many)
        {
            return;
        }
        if (Current() is not { } s)
        {
            Message?.Invoke(Said.Of("inspect.msg.manyNotInArea"));
            Close();
            return;
        }
        var ids = IdsOf(s, many);
        BulkPlan plan;
        try
        {
            plan = BulkEdits.Edit(s.Scene.World!, s.Edits, s.Scene.Owner?.InGame, ids.Keys, change);
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            Log.Caught(ex, "reading several objects to change them");
            Message?.Invoke(Said.Of("inspect.msg.cannotReadNow", ex.Message));
            return;
        }
        var left = plan.Skipped.OrderBy(k => k.Key).Select(k => BulkSummary.Why(k.Key, k.Value)).ToList();
        var leftSaid = left.Count > 0 ? Said.Of("inspect.msg.left", Said.Join("; ", left)) : Said.Empty;
        if (plan.Empty)
        {
            Message?.Invoke(Said.Of("inspect.msg.manyNothing") + leftSaid);
            return;
        }
        var said = done(plan.Remove.Count);
        var remove = plan.Remove.ConvertAll(id => ids[id]);
        var copies = s.Commit(said.Shown, null, remove, [.. plan.Add.Select((n, i) => (n, s.Scene.Things[remove[i]].Piece))]);
        Message?.Invoke(Said.Of("inspect.msg.manyChanged", said) + leftSaid);
        var gone = remove.ToHashSet();
        List<int> now = [.. ids.Values.Where(i => !gone.Contains(i)), .. copies];
        OpenMany(now);
        ManyReplaced?.Invoke(now);
    }
}
