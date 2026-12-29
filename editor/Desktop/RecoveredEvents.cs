using TerrainEditor.Editing;
using TerrainEditor.Save;

namespace TerrainEditor.Desktop;

/// <summary>
/// The persistent events of work kept against a crash, for the world opened again. An event the editor had started or
/// stopped and saved is the world's own now: it is no longer asked for, and where it was undone after that save (or a
/// step can undo it), the opposite is asked for instead, on the event the world has.
/// </summary>
/// <param name="active">The world's active events.</param>
/// <param name="kept">What was kept.</param>
internal sealed class RecoveredEvents(IReadOnlyList<ActiveEvent> active, RecoveryFile.Contents kept)
{
    /// <summary>The events the last save had.</summary>
    private readonly HashSet<EventEdit> _saved = [.. kept.Edits.SavedEvents];

    /// <summary>The opposite of each saved one looked up so far; null: the world does not need any.</summary>
    private readonly Dictionary<EventEdit, EventEdit?> _opposite = [];

    /// <summary>The next id for an event started again: below every one kept.</summary>
    private int _next = kept.Edits.Events.Concat(kept.Edits.SavedEvents)
        .Concat(kept.History.Undo.Concat(kept.History.Redo).SelectMany(c => c.Events.Select(e => e.Edit))).Select(e => e.Id).Append(0).Min() - 1;

    /// <summary>The events to ask for: those not saved, and the opposite of those saved and undone since.</summary>
    public IEnumerable<EventEdit> Pending()
    {
        var asked = kept.Edits.Events.ToHashSet();
        return asked.Where(e => !_saved.Contains(e)).Concat(_saved.Where(e => !asked.Contains(e)).Select(Opposite).OfType<EventEdit>());
    }

    /// <summary>The history with its steps' events as they are asked for now.</summary>
    public EditSession.Kept In(EditSession.Kept k)
    {
        if (_saved.Count == 0)
        {
            return k;
        }
        var map = new Dictionary<EditSession.Change, EditSession.Change>();
        // Oldest first, so a removal finds the step it took out.
        foreach (var c in k.Undo.Concat(Enumerable.Reverse(k.Redo)))
        {
            map[c] = c with
            {
                Events = [.. c.Events.Select(e => !_saved.Contains(e.Edit) ? e : (Edit: Opposite(e.Edit)!, Before: !e.Before, After: !e.After)).Where(e => e.Edit != null)],
                RevertOf = c.RevertOf != null && map.TryGetValue(c.RevertOf, out var was) ? was : null,
            };
        }
        return k with
        {
            Undo = [.. k.Undo.Select(c => map[c])],
            Redo = [.. k.Redo.Select(c => map[c])],
            Ids = k.Ids.ToDictionary(p => map[p.Key], p => p.Value),
            Frames = k.Frames?.ToDictionary(p => map[p.Key], p => p.Value),
        };
    }

    /// <summary>
    /// What takes back an event saved: the stop of the one started, found in the world by its kind and place, or a new
    /// start of the one stopped. Null when it is not there (or there again): somebody did it since.
    /// </summary>
    private EventEdit? Opposite(EventEdit e)
    {
        if (!_opposite.TryGetValue(e, out var o))
        {
            var there = active.FirstOrDefault(a => a.Source == e.Source && a.Position == e.Position && a.Radius == e.Radius);
            o = !e.Stop ? there == null ? null : e with { Id = there.Id, Stop = true }
                : there == null ? e with { Id = _next--, Stop = false }
                : null;
            _opposite[e] = o;
        }
        return o;
    }
}
