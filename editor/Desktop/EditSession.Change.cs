using TerrainEditor.App;
using TerrainEditor.Editing;

namespace TerrainEditor.Desktop;

/// <summary>
/// A change that can be undone: the ground points it changed, its things and zones, and what it says of itself.
/// </summary>
public sealed partial class EditSession
{
    /// <summary>
    /// A change that can be undone: the ground points it changed, before and after, and the things it took away or
    /// brought.
    /// </summary>
    /// <param name="Label">The name shown in the history and on Undo.</param>
    /// <param name="Points">The ground grid points it changed (indices, sorted).</param>
    /// <param name="Before">Those points' values before it, in the same order.</param>
    /// <param name="After">Those points' values after it.</param>
    /// <param name="Zones">The zones of the area it touched (sent to the edit store on undo and redo).</param>
    public sealed record Change(string Label, int[] Points, Ground.State Before, Ground.State After, List<(int X, int Z)> Zones)
    {
        /// <summary>
        /// The things it took away or brought: index into the scene's things, gone before and after.
        /// </summary>
        public (int Index, bool Before, bool After)[] Things { get; init; } = [];
        /// <summary>
        /// The objects it took away or brought by their id, gone before and after: those the scene does not hold as
        /// things (mods' data holders, ModManifests.IsData), and every object of a change made across the whole world
        /// from the map (<see cref="WorldSession.CommitWorld"/>). They hold in any area: a step with these alone can be
        /// undone everywhere.
        /// </summary>
        public (int Id, bool Before, bool After)[] Hidden { get; init; } = [];
        /// <summary>
        /// Zones marked for reset (on) or not.
        /// </summary>
        public (ZoneReset Reset, bool Before, bool After)[] Resets { get; init; } = [];
        /// <summary>
        /// Persistent events started or stopped (on) or not.
        /// </summary>
        public (EventEdit Edit, bool Before, bool After)[] Events { get; init; } = [];
        /// <summary>
        /// When it was made (local time).
        /// </summary>
        public DateTime Time { get; init; } = DateTime.Now;
        /// <summary>
        /// Taken out (History panel: Remove).
        /// </summary>
        public bool Removed { get; set; }
        /// <summary>
        /// For a removal, the change it takes out; null otherwise.
        /// </summary>
        public Change? RevertOf { get; init; }
        /// <summary>
        /// Live: already sent to the running game (Apply live); still undoable, which makes a new change.
        /// </summary>
        public bool Applied { get; set; }
        /// <summary>
        /// From an earlier session of the editor (HistoryFile): the world may have changed since.
        /// </summary>
        public bool Earlier { get; init; }

        /// <summary>
        /// Whether it changed objects alone: no ground, zones, resets or persistent events.
        /// </summary>
        public bool OnlyObjects => Points.Length == 0 && Zones.Count == 0 && Resets.Length == 0 && Events.Length == 0;

        /// <summary>
        /// Whether it can be undone and redone wherever the player is, the map included: it changed objects alone, all
        /// by their id (<see cref="Hidden"/>).
        /// </summary>
        public bool Anywhere => OnlyObjects && Things.Length == 0 && Hidden.Length > 0;

        /// <summary>
        /// About how much memory it holds: 64 bytes a ground point (its index, and six values before and after), a
        /// few for each thing, zone and reset (<see cref="KeepBytes"/>).
        /// </summary>
        public long Bytes => 64L * Points.Length + 8L * (Things.Length + Hidden.Length) + 8L * Zones.Count + 16L * Resets.Length + 48L * Events.Length;

        /// <summary>
        /// Whether it is this very change: a change is itself, not its values, since Removed and Applied are set after
        /// it is made while it keys the kept history's ids and frames (HistoryFile, Kept).
        /// </summary>
        public bool Equals(Change? other) => ReferenceEquals(this, other);

        /// <summary>The change's own hash, which setting Removed or Applied does not move.</summary>
        public override int GetHashCode() => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(this);

        /// <summary>
        /// A short line of what it did, like the web editor's history: "3 zones · 2 new · 1 removed · 1 zone reset".
        /// </summary>
        public string Describe()
        {
            var parts = new List<string>();
            if (Zones.Count > 0)
            {
                parts.Add(Zones.Count > 1 ? Lang.T("save.zones.many", Zones.Count) : Lang.T("save.zones.one", Zones.Count));
            }

            // A persistent event started counts as a new object, one stopped as one removed (as when saving).
            int added = Things.Count(t => t.Before && !t.After) + Hidden.Count(t => t.Before && !t.After) + Events.Count(e => e.After != e.Before && e.After != e.Edit.Stop);
            int removed = Things.Count(t => !t.Before && t.After) + Hidden.Count(t => !t.Before && t.After) + Events.Count(e => e.After != e.Before && e.After == e.Edit.Stop);
            if (added > 0)
            {
                parts.Add(Lang.T("history.change.new", added));
            }

            if (removed > 0)
            {
                parts.Add(Lang.T("history.change.removed", removed));
            }

            int resets = Resets.Select(r => (r.Reset.X, r.Reset.Z)).Distinct().Count();
            if (resets > 0)
            {
                parts.Add(Lang.T("save.count.resets", resets));
            }

            return string.Join(" · ", parts);
        }
    }
}
