using Avalonia.Threading;
using TerrainEditor.App;

namespace TerrainEditor.Desktop;

public partial class MainWindow
{
    /// <summary>The reading of the installed mods' pieces under way or done this session; null before the first.</summary>
    private Task? _modScan;

    /// <summary>Whether the status bar said that the mods' pieces are being read: it then says when they are.</summary>
    private bool _saidScanning;

    /// <summary>A reading that takes longer than this is said in the status bar (the first one, which unpacks the mods' bundles).</summary>
    private static readonly TimeSpan LongScan = TimeSpan.FromSeconds(3);

    /// <summary>
    /// Reads the installed mods' pieces (their bundles, kept until they change, and the add-ons' manifests) away from
    /// the window's thread, once a session, when the first world or the Workshop opens (<paramref name="again"/>: read their
    /// bundles again, Rescan mods). When done the Build dock lists them, and what is shown of them gets their names and
    /// models. Nothing waits for it. A failure is said in the status bar and the log.
    /// </summary>
    /// <param name="again">Read the mods' bundles again even when they have not changed (Rescan mods).</param>
    internal Task ScanModPieces(bool again = false)
    {
        if (_modScan is { IsCompleted: false } || _modScan != null && !again)
        {
            return _modScan;
        }
        // The tests' copies of the game data: no Valheim, so no mods of its to read.
        if (!GameData.FromGame)
        {
            return Task.CompletedTask;
        }
        BuildPanel.ShowScanning(true);
        _saidScanning = false;
        DispatcherTimer.RunOnce(SayScanning, LongScan);
        var settings = Settings;
        return _modScan = Task.Run(() =>
        {
            ModManifests.Refresh(settings);
            return GameData.ScanMods(settings, again);
        }).ContinueWith(t => Dispatcher.UIThread.Post(() =>
        {
            BuildPanel.ShowScanning(false);
            if (t.Exception?.GetBaseException() is { } e)
            {
                Log.Caught(e, "reading the installed mods' pieces (none listed)");
                Msg(Said.Of("build.msg.scanFailed", e.Message));
            }
            else
            {
                ShowModNames();
                if (again || _saidScanning)
                {
                    Msg(Said.Of("build.msg.scanned", t.Result));
                }
            }
        }), TaskScheduler.Default);
    }

    /// <summary>Says that the mods' pieces are still being read, so that boxes in their place are understood.</summary>
    private void SayScanning()
    {
        if (_modScan is { IsCompleted: false })
        {
            _saidScanning = true;
            Msg("build.scanningMods");
        }
    }

    /// <summary>The mods' prefabs have their names now: the area shown, and the panels that name its objects, follow.</summary>
    private void ShowModNames()
    {
        View.NamesChanged();
        Inspector.NamesChanged();
        if (Session == null)
        {
            return;
        }
        AreaPanel?.Refresh();
        FillReplaceKinds();
        // (It lists its kinds again when they are not those it has.)
        PlacePanel?.Creatable();
    }
}
