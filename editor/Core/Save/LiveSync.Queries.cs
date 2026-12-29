using TerrainEditor.Editing;

namespace TerrainEditor.Save;

public sealed partial class LiveSync
{
    /// <summary>Whether the game has this new object already (it was sent and accepted).</summary>
    public bool IsLive(int id)
    {
        lock (_lock)
        {
            return _liveIds.ContainsKey(id);
        }
    }

    /// <summary>
    /// What a changed object's copy comes from, so that applied live it changes the game's object in place: the object
    /// itself when it is the world's own or one of the editor's the game already has; for one the editor added that the
    /// game does not have yet (the copy an earlier change made, not applied), what that came from, as a moved copy's
    /// source is (the copy itself when it came from nothing: one made in the editor).
    /// </summary>
    /// <param name="edits">The editor's edits.</param>
    /// <param name="id">The changed object's id.</param>
    public int SourceOf(EditStore edits, int id) =>
        id >= 0 || IsLive(id) || edits.FindAdded(id)?.SourceId is not int source ? id : source;

    /// <summary>Whether the game no longer has this object because the editor removed it (applied).</summary>
    public bool IsDestroyed(int id)
    {
        lock (_lock)
        {
            return _destroyed.Contains(id);
        }
    }

    /// <summary>A copy of the world's objects the game no longer has because the editor removed them (applied).</summary>
    public HashSet<int> Destroyed
    {
        get
        {
            lock (_lock)
            {
                return [.. _destroyed];
            }
        }
    }

    /// <summary>
    /// The game removed an object the editor made (a player picked or destroyed it): no longer the editor's to remove
    /// or to count.
    /// </summary>
    public void Forget(int id)
    {
        lock (_lock)
        {
            DropLive(id);
            ForgetMovesTo(id);
        }
    }

    /// <summary>Drops the moves made to an object: a copy the game removed is no longer one the editor moved.</summary>
    private void ForgetMovesTo(int id)
    {
        foreach (int source in _movedTo.Where(m => m.Value == id).Select(m => m.Key).ToList())
        {
            _movedTo.Remove(source);
            _dataChanged.Remove(source);
        }
    }
}
