using TerrainEditor.App;

namespace TerrainEditor.Desktop;

/// <summary>
/// Keeps what is pending on disk while it waits (<see cref="RecoveryFile"/>), for one open world or the Workshop's plot:
/// asked every second by the window whether something changed, it takes a snapshot on the window's thread, once the
/// editing pauses or has gone on for a while, and has it written on another. A stroke is never held up: nothing is taken
/// during one. When nothing is pending any more, the file goes.
/// </summary>
/// <param name="source">What is kept.</param>
/// <param name="say">Tells the user that it cannot be kept.</param>
internal sealed class RecoveryKeeper(RecoveryKeeper.Source source, Action<Said> say)
{
    /// <summary>What a keeper keeps.</summary>
    /// <param name="Key">Its key (<see cref="HistoryFile.KeyOf"/>, or <see cref="RecoveryFile.PlotKey"/>).</param>
    /// <param name="Busy">Now is no time: a stroke is going on, or a save.</param>
    /// <param name="Waiting">Something is not saved.</param>
    /// <param name="Version">Changes with every edit.</param>
    /// <param name="Take">Takes the snapshot.</param>
    internal sealed record Source(string Key, Func<bool> Busy, Func<bool> Waiting, Func<int> Version, Func<RecoveryFile.Cache, RecoveryFile.Snapshot> Take);

    /// <summary>
    /// Whether anything is kept, and offered: set as the editor starts. Off until then, so what runs a part of the editor
    /// only (its tests, its tools) leaves nothing behind.
    /// </summary>
    internal static bool On { get; set; }

    /// <summary>How long the editing must pause before a snapshot is taken.</summary>
    internal static readonly TimeSpan Pause = TimeSpan.FromSeconds(1);

    /// <summary>How long changes wait at the most while the editing goes on.</summary>
    internal static readonly TimeSpan AtMost = TimeSpan.FromSeconds(15);

    /// <summary>How long after a failure it is tried again.</summary>
    internal static readonly TimeSpan Again = TimeSpan.FromSeconds(30);

    /// <summary>What the snapshots took before.</summary>
    private readonly RecoveryFile.Cache _cache = new();

    /// <summary>Guards the place, which a save lets go of from its own thread.</summary>
    private readonly Lock _gate = new();

    /// <summary>Where the file is written; null until there is something to write.</summary>
    private RecoveryFile.Slot? _slot;

    /// <summary>The edits' version last written, or found with nothing pending; null: neither.</summary>
    private int? _done;

    /// <summary>The version last seen, since when, and since when changes wait.</summary>
    private (int Version, DateTime Since, DateTime First)? _seen;

    /// <summary>Not before this time (after a failure, or a write that took long).</summary>
    private DateTime _notBefore;

    /// <summary>The write under way, or the last one, without what follows it.</summary>
    private Task _write = Task.CompletedTask;

    /// <summary>The last write failed, and the user was told: not told again until one goes through.</summary>
    private bool _said;

    /// <summary>The file is wanted no more: nothing is written.</summary>
    private bool _closed;

    /// <summary>The write under way, or the last one, with what follows it.</summary>
    internal Task Writing { get; private set; } = Task.CompletedTask;

    /// <summary>
    /// One look: writes when something changed and it is time to, and removes the file when nothing is pending. On the
    /// window's thread.
    /// </summary>
    /// <param name="now">The time.</param>
    public void Tick(DateTime now)
    {
        if (_closed || !Writing.IsCompleted || source.Busy())
        {
            return;
        }
        int version = source.Version();
        if (version == _done)
        {
            return;
        }
        if (_seen is not { } seen)
        {
            _seen = seen = (version, now, now);
        }
        else if (seen.Version != version)
        {
            _seen = seen = (version, now, seen.First);
        }
        if (now < _notBefore || now - seen.Since < Pause && now - seen.First < AtMost)
        {
            return;
        }
        _seen = null;
        if (!source.Waiting())
        {
            Forget();
            _done = version;
            return;
        }
        Start(version, now);
    }

    /// <summary>Takes a snapshot and has it written.</summary>
    private void Start(int version, DateTime now)
    {
        RecoveryFile.Snapshot s;
        RecoveryFile.Slot slot;
        try
        {
            slot = Place();
            s = source.Take(_cache);
        }
        catch (Exception ex)
        {
            // Whatever it is, the editing goes on: only the safety net is missing, which is said.
            Failed(ex, now);
            return;
        }
        _done = version;
        var clock = System.Diagnostics.Stopwatch.StartNew();
        _write = Task.Run(() =>
        {
            using (s)
            {
                slot.Write(s);
            }
        });
        Writing = Finish(_write, clock);
    }

    /// <summary>After a write, on the window's thread: the next one waits in proportion to what it took.</summary>
    private async Task Finish(Task write, System.Diagnostics.Stopwatch clock)
    {
        try
        {
            await write;
            _said = false;
            _notBefore = DateTime.Now + TimeSpan.FromSeconds(Math.Min(60, clock.Elapsed.TotalSeconds * 5));
        }
        catch (Exception ex)
        {
            Failed(ex, DateTime.Now);
        }
    }

    /// <summary>What is pending could not be kept: said once, and tried again later.</summary>
    private void Failed(Exception ex, DateTime now)
    {
        Log.Caught(ex, "keeping the unsaved changes against a crash (tried again)");
        _done = null;
        _notBefore = now + Again;
        if (!_said)
        {
            _said = true;
            say(Said.Of("recovery.cannotKeep", ex.Message));
        }
    }

    /// <summary>The place the file is written to, made when first needed.</summary>
    private RecoveryFile.Slot Place()
    {
        lock (_gate)
        {
            return _slot ??= RecoveryFile.Slot.New(source.Key);
        }
    }

    /// <summary>
    /// Goes on with the file of an earlier session, whose work was just brought back: it stays until the next one takes
    /// its place, so a second crash loses nothing.
    /// </summary>
    public void Adopt(RecoveryFile.Slot slot)
    {
        Forget();
        lock (_gate)
        {
            _slot?.Dispose();
            _slot = slot;
        }
        _done = null;
    }

    /// <summary>What was saved is not any more, though nothing was edited: looked at again.</summary>
    public void LookAgain() => _done = null;

    /// <summary>
    /// What was pending is saved, or thrown away: the file goes at once. From any thread. A file that cannot be deleted
    /// is said in the log; it would be offered again after this session.
    /// </summary>
    public void Forget()
    {
        lock (_gate)
        {
            try
            {
                _slot?.Delete();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Log.Caught(ex, "deleting the work kept against a crash");
            }
        }
    }

    /// <summary>The world or the plot is left, its changes saved or not wanted: the file goes, and nothing more is written.</summary>
    public void Leave()
    {
        _closed = true;
        Forget();
        Release();
    }

    /// <summary>
    /// The app ends without having asked (the computer shuts down, the process is told to end): what is pending is written
    /// once more, now, and stays for the next time.
    /// </summary>
    public void KeepAndLeave()
    {
        if (_closed)
        {
            return;
        }
        _closed = true;
        // Not waited for as it is: what became of it is told by what follows it.
        _write.ContinueWith(static _ => { }, CancellationToken.None, TaskContinuationOptions.DenyChildAttach, TaskScheduler.Default).Wait();
        try
        {
            if (source.Waiting())
            {
                using var s = source.Take(_cache);
                Place().Write(s);
            }
            else
            {
                Forget();
            }
        }
        catch (Exception ex)
        {
            // The app is ending: the file written before stays.
            Log.Caught(ex, "keeping the unsaved changes as the app ends");
        }
        Release();
    }

    /// <summary>Lets go of the file's place.</summary>
    private void Release()
    {
        lock (_gate)
        {
            _slot?.Dispose();
            _slot = null;
        }
    }
}
