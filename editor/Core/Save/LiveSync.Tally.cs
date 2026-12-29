using TerrainEditor.App;

namespace TerrainEditor.Save;

public sealed partial class LiveSync
{
    /// <summary>What the game did with one call or several.</summary>
    /// <param name="Calls">How many calls it answered.</param>
    /// <param name="Destroyed">Objects it destroyed.</param>
    /// <param name="Created">Objects it made.</param>
    /// <param name="Moved">Objects moved under their own id.</param>
    /// <param name="Remade">Moved objects it made again where they go, a player being near.</param>
    /// <param name="Changed">Objects whose data it changed.</param>
    /// <param name="Refound">Objects found again under another id.</param>
    /// <param name="Missing">Objects it no longer had.</param>
    /// <param name="Skipped">New objects of kinds the editor cannot write, left out.</param>
    private readonly record struct Tally(int Calls, int Destroyed, int Created, int Moved, int Remade, int Changed, int Refound, int Missing, IReadOnlyList<string> Skipped)
    {
        /// <summary>Nothing yet.</summary>
        public Tally() : this(0, 0, 0, 0, 0, 0, 0, 0, [])
        {
        }

        /// <summary>What two did together.</summary>
        public static Tally operator +(Tally a, Tally b) => new(a.Calls + b.Calls, a.Destroyed + b.Destroyed, a.Created + b.Created, a.Moved + b.Moved,
            a.Remade + b.Remade, a.Changed + b.Changed, a.Refound + b.Refound, a.Missing + b.Missing, [.. a.Skipped, .. b.Skipped]);
    }

    /// <summary>What the game did, in one line for the user, in both languages.</summary>
    private static Said Told(Tally t)
    {
        List<Said> said = [Said.Of("live.removed", t.Destroyed), Said.Of("live.created", t.Created)];
        if (t.Moved + t.Remade > 0)
        {
            said.Add(t.Remade > 0 ? Said.Of("live.movedRemade", t.Moved, t.Remade) : Said.Of("live.moved", t.Moved));
        }
        if (t.Changed > 0)
        {
            said.Add(Said.Of("live.changed", t.Changed));
        }
        var msg = Said.Join(", ", said);
        if (t.Refound > 0)
        {
            msg += Said.Of("live.refound", t.Refound);
        }
        return Said.Join(", ",
        [
            msg,
            t.Missing > 0 ? Said.Of("live.gone", t.Missing) : Said.Empty,
            t.Skipped.Count > 0 ? Said.Of("live.skipped", t.Skipped.Count, t.Skipped[0]) : Said.Empty,
        ]);
    }
}
