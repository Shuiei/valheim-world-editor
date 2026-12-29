using TerrainEditor.Editing;
using TerrainEditor.Save;
using TerrainEditor.Terrain;

namespace TerrainEditor.Desktop;

internal static partial class RecoveryFile
{
    /// <summary>
    /// Everything a file holds, taken at one time on the window's thread and cheaply (the zones and steps are not
    /// copied: nothing writes into them), to be written by another.
    /// </summary>
    /// <param name="Header">What it says of itself.</param>
    /// <param name="World">The world the changes are made on.</param>
    /// <param name="Zones">The changed zones.</param>
    /// <param name="Edits">The objects, resets and events asked for.</param>
    /// <param name="Steps">The history's steps, the undo list's first.</param>
    /// <param name="UndoCount">How many of them are undo steps.</param>
    /// <param name="Plot">What the Workshop knows of its building; null for a world.</param>
    /// <param name="Kept">What earlier snapshots read already.</param>
    internal sealed record Snapshot(Header Header, WorldSave World, List<KeptZone> Zones, Asked Edits,
        List<(HistoryFile.KeptStep Step, (EventEdit Edit, bool Before, bool After)[] Events)> Steps, int UndoCount, Plot? Plot, Cache Kept) : IDisposable
    {
        /// <summary>Keeps a live world as it is until its objects are read (<see cref="WorldSave.Hold"/>).</summary>
        private readonly IDisposable _held = World.Hold();

        /// <summary>The world's settings changed; null: none are.</summary>
        public KeptSettings? Settings { get; init; }

        /// <summary>Lets the world go (again: only the first time counts).</summary>
        public void Dispose() => _held.Dispose();

        /// <summary>Reads the world's objects the file needs.</summary>
        public ObjectTable ReadObjects() => ObjectTable.Read(this);
    }

    /// <summary>The objects, resets and events asked for, and those of them the world has already.</summary>
    /// <param name="Deleted">The world's objects to leave out.</param>
    /// <param name="Added">The objects to add.</param>
    /// <param name="Gone">Objects added and taken away again that a step can bring back.</param>
    /// <param name="SavedDeleted">The deletions the world has: saved, or applied to the game.</param>
    /// <param name="SavedAdded">The additions it has.</param>
    /// <param name="Resets">The zones to reset.</param>
    /// <param name="Events">The persistent events to start and to stop.</param>
    /// <param name="SavedEvents">Those of them it has.</param>
    internal sealed record Asked(IReadOnlySet<int> Deleted, List<NewObject> Added, List<NewObject> Gone, IReadOnlySet<int> SavedDeleted, IReadOnlyCollection<NewObject> SavedAdded,
        List<ZoneReset> Resets, List<EventEdit> Events, IReadOnlyCollection<EventEdit> SavedEvents);

    /// <summary>
    /// What one snapshot of a world after the other needs again: each step with the generated ground at its points, and
    /// the data of the objects of a save (a live world's may change). Forgotten when the world is read again, or its
    /// ground worked out again.
    /// </summary>
    internal sealed class Cache
    {
        /// <summary>The world and its ground that what is kept was read from.</summary>
        private (WorldSave? World, TerrainModifiers? Modifiers) _of;

        /// <summary>Each step as taken last.</summary>
        private Dictionary<EditSession.Change, HistoryFile.KeptStep> _steps = [];

        /// <summary>The data of the save's objects read so far, by id. Only the writing thread uses it, one write at a time.</summary>
        public Dictionary<int, (int WorldVersion, byte[] Bytes)> Objects { get; private set; } = [];

        /// <summary>Forgets what was read from another world, or on other ground.</summary>
        public void Use(WorldSave world, TerrainModifiers? modifiers)
        {
            if (!ReferenceEquals(_of.World, world))
            {
                Objects = [];
            }
            if (!ReferenceEquals(_of.World, world) || !ReferenceEquals(_of.Modifiers, modifiers))
            {
                _steps = [];
            }
            _of = (world, modifiers);
        }

        /// <summary>
        /// The steps as they are written. A step taken before keeps its ground (its points never change); its marks and
        /// its objects' ids are as they are now.
        /// </summary>
        /// <param name="k">The history.</param>
        /// <param name="steps">The steps to take, in the order they are written.</param>
        /// <param name="baseAt">The generated ground at a ground point.</param>
        /// <param name="holdAt">The game's window shift there.</param>
        public List<(HistoryFile.KeptStep Step, (EventEdit Edit, bool Before, bool After)[] Events)> Steps(EditSession.Kept k, List<EditSession.Change> steps,
            Func<int, int, float> baseAt, Func<int, int, float> holdAt)
        {
            var order = steps.Select((c, n) => (c, n)).ToDictionary(p => p.c, p => p.n);
            var next = new Dictionary<EditSession.Change, HistoryFile.KeptStep>(steps.Count);
            var taken = new List<(HistoryFile.KeptStep, (EventEdit, bool, bool)[])>(steps.Count);
            foreach (var c in steps)
            {
                int revertOf = c.RevertOf != null && order.TryGetValue(c.RevertOf, out int r) ? r : -1;
                if (_steps.TryGetValue(c, out var step) && step.Frame == k.FrameOf(c))
                {
                    step = step with { Applied = c.Applied, Removed = c.Removed, RevertOf = revertOf, Things = [.. k.Ids[c].Select((id, n) => (id, c.Things[n].Before, c.Things[n].After))] };
                }
                else
                {
                    step = HistoryFile.TakeStep(k, c, revertOf, baseAt, holdAt);
                }
                next[c] = step;
                taken.Add((step, c.Events));
            }
            _steps = next;
            return taken;
        }
    }

    /// <summary>
    /// The most the steps of a file take in memory: of a longer history the newest are kept. What is pending is always
    /// whole; only how far back it can be undone is not.
    /// </summary>
    internal static long StepBytes { get; set; } = 256L << 20;

    /// <summary>The steps a file keeps: the newest of the undo list, and those of the redo list to be redone first.</summary>
    internal static (List<EditSession.Change> Undo, List<EditSession.Change> Redo) Newest(EditSession.Kept k)
    {
        long left = StepBytes;
        List<EditSession.Change> Fit(List<EditSession.Change> steps)
        {
            int from = steps.Count;
            while (from > 0 && left >= steps[from - 1].Bytes)
            {
                left -= steps[--from].Bytes;
            }
            return steps[from..];
        }
        var undo = Fit(k.Undo);
        // A redo step stands on those undone before it only: without the oldest undo steps it is as good.
        return (undo, Fit(k.Redo));
    }
}
