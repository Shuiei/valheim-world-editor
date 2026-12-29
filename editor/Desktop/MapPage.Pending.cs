using Avalonia.Controls;
using TerrainEditor.App;

namespace TerrainEditor.Desktop;

/// <summary>
/// What is waiting to be saved or applied, and the line that says so.
/// </summary>
public sealed partial class MapPage
{
    /// <summary>
    /// Shows what is waiting to be saved or applied; Save and Discard are enabled only when something is
    /// (Save alone when a save is still to be uploaded to its server).
    /// </summary>
    public void UpdatePending()
    {
        if (_session == null)
        {
            return;
        }
        ShowPending(_session, Pending, SaveButton, DiscardButton);
        ShowSteps();
        Map.RequestNextFrameRendering();
    }

    /// <summary>
    /// What is waiting in a world, on the map's and the World page's line, with their Save and Discard on when there is
    /// something for them.
    /// </summary>
    /// <param name="s">The world.</param>
    /// <param name="line">The line.</param>
    /// <param name="save">Save: also for a server's world saved here but not there, which it uploads.</param>
    /// <param name="discard">Discard.</param>
    internal static void ShowPending(WorldSession s, TextBlock line, Button save, Button discard)
    {
        var pending = s.Pending;
        bool waiting = !pending.Any && s.NotUploaded;
        line.Text = waiting ? Lang.T("remote.pending") : PendingText(pending, s.IsLive);
        discard.IsEnabled = pending.Any;
        save.IsEnabled = waiting || pending.Any;
    }

    /// <summary>
    /// The pending line: everything saved (or applied, live), or what is not yet.
    /// </summary>
    /// <param name="p">What is waiting: zones of ground, objects deleted and added, zones marked for reset, world settings.</param>
    /// <param name="live">A live world (applied rather than saved).</param>
    internal static string PendingText(PendingChanges p, bool live)
    {
        string zones = p.Zones > 1 ? Lang.T("map.pending.zones.many", p.Zones) : p.Zones == 1 ? Lang.T("map.pending.zones.one") : "";
        string list = MainWindow.PendingList(zones, p.Deleted, p.Added, p.Resets, p.Settings);
        if (list.Length == 0)
        {
            return live ? Lang.T("map.pending.allApplied") : Lang.T("map.pending.allSaved");
        }
        return live ? Lang.T("map.pending.notApplied", list) : Lang.T("map.pending.notSaved", list);
    }
}
