using TerrainEditor.App;
using TerrainEditor.Editing;
using TerrainEditor.Save;

namespace TerrainEditor.Desktop;

/// <summary>
/// Objects changed with the history by their id, not as the scene's things: those the scene does not hold (mods' data
/// holders, ModManifests.IsData), and those of a change made across the whole world from the map
/// (<see cref="WorldSession.CommitWorld"/>), wherever they are.
/// </summary>
public sealed partial class EditSession
{
    /// <summary>
    /// One undo step that takes things and hidden objects away and adds new ones of both, as a mod's tool's edit does
    /// (IToolContext.Commit). Nothing goes on the history when it changes nothing.
    /// </summary>
    /// <param name="label">The history's name for the step.</param>
    /// <param name="remove">Things to take away, indices into the scene's things.</param>
    /// <param name="add">New objects shown as things (Piece: a player-built piece).</param>
    /// <param name="removeHidden">Hidden objects to take away, by object id (gone or unknown ones are skipped).</param>
    /// <param name="addHidden">New hidden objects (their ids are given here).</param>
    /// <param name="events">Persistent events started or stopped, with their state before and after.</param>
    /// <returns>The indices of the things added.</returns>
    public List<int> CommitObjects(string label, IReadOnlyCollection<int> remove, IReadOnlyList<(NewObject Object, bool Piece)> add,
        IReadOnlyCollection<int> removeHidden, IReadOnlyList<NewObject> addHidden, (EventEdit Edit, bool Before, bool After)[]? events = null) =>
        Commit(label, null, remove, add, null, removeHidden, addHidden, events);

    /// <summary>
    /// The hidden objects a step takes away (those still there) and adds (given their ids), each with whether it is
    /// gone before and after the step; and the new ones, for the edit store.
    /// </summary>
    private (List<(int Id, bool Before, bool After)> Hidden, List<NewObject> Added) ChangeHidden(IReadOnlyCollection<int> remove, IReadOnlyList<NewObject> add)
    {
        var hidden = new List<(int Id, bool Before, bool After)>();
        foreach (int id in remove.Distinct().Where(id => !Edits.IsGone(id) && !Scene.World.Vanished.Contains(id)))
        {
            hidden.Add((id, false, true));
        }
        var added = add.Select(o => o with { Id = Scene.Owner?.NextId() ?? _nextId-- }).ToList();
        hidden.AddRange(added.Select(o => (o.Id, true, false)));
        return (hidden, added);
    }

    /// <summary>
    /// Takes objects away or brings them back by id, in the edit store (one added in this session goes to its trash);
    /// objects removed in the game since are left alone, as SetGone leaves things. Those the scene shows go and come
    /// back there too, and one coming back inside the area that the scene lacks joins it: a change made from the map
    /// (<see cref="WorldSession.CommitWorld"/>) can take objects of any area.
    /// </summary>
    /// <param name="objects">The objects, each with whether it is gone.</param>
    /// <returns>The things changed or joined, indices into the scene's things (to give to <see cref="Notify"/>).</returns>
    internal List<int> SetHiddenGone(IEnumerable<(int Id, bool Gone)> objects)
    {
        var set = SetGoneById(Scene.World, Edits, objects);
        var changed = new List<int>();
        if (set.Count == 0)
        {
            return changed;
        }
        var list = Scene.Things;
        lock (list)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (set.Remove(list[i].Id, out bool gone) && list[i].Gone != gone)
                {
                    list[i] = list[i] with { Gone = gone };
                    changed.Add(i);
                }
            }
        }
        // Those left are not in the scene: the ones back inside the area join it.
        var back = set.Where(o => !o.Value && ShownHere(o.Key)).Select(o => o.Key).ToList();
        if (back.Count > 0)
        {
            var found = WorldScene.FindThings(Scene.World, Edits, back);
            lock (list)
            {
                foreach (int id in back.Where(found.ContainsKey))
                {
                    changed.Add(list.Count);
                    list.Add(found[id]);
                }
            }
        }
        return changed;
    }

    /// <summary>
    /// Takes objects away or brings them back by id in an edit store; those removed in the game since are left alone.
    /// </summary>
    /// <param name="world">The world the ids are of.</param>
    /// <param name="edits">The edit store.</param>
    /// <param name="objects">The objects, each with whether it is gone.</param>
    /// <returns>Those set, by id, with whether they are gone.</returns>
    internal static Dictionary<int, bool> SetGoneById(WorldSave world, EditStore edits, IEnumerable<(int Id, bool Gone)> objects)
    {
        var set = new Dictionary<int, bool>();
        foreach (var (id, gone) in objects)
        {
            if (!(id >= 0 && world.Vanished.Contains(id)))
            {
                set[id] = gone;
            }
        }
        // Only when there are some: each call counts as a change of the objects (EditStore.ObjectsVersion), and a ground
        // stroke, which has none, must not have what was found among them (the locations drawn, a search) found again.
        foreach (var some in set.GroupBy(o => o.Value))
        {
            edits.SetDeleted([.. some.Select(o => o.Key)], some.Key);
        }
        return set;
    }

    /// <summary>
    /// Whether an object belongs in this scene's things: inside the area, and of a kind it shows (not a mod's data
    /// holder nor a location's own object, as <see cref="WorldScene.ReadThings"/> leaves them out).
    /// </summary>
    /// <param name="id">The object's id.</param>
    private bool ShownHere(int id)
    {
        if (id >= 0)
        {
            var refs = Scene.World.ObjectRefs;
            return id < refs.Count && InsideArea(refs[id].Position) && !ModManifests.IsData(refs[id].Prefab);
        }
        return Edits.FindAdded(id) is { } n && InsideArea(n.Position) && n.Prefab != WorldSave.LocationProxyPrefab && !ModManifests.IsData(n.Prefab);
    }
}
