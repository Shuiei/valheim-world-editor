using System.Globalization;
using Avalonia.Threading;
using TerrainEditor.App;

namespace TerrainEditor.Desktop;

// Work not saved, kept against a crash (RecoveryKeeper) while a world or the Workshop's plot is open, and offered when
// it is opened again (RecoveryFile).
public sealed partial class MainWindow
{
    /// <summary>Looks every second whether what is pending changed.</summary>
    private readonly DispatcherTimer _recoveryTimer = new() { Interval = TimeSpan.FromSeconds(1) };

    /// <summary>Keeps the open world's changes, or the plot's; null when nothing is open.</summary>
    internal RecoveryKeeper? Recovery { get; private set; }

    /// <summary>The last offer to bring work back, finished once answered (the tests wait for it).</summary>
    internal Task RecoveryOffered { get; private set; } = Task.CompletedTask;

    /// <summary>
    /// Asks what to do with work kept against a crash (title, text). Tests answer it.
    /// </summary>
    internal Func<string, string, Task<RecoveryAnswer>> AskRecovery { get; set; }

    /// <summary>Set up once, from the constructor.</summary>
    private void SetUpRecovery()
    {
        _recoveryTimer.Tick += (_, _) => Recovery?.Tick(DateTime.Now);
        Opened += (_, _) => _recoveryTimer.Start();
        Closed += (_, _) =>
        {
            _recoveryTimer.Stop();
            // Closed without asking (the computer shuts down) with changes waiting: they are kept.
            if (_closeAnyway)
            {
                LeaveRecovery();
            }
            else
            {
                KeepRecovery();
            }
        };
    }

    /// <summary>The app ends without having asked: what is pending is written now, and offered the next time.</summary>
    internal void KeepRecovery()
    {
        Recovery?.KeepAndLeave();
        Recovery = null;
    }

    /// <summary>What was open is left, its changes saved or not wanted: nothing of them is kept.</summary>
    private void LeaveRecovery()
    {
        Recovery?.Leave();
        Recovery = null;
    }

    /// <summary>From here on the world's changes are kept while they wait to be saved.</summary>
    private void KeepAgainstCrash(WorldSession w)
    {
        if (!RecoveryKeeper.On)
        {
            return;
        }
        var keeper = new RecoveryKeeper(new RecoveryKeeper.Source(HistoryFile.KeyOf(w), () => w.Writing || w.Area?.Stroking == true,
            () => w.Pending is not (0, 0, 0, 0), () => w.Edits.Version, w.TakeRecovery), Say);
        w.Settled += keeper.Forget;
        Recovery = keeper;
    }

    /// <summary>
    /// Work of this world left over from an editor that did not close as it should: says what there is and asks whether
    /// to bring it back. A file that cannot be read is said, and the world stays open as it is.
    /// </summary>
    /// <param name="w">The world just opened, on its map.</param>
    private Task OfferRecovery(WorldSession w) => OfferRecovery(HistoryFile.KeyOf(w), () => World == w,
        h => Lang.T("recovery.offer", h.Name, When(h), Describe(h.Pending)) + "\n\n" + Lang.T(w.IsLive ? "recovery.offerLive" : h.Stamp == w.SaveStamp ? "recovery.offerSame" : "recovery.offerChanged"),
        left => BringBack(w, left));

    /// <summary>How many steps a file has, and when they were made: "12 steps, the last one on ...".</summary>
    private static string When(RecoveryFile.Header h)
    {
        string at = h.LastChange.ToString("g", CultureInfo.CurrentCulture);
        return h.Steps == 0 ? Lang.T("recovery.noSteps", at) : Lang.T("recovery.steps", h.Steps, at);
    }

    /// <summary>Offers what was left over for a world or the plot, one file after the other.</summary>
    /// <param name="key">Its key.</param>
    /// <param name="open">It is still open: an answer that comes later does nothing.</param>
    /// <param name="text">The question for a file.</param>
    /// <param name="bringBack">Brings a file's work back; false when it was not (the file stays).</param>
    private async Task OfferRecovery(string key, Func<bool> open, Func<RecoveryFile.Header, string> text, Func<RecoveryFile.Left, Task<bool>> bringBack)
    {
        if (!RecoveryKeeper.On)
        {
            return;
        }
        List<RecoveryFile.Left> files = [];
        try
        {
            (files, var unreadable) = RecoveryFile.Find(key);
            foreach (var said in unreadable)
            {
                Msg(said);
                await Tell(said.Shown);
            }
            while (files.Count > 0 && open())
            {
                var left = files[0];
                var answer = await AskRecovery(Lang.T("recovery.title"), text(left.Header));
                if (!open() || answer == RecoveryAnswer.NotNow)
                {
                    return;
                }
                if (answer == RecoveryAnswer.BringBack)
                {
                    if (await bringBack(left))
                    {
                        files.RemoveAt(0);
                    }
                    return;
                }
                left.Slot.Delete();
                left.Slot.Dispose();
                files.RemoveAt(0);
            }
        }
        catch (Exception ex)
        {
            // The world is open and stays so, whatever is wrong with what was kept.
            Log.Caught(ex, "offering the work kept against a crash");
            Busy(null);
            Say(Said.Of("recovery.failed", ex.Message));
        }
        finally
        {
            // Not brought back: kept, and offered the next time.
            files.ForEach(f => f.Slot.Dispose());
        }
    }

    /// <summary>
    /// Brings a world's work back: read and fitted to the world as it is now, whatever the game changed there too asked
    /// about, then pending again with its history. Nothing is written to the world.
    /// </summary>
    /// <returns>Whether it is back.</returns>
    private async Task<bool> BringBack(WorldSession w, RecoveryFile.Left left)
    {
        Busy(Lang.T("recovery.reading"));
        WorldSession.Recovery work;
        try
        {
            work = await Task.Run(() =>
            {
                using var from = File.OpenRead(left.Slot.Path);
                return w.PrepareRecovery(RecoveryFile.Read(from, w.RecoveryFit()));
            });
        }
        catch (Exception ex) when (RecoveryFile.Unreadable(ex))
        {
            Busy(null);
            await Tell(RecoveryFile.CannotRead(left.Slot, ex).Shown);
            return false;
        }
        Busy(null);
        var keep = await AskClashes(work.Plan);
        if (World != w)
        {
            return false;
        }
        // On the window's thread: nobody edits meanwhile.
        var o = w.Recover(work, k => keep.GetValueOrDefault(k));
        if (o.Done)
        {
            Recovery!.Adopt(left.Slot);
            MapPage?.Show(w);
        }
        Msg(o.Report);
        await Tell(o.Message);
        return o.Done;
    }
}
