using TerrainEditor.App;

namespace TerrainEditor.Desktop;

public sealed partial class MainWindow
{
    /// <summary>From here on the plot's building is kept while it is not saved as a blueprint.</summary>
    private void KeepPlotAgainstCrash(EditSession s) => Recovery = !RecoveryKeeper.On ? null
        : new RecoveryKeeper(new RecoveryKeeper.Source(RecoveryFile.PlotKey, () => s.Stroking, () => Session == s && WorkshopDirty, () => s.Edits.Version, cache => TakePlot(s, cache)), Msg);

    /// <summary>The plot as it is now, taken to be kept against a crash.</summary>
    private RecoveryFile.Snapshot TakePlot(EditSession s, RecoveryFile.Cache cache)
    {
        var world = s.Scene.World;
        cache.Use(world, null);
        var k = s.Export();
        var (undo, redo) = RecoveryFile.Newest(k);
        var steps = cache.Steps(k, [.. undo, .. redo], (_, _) => Workshop.Ground, (_, _) => 0f);
        var named = steps.SelectMany(c => c.Step.Things.Select(t => t.Id)).ToHashSet();
        var edits = s.Edits;
        var asked = new RecoveryFile.Asked(edits.Deleted, edits.Added, [.. edits.Gone.Where(n => named.Contains(n.Id))], new HashSet<int>(), [], [], [], []);
        var now = DateTime.Now;
        var header = new RecoveryFile.Header(RecoveryFile.PlotKey, _workshopName ?? "", null, now, undo.Count > 0 ? undo.Max(c => c.Time) : now, undo.Count, s.Pending, false);
        var plot = new RecoveryFile.Plot(_workshopName, WorkshopDetails, _workshopLift, _workshopFile, s.Scene.Ruin, new(_workshopTerrain)) { Ground = _workshopGround };
        return new RecoveryFile.Snapshot(header, world, [.. edits.ChangedShared().Select(z => new RecoveryFile.KeptZone(z.Mine, z.Last, null, null, null))], asked, steps, undo.Count, plot, cache);
    }

    /// <summary>A building left over on the plot of an editor that did not close as it should: asks whether to bring it back.</summary>
    /// <param name="s">The plot just opened.</param>
    private Task OfferPlotRecovery(EditSession s) => OfferRecovery(RecoveryFile.PlotKey, () => InWorkshop && Session == s,
        h => Lang.T("recovery.offerPlot", h.Name.Length > 0 ? h.Name : Lang.T("workshop.defaultName"), When(h), h.Pending.Added),
        BringBackPlot);

    /// <summary>
    /// Brings a building back onto the plot, as it was, with its history: not saved as a blueprint yet. Not in place of
    /// one begun meanwhile.
    /// </summary>
    /// <returns>Whether it is back.</returns>
    private async Task<bool> BringBackPlot(RecoveryFile.Left left)
    {
        RecoveryFile.Contents kept;
        WorldScene scene;
        Busy(Lang.T("recovery.reading"));
        try
        {
            (kept, scene) = await Task.Run(() =>
            {
                using var from = File.OpenRead(left.Slot.Path);
                var read = RecoveryFile.Read(from, Workshop.Level());
                return (read, Workshop.Recover(read.Plot?.Name is { } n ? $"Workshop · {n}" : "Workshop", read));
            });
        }
        catch (Exception ex) when (RecoveryFile.Unreadable(ex))
        {
            Busy(null);
            await Tell(RecoveryFile.CannotRead(left.Slot, ex).Shown);
            return false;
        }
        Busy(null);
        if (!InWorkshop || WorkshopDirty)
        {
            Msg("recovery.plotBusy");
            await Tell(Lang.T("recovery.plotBusy"));
            return false;
        }
        await ShowEditor(scene);
        var plot = kept.Plot;
        InWorkshop = true;
        _workshopName = plot?.Name;
        TitleText.Text = _workshopName is { } name ? Lang.T("workshop.title", name) : Lang.T("workshop.name");
        WorkshopDetails = plot?.Details;
        _workshopLift = plot?.Lift ?? 0;
        _workshopTerrain = plot?.Terrain ?? [];
        _workshopGround = plot?.Ground;
        // Saved over without asking only where the editor would now: Homestead's folder may be another one.
        _workshopFile = plot?.File is { } file && Path.GetDirectoryName(file) is { } dir && Places.FolderKey(dir) == Places.FolderKey(Blueprints.Status.Folder) ? file : null;
        // Not saved as a blueprint.
        _workshopSaved = -1;
        ShowPlotTools();
        KeepPlotAgainstCrash(scene.Session!);
        Recovery!.Adopt(left.Slot);
        Msg("recovery.plotDone", kept.Edits.Added.Count, kept.History.Undo.Count + kept.History.Redo.Count);
        return true;
    }
}
