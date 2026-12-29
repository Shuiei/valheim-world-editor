
namespace TerrainEditor.Desktop;

/// <summary>
/// One undo or redo step: the ground, things and zone resets put as the step had them.
/// </summary>
public sealed partial class EditSession
{
    /// <summary>
    /// Undo or redo: moves the last change of one list to the other and puts its ground points, things and zone resets
    /// as they were before it (after: false) or after it (after: true).
    /// </summary>
    /// <param name="from">The list the change is taken from.</param>
    /// <param name="to">The list it goes to.</param>
    /// <param name="after">Puts things as they were after it (redo), else before (undo).</param>
    /// <param name="tell">Raises Changed and EditMade (false: the caller does, once for several steps).</param>
    /// <returns>False during a stroke or when the list is empty.</returns>
    private bool Step(List<Change> from, List<Change> to, bool after, bool tell = true)
    {
        Interlocked.Increment(ref _generation);
        Change c;
        List<int> also;
        lock (_lock)
        {
            if (_stroke != null || from.Count == 0)
            {
                return false;
            }
            c = from[^1];
            from.RemoveAt(from.Count - 1);
            var v = after ? c.After : c.Before;
            int x0 = int.MaxValue, z0 = int.MaxValue, x1 = 0, z1 = 0;
            for (int k = 0; k < c.Points.Length; k++)
            {
                int p = c.Points[k];
                Ground.Level[p] = v.Level[k];
                Ground.Smooth[p] = v.Smooth[k];
                Ground.Mod[p] = v.Mod[k];
                Ground.Lift[p] = v.Lift[k];
                Array.Copy(v.Paint, k * 4, Ground.Paint, p * 4, 4);
                Ground.PMod[p] = v.PMod[k];
                int gx = p % Ground.W, gz = p / Ground.W;
                x0 = Math.Min(x0, gx); z0 = Math.Min(z0, gz); x1 = Math.Max(x1, gx); z1 = Math.Max(z1, gz);
            }
            to.Add(c);
            if (c.Points.Length > 0)
            {
                Touch((x0 - 1, z0 - 1, x1 + 1, z1 + 1));
            }
            Send(c.Zones);
            SetGone(c.Things.Select(t => (t.Index, after ? t.After : t.Before)));
            also = SetHiddenGone(c.Hidden.Select(t => (t.Id, after ? t.After : t.Before)));
            SetResets(c.Resets, after);
            SetEvents(c.Events, after);
            c.RevertOf?.Removed = after;
        }
        if (c.Things.Length + also.Count > 0)
        {
            Notify(c.Things.Select(t => t.Index).Concat(also));
        }
        if (tell)
        {
            Edited();
        }
        return true;
    }

    /// <summary>
    /// The objects the steps made after <paramref name="c"/> that are still in (not taken out) took away: moved, changed
    /// or deleted them, as things of this area or by their id (<see cref="Change.Hidden"/>), here or in a step kept
    /// aside. An object gone without a step (removed in the game, TakeGameChanges) is not among them. Under the lock.
    /// </summary>
    /// <param name="c">The change about to be taken out.</param>
    /// <returns>Their ids.</returns>
    private HashSet<int> TakenAfter(Change c)
    {
        // The steps made here since the last import get their order first, in their own.
        foreach (var u in _undo)
        {
            OrderOf(u);
        }
        long order = OrderOf(c);
        var taken = new HashSet<int>();
        foreach (var l in _undo.Where(l => !l.Removed && OrderOf(l) > order))
        {
            taken.UnionWith(l.Things.Where(t => t.After).Select(t => Scene.Things[t.Index].Id));
            taken.UnionWith(l.Hidden.Where(h => h.After).Select(h => h.Id));
        }
        foreach (var (l, _, ids) in _shelvedUndo.Where(s => !s.Change.Removed && OrderOf(s.Change) > order))
        {
            taken.UnionWith(ids.Where((_, n) => l.Things[n].After));
            taken.UnionWith(l.Hidden.Where(h => h.After).Select(h => h.Id));
        }
        return taken;
    }
}
