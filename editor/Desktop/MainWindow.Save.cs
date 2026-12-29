using TerrainEditor.App;

namespace TerrainEditor.Desktop;

public sealed partial class MainWindow
{
    /// <summary>
    /// Like the web editor's Save: asks first, writes (the old save kept until the new one reads back; the
    /// world's folder copied beside it before the session's first save), then says what was done. Live, it applies instead; in the Workshop it saves the blueprint.
    /// </summary>
    internal async Task Save()
    {
        var s = Session;
        // Not while saving (or reading the world): the veil is up.
        if (s == null || IsBusy)
        {
            return;
        }
        if (InWorkshop)
        {
            await SaveWorkshop();
            return;
        }
        View.SelectTool.Commit();
        var (z, d, a, r) = s.Pending;
        if (z + d + a + r == 0)
        {
            await Tell(Lang.T("save.msg.noChanges"));
            return;
        }
        if (s.IsLive)
        {
            await ApplyNow();
            return;
        }
        string what = Describe(s.Pending);
        if (!await ConfirmSave(SaveConfirmText(what, s.Scene.World.Directory)))
        {
            return;
        }
        var generate = s.Scene.Owner is { } world ? await OfferToGenerate(world) : null;
        // The window closed, or the area left, while that was worked out and asked.
        if (HasQuit || Session != s)
        {
            return;
        }
        SaveButton.IsEnabled = false;
        Msg("save.msg.saving");
        // The veil keeps the keys (Ctrl+S, Ctrl+Z), the mouse and Follow off the area while it is written.
        Busy(Lang.T("save.msg.saving"));
        int? newer = null;
        try
        {
            var o = await SaveAsking(s.Scene.Owner, () => s.SaveOutcome(generate));
            var res = o.Saved!;
            string msg = o.Message;
            if (res.Skipped.Count > 0)
            {
                msg = Lang.T("save.msg.skipped", msg, string.Join("\n• ", res.Skipped));
            }
            msg += LeftText(o.Made?.LeftToGame ?? []);
            Msg(o.Report);
            // The log stays English.
            Options.Say("Save: " + o.Report.English);
            newer = res.Saved ? null : s.Scene.Owner?.GameSaveSince();
            if (newer == null && !o.NoBackup)
            {
                await Tell(msg);
            }
        }
        catch (Exception ex)
        {
            Log.Caught(ex, "saving the Workshop or area");
            Msg("save.msg.couldNotSave", ex.Message);
        }
        finally
        {
            // Down only once the result has been read: until then Follow and the keys still wait.
            Busy(null);
        }
        // The game saved the world since: the changes can go onto its save.
        if (newer is int game && s.Scene.Owner is { } owner)
        {
            await OfferReplay(owner, game, s.Scene);
        }
        // Saved objects lose their green marks; after a failure the marks and the save bar show what is still unsaved
        // (and the Save button comes back).
        View.RefreshNewMarkers();
        UpdateSaveBar();
    }

    /// <summary>
    /// Saves off the window's thread, behind the veil. When the world's folder cannot be copied before the session's
    /// first save (a full disk), nothing was written: says why and asks whether to save without a backup.
    /// </summary>
    /// <param name="w">The world.</param>
    /// <param name="save">Saves it.</param>
    /// <returns>What was done; <see cref="WorldSession.Outcome.NoBackup"/>: nothing, and the user was told.</returns>
    private async Task<WorldSession.Outcome> SaveAsking(WorldSession? w, Func<WorldSession.Outcome> save)
    {
        var o = await Task.Run(save);
        // Quit meanwhile: nothing is asked over a closed window.
        if (!o.NoBackup || w == null || HasQuit)
        {
            return o;
        }
        Busy(null);
        if (!await Ask(Lang.T("save.backup.title"), o.Message + "\n\n" + Lang.T("save.backup.ask"), Lang.T("save.backup.without"), Lang.T("save.backup.stop")))
        {
            return o;
        }
        w.WithoutBackup = true;
        Busy(Lang.T("save.msg.saving"));
        return await Task.Run(save);
    }
}
