using TerrainEditor.Editing;

namespace TerrainEditor.Desktop;

/// <summary>
/// Changes made across the whole world with no area open (the map's search results), and undoing them from the map: one
/// step each, holding its objects by id (<see cref="EditSession.Change.Hidden"/>), so it can be undone in any area too.
/// </summary>
public sealed partial class WorldSession
{
    /// <summary>
    /// Takes objects away and adds new ones anywhere in the world as one undo step, on the open area's history when
    /// there is one, else on the world's. Nothing goes on the history when it changes nothing.
    /// </summary>
    /// <param name="label">The history's name for the step.</param>
    /// <param name="remove">Objects to take away, by id (gone ones and those the game removed are skipped).</param>
    /// <param name="add">New objects (their ids are given here).</param>
    /// <returns>Whether anything changed.</returns>
    public bool CommitWorld(string label, IReadOnlyCollection<int> remove, IReadOnlyList<NewObject> add)
    {
        if (Area is { } area)
        {
            int before = area.Generation;
            area.CommitObjects(label, [], [], remove, add);
            return area.Generation != before;
        }
        var hidden = remove.Distinct().Where(id => !Edits.IsGone(id) && !World.Vanished.Contains(id))
            .Select(id => (Id: id, Before: false, After: true)).ToList();
        var added = add.Select(o => o with { Id = NextId() }).ToList();
        hidden.AddRange(added.Select(o => (o.Id, true, false)));
        if (hidden.Count == 0)
        {
            return false;
        }
        if (added.Count > 0)
        {
            Edits.AddObjects(added);
        }
        EditSession.SetGoneById(World, Edits, hidden.Where(h => h.After).Select(h => (h.Id, true)));
        var step = new EditSession.Change(EditSession.Labelled(label), [], NoGround, NoGround, []) { Hidden = [.. hidden] };
        var k = History ?? new EditSession.Kept([], [], 0, 0, 1, 0, 0, []);
        // Lists of its own: the history on its way to the disk (HistoryFile.WriteLater) or an area has the others.
        var ids = k.Undo.ToDictionary(c => c, c => k.Ids[c]);
        ids[step] = [];
        History = k with { Undo = [.. k.Undo, step], Redo = [], Ids = ids };
        return true;
    }

    /// <summary>The values of no ground point, for steps that change objects only.</summary>
    private static readonly Ground.State NoGround = new([], [], [], [], [], []);

    /// <summary>
    /// The step the map's Undo takes back: the last one that can be undone anywhere
    /// (<see cref="EditSession.Change.Anywhere"/>) and whose objects no later step changed again; null when there is
    /// none, or an area is open (its own Undo has it).
    /// </summary>
    public EditSession.Change? NextUndo => Area == null && History is { } k ? NextAnywhere(k, k.Undo) : null;

    /// <summary>The step the map's Redo does again, likewise.</summary>
    public EditSession.Change? NextRedo => Area == null && History is { } k ? NextAnywhere(k, k.Redo) : null;

    /// <summary>
    /// The last step of a list that can be moved to the other from the map: the steps after it that cannot stay as they
    /// are, so it must share no object with them.
    /// </summary>
    private static EditSession.Change? NextAnywhere(EditSession.Kept k, List<EditSession.Change> list)
    {
        var passed = new HashSet<int>();
        for (int n = list.Count - 1; n >= 0; n--)
        {
            var c = list[n];
            int[] ids = k.ObjectsOf(c);
            if (c.Anywhere && !ids.Any(passed.Contains))
            {
                return c;
            }
            passed.UnionWith(ids);
        }
        return null;
    }

    /// <summary>Undoes <see cref="NextUndo"/>.</summary>
    /// <returns>The step undone; null when there was none.</returns>
    public EditSession.Change? UndoWorld() => StepWorld(NextUndo, after: false);

    /// <summary>Redoes <see cref="NextRedo"/>.</summary>
    /// <returns>The step redone; null when there was none.</returns>
    public EditSession.Change? RedoWorld() => StepWorld(NextRedo, after: true);

    /// <summary>Puts a step's objects as they were after it (redo) or before it (undo), and the step on the other list.</summary>
    private EditSession.Change? StepWorld(EditSession.Change? c, bool after)
    {
        if (c == null || History is not { } k)
        {
            return null;
        }
        EditSession.SetGoneById(World, Edits, c.Hidden.Select(h => (h.Id, after ? h.After : h.Before)));
        c.RevertOf?.Removed = after;
        List<EditSession.Change> undo = [.. k.Undo.Where(u => u != c)], redo = [.. k.Redo.Where(r => r != c)];
        (after ? undo : redo).Add(c);
        History = k with { Undo = undo, Redo = redo };
        return c;
    }
}
