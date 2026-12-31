namespace TerrainEditor.Desktop;

// Objects whose prefab gets a name while they are shown (the installed mods' pieces are read after a world opens): only
// their groups are made again, with their models and kinds.
public sealed partial class GlView
{
    /// <summary>Prefabs may have got names since the area was shown.</summary>
    private volatile bool _namesChanged;

    /// <summary>
    /// Prefabs may have got names, or others, since the area was shown: at the next frame the objects of those that did are
    /// drawn as their models. The others stay as they are.
    /// </summary>
    internal void NamesChanged()
    {
        _namesChanged = true;
        Wake();
    }

    /// <summary>Tests (headless, so nothing is drawn): what the next frame would do of <see cref="NamesChanged"/>.</summary>
    internal void ReadNames()
    {
        if (Scene is { } s)
        {
            RenewNamed(s);
        }
    }

    /// <summary>Makes the groups again whose prefab's name is not the one they were made with (drawing thread).</summary>
    /// <param name="s">The area shown.</param>
    private void RenewNamed(WorldScene s)
    {
        List<Group> old;
        lock (_groups)
        {
            old = [.. _groups.Values.Where(g => NameOf(g.Key.Prefab) != g.Name)];
            foreach (var g in old)
            {
                Renew(g);
            }
        }
        if (old.Count == 0)
        {
            return;
        }
        foreach (var (b, _) in old.SelectMany(g => g.Batches))
        {
            _own.DeleteVertexArray(b.Vao);
            _own.DeleteBuffer(b.InstanceVbo);
        }
        var gone = old.SelectMany(g => g.Batches).Select(b => b.Batch).ToHashSet();
        _batches.RemoveAll(gone.Contains);
        SendKindCounts(s);
        _lampsStale = true;
        _selectionDirty = true;
        _overlaysDirty = true;
        _spawnsDirty = true;
    }

    /// <summary>Puts a new group in a group's place, with its things, and reads its model.</summary>
    private void Renew(Group old)
    {
        var g = _groups[old.Key] = NewGroup(old.Key);
        g.Things.AddRange(old.Things);
        g.Members.UnionWith(old.Members);
        lock (_dirtyGroups)
        {
            _dirtyGroups.Remove(old);
        }
        lock (_objLock)
        {
            foreach (int i in g.Things)
            {
                _kinds[i] = g.Kind;
            }
        }
        // (One whose model was not there yet is still counted as being read: its place is this one's.)
        if (old.Ready)
        {
            Interlocked.Increment(ref _pending);
        }
        Load(g);
    }
}
