using TerrainEditor.App;
using TerrainEditor.Editing;
using TerrainEditor.Save;

namespace TerrainEditor.Desktop;

public sealed partial class WorldSession
{
    /// <summary>How many saves are under way (<see cref="Save()"/>).</summary>
    private int _saving;

    /// <summary>A save or an Apply live is under way: what is pending is being written, and changes under it.</summary>
    internal bool Writing => Volatile.Read(ref _saving) > 0 || (Volatile.Read(ref _applies) & 1) == 1;

    /// <summary>
    /// What was pending is in the world's files now, or was thrown away: what was kept against a crash must go
    /// (<see cref="RecoveryKeeper"/>). Raised at once, on the thread that did it.
    /// </summary>
    internal event Action? Settled;

    /// <summary>
    /// The save the pending changes are made on: the session's last, else the one the world was opened from (its index
    /// file's name, time and size). Null for a live world, and when that save is gone. Not the newest in the folder, as
    /// <see cref="HistoryFile.Stamp"/> is: a save the game made since holds none of the changes.
    /// </summary>
    internal string? SaveStamp
    {
        get
        {
            if (IsLive)
            {
                return null;
            }
            var file = new FileInfo(Path.Combine(World.Directory, $"_main.{SaveNumber}.chunks"));
            return file.Exists ? $"{file.Name}|{file.LastWriteTimeUtc.Ticks}|{file.Length}" : null;
        }
    }

    /// <summary>
    /// Everything that is pending, with the history, taken to be kept against a crash: on the window's thread, and
    /// cheaply (<see cref="RecoveryFile.Snapshot"/>).
    /// </summary>
    /// <param name="cache">What the snapshots before took already.</param>
    internal RecoveryFile.Snapshot TakeRecovery(RecoveryFile.Cache cache)
    {
        cache.Use(World, Modifiers);
        var k = Area?.Export() ?? History ?? EditSession.Kept.None;
        var (undo, redo) = RecoveryFile.Newest(k);
        var steps = cache.Steps(k, [.. undo, .. redo], HistoryFile.BaseHeights(this), HistoryFile.HoldHeights(this));
        var named = steps.SelectMany(s => s.Step.Things.Select(t => t.Id).Concat(s.Step.Hidden.Select(h => h.Id))).ToHashSet();
        List<NewObject> added = Edits.Added, gone = Edits.Gone;
        var asked = new RecoveryFile.Asked(Edits.Deleted, added, [.. gone.Where(n => named.Contains(n.Id))],
            IsLive ? LiveSync.Destroyed : _savedDeleted, IsLive ? [.. added.Concat(gone).Where(n => LiveSync.IsLive(n.Id))] : _savedAdded,
            Edits.Resets, Edits.Events, _savedEvents);
        var waiting = undo.Where(c => !c.Applied).Concat(redo.Where(c => c.Applied)).ToList();
        var now = DateTime.Now;
        var header = new RecoveryFile.Header(HistoryFile.KeyOf(this), World.Name, SaveStamp, now, waiting.Count > 0 ? waiting.Max(c => c.Time) : now, waiting.Count, Pending, EarlierMayDiffer);
        return new RecoveryFile.Snapshot(header, World, [.. Edits.ChangedShared().Select(z => KeptZone(z.Mine, z.Last))], asked, steps, undo.Count, null, cache)
        {
            // A running game's cannot be changed (SettingsFixed).
            Settings = !IsLive && SettingsRead is { } read && !(Edits.Settings.IsEmpty && _savedSettings.IsEmpty) ? new RecoveryFile.KeptSettings(read, Edits.Settings, _savedSettings) : null,
        };
    }

    /// <summary>
    /// A changed zone as it is kept: with the generated ground under it when that may be another one the next time (No
    /// limit ground the files hold as ground discs, or will).
    /// </summary>
    private RecoveryFile.KeptZone KeptZone(ZoneEdit mine, ZoneEdit? last)
    {
        int x = mine.ZoneX, z = mine.ZoneZ;
        bool disc = _discZones.TryGetValue((x, z), out long written);
        bool lifted = disc || mine.HasLift || last?.HasLift == true;
        return new RecoveryFile.KeptZone(mine, last, lifted ? [.. Terrain.BaseZone(x, z)] : null, lifted && Terrain.HoldZone(x, z) is { } h ? [.. h] : null, disc ? written : null);
    }

    /// <summary>Work kept against a crash, worked out for the world as it was opened now (<see cref="PrepareRecovery"/>).</summary>
    /// <param name="Kept">What was kept.</param>
    /// <param name="Plan">How it goes onto the world, and what changed there since.</param>
    /// <param name="Edits">The changes as they were, on the world as it was.</param>
    /// <param name="Same">The world is the very one they were made on: nothing can clash.</param>
    internal sealed record Recovery(RecoveryFile.Contents Kept, EditReplay Plan, EditStore Edits, bool Same);

    /// <summary>
    /// Works out how the work kept goes onto the world, and what the game changed there too since (the plan's clashes).
    /// Nothing changes yet; <see cref="Recover"/> does it. The changes are first made again on the part of the old world
    /// kept with them, then brought from there onto this one, as onto a save the game made (<see cref="Replay"/>).
    /// </summary>
    /// <param name="kept">What was kept, its steps on this world's generated ground (<see cref="RecoveryFit"/>).</param>
    internal Recovery PrepareRecovery(RecoveryFile.Contents kept)
    {
        var asked = kept.Edits;
        bool same = !IsLive && kept.Header.Stamp != null && kept.Header.Stamp == SaveStamp;
        var ghost = new EditStore(kept.World);
        var asLeft = new HashSet<(int X, int Z)>();
        foreach (var z in kept.Zones)
        {
            if (TakeZone(ghost, z) || same)
            {
                asLeft.Add((z.Mine.ZoneX, z.Mine.ZoneZ));
            }
        }
        ghost.AddObjects(asked.Added);
        ghost.KeepGone(asked.Gone);
        ghost.SetDeleted(asked.Deleted, true);
        foreach (var r in asked.Resets)
        {
            ghost.SetReset(r, true);
        }
        ghost.Settings = kept.Settings?.Mine ?? SettingsEdit.None;
        var events = new RecoveredEvents(World.Zones?.Events ?? [], kept);
        foreach (var e in events.Pending())
        {
            ghost.SetEvent(e, true);
        }
        // On another world than the one kept: a save or an Apply live cut short by the crash may have written what was
        // still pending, so whatever is there already, just as it was to be added, is not added twice.
        var added = new HashSet<NewObject>(asked.SavedAdded);
        if (!same)
        {
            added.UnionWith(asked.Added);
        }
        var saved = new EditReplay.Saved(kept.Zones.Select(z => (z.Mine.ZoneX, z.Mine.ZoneZ)).ToHashSet(), asked.SavedDeleted, added) { AsLeft = asLeft, Unread = kept.Unread, Settings = kept.Settings?.Saved ?? SettingsEdit.None, SettingsRead = kept.Settings?.Read };
        var plan = EditReplay.Prepare(kept.World, ghost, saved, World);
        return new Recovery(kept with { History = events.In(kept.History) }, plan, ghost, same);
    }

    /// <summary>The generated ground the steps kept go onto: this world's.</summary>
    internal HistoryFile.Fitting RecoveryFit() => new(HistoryFile.BaseHeights(this), new Dictionary<(int, int), ZoneReset>(), Carried: true, HistoryFile.HoldHeights(this));

    /// <summary>
    /// Puts a zone kept into the store of the old world, as last saved there and changed since, on this world's generated
    /// ground.
    /// </summary>
    /// <returns>Whether this world has the ground the editor left there (so nobody changed it since).</returns>
    private bool TakeZone(EditStore ghost, RecoveryFile.KeptZone z)
    {
        var (mine, last) = (z.Mine, z.Last);
        int zx = mine.ZoneX, zz = mine.ZoneZ;
        if (z.Bases != null)
        {
            float[] now = Terrain.BaseZone(zx, zz);
            float[]? hold = Terrain.HoldZone(zx, zz);
            mine.Rebase(z.Bases, now, z.Holds, hold);
            last?.Rebase(z.Bases, now, z.Holds, hold);
        }
        if (last != null)
        {
            ghost.Put(last);
            ghost.MarkApplied([(zx, zz)]);
        }
        ghost.Put(mine);
        var empty = new ZoneEdit(zx, zz);
        return (Edits.Get(zx, zz) ?? empty).SameGround(mine) || z.Disc is long written && HistoryFile.Written(Edits.BaselineOf(zx, zz) ?? empty) == written;
    }

    /// <summary>
    /// Brings the work kept back (<see cref="PrepareRecovery"/>): every change is pending again, with the history it had.
    /// Nothing is written to the world: the next save (live: Apply live) does. Refused when something is pending
    /// already, or an area is open.
    /// </summary>
    /// <param name="work">What <see cref="PrepareRecovery"/> worked out.</param>
    /// <param name="keepMine">Per kind of clash: true keeps the editor's change, false the world's version.</param>
    internal Outcome Recover(Recovery work, Func<ReplayClash, bool> keepMine)
    {
        if (Area != null || Pending.Any || work.Plan.Newer != World)
        {
            return new Outcome(false, Said.Of("recovery.busy"), false);
        }
        // Its own objects keep their ids: none given from here on is one of theirs.
        int below = work.Edits.Added.Concat(work.Edits.Gone).Select(n => n.Id - 1).Append(_nextId).Min();
        Interlocked.Exchange(ref _nextId, below);
        if (work.Plan.Apply(work.Same ? _ => true : keepMine, work.Edits, NextId, Edits) is not { } r)
        {
            return new Outcome(false, Said.Of("recovery.busy"), false);
        }
        var kept = work.Kept.History;
        Edits.KeepEventIds(kept.Undo.Concat(kept.Redo).SelectMany(c => c.Events.Select(e => e.Edit)));
        // On the world they were made on, the steps are as they were; on one changed since, each is asked about first.
        var (history, steps, dropped) = Refit(kept, work.Plan, r, c => work.Same ? c : c with { Earlier = true });
        History = history;
        Restored = history == null ? null : new HistoryFile.Restored(history, steps, !work.Same || work.Kept.Header.MayDiffer, work.Kept.Header.KeptAt) { Replayed = !work.Same && !IsLive };
        EarlierAllowed = false;
        RestoredSaid = true;
        var (zones, deleted, added, resets, settings) = Pending;
        // Nothing waits when the crash came just after a save, before what was kept went.
        var text = !Pending.Any && r.GameGround.Count + r.Dropped.Count == 0 ? Said.Of("recovery.already")
            : Said.Of("recovery.done", zones, deleted, added, resets) + (settings > 0 ? Said.Of("recovery.settings", settings) : Said.Empty) + Said.Of(IsLive ? "recovery.toApply" : "recovery.toSave");
        if (r.GameGround.Count > 0 || r.Dropped.Count > 0)
        {
            text += Said.Of("replay.gameKept", r.GameGround.Count, work.Plan.Clashes.Count(c => c.Kind != ReplayClash.Ground && !keepMine(c.Kind)));
        }
        if (r.Unread > 0)
        {
            text += Said.Of("replay.unread", r.Unread);
        }
        if (steps + dropped > 0)
        {
            text += dropped > 0 ? Said.Of("replay.historyDropped", steps, dropped) : Said.Of(work.Same ? "recovery.history" : "replay.history", steps);
        }
        return new Outcome(true, text, false);
    }
}
