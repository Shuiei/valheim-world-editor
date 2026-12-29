using Avalonia.Threading;
using TerrainEditor.App;

namespace TerrainEditor.Desktop;

/// <summary>
/// A world on a server reached by files only (SFTP): its save is uploaded, what goes on is said in the busy veil, and a
/// save still on this computer alone is said before the world is left.
/// </summary>
public sealed partial class MainWindow
{
    /// <summary>
    /// Writes a world's changes away from the window's thread: into its folder, and for a server's world up to the
    /// server too.
    /// </summary>
    /// <param name="w">The world (null: an area of none, which cannot be saved).</param>
    /// <param name="save">Writes them into the folder.</param>
    private Task<WorldSession.Outcome> SaveFiles(WorldSession? w, Func<WorldSession.Outcome> save)
    {
        if (w?.Remote is not { } remote)
        {
            return Task.Run(save);
        }
        remote.Progress = said => ShowProgress(said.Shown);
        return Task.Run(() => w.SaveRemote(save));
    }

    /// <summary>Shows how a download or an upload goes, from any thread, while the busy veil is up.</summary>
    /// <param name="text">What to say.</param>
    private void ShowProgress(string text) => Dispatcher.UIThread.Post(() =>
    {
        if (IsBusy)
        {
            Busy(text);
        }
    });

    /// <summary>
    /// The number of the game's newer save after a save that did not go where it should (refused, or not uploaded); null
    /// when that is not why.
    /// </summary>
    private static int? NewerSave(WorldSession? w, bool saved) => saved && w?.NotUploaded != true ? null : w?.GameSaveSince();

    /// <summary>The question asked before a save: into the world's folder, or up to its server, which must be stopped.</summary>
    /// <param name="w">The world (null: an area of none).</param>
    /// <param name="pending">What is not saved: the world's, or the area's when it has none.</param>
    /// <param name="directory">The world's folder on this computer.</param>
    private static string SaveQuestion(WorldSession? w, (int Zones, int Deleted, int Added, int Resets) pending, string directory)
    {
        if (w?.Remote is not { } remote)
        {
            return SaveConfirmText(Describe(pending), directory);
        }
        return pending is (0, 0, 0, 0)
            ? Lang.T("remote.ask.upload.text", remote.Server, remote.Folder)
            : Lang.T("remote.ask.save.text", Describe(pending), remote.Server, remote.Folder);
    }

    /// <summary>
    /// The question asked before an open world is left or the editor quits: what is not saved, and a save that never got
    /// to its server; null when nothing would be left behind.
    /// </summary>
    /// <param name="w">The world.</param>
    /// <param name="unsaved">The question about what is not saved, when something is not.</param>
    private static string? LeaveQuestion(WorldSession w, Func<string> unsaved)
    {
        string? pending = w.Pending is (0, 0, 0, 0) ? null : unsaved();
        return !w.NotUploaded ? pending : (pending == null ? "" : pending + "\n\n") + Lang.T("remote.ask.leave.text", w.Remote!.Server);
    }

    /// <summary>
    /// A server's world just opened: says when a save that never got to the server was put aside for the server's newer
    /// world, and where.
    /// </summary>
    private void SayPutAside()
    {
        if (World?.Remote?.PutAside is string aside)
        {
            Say(Said.Of("remote.msg.putAside", Path.GetFileName(aside)));
        }
    }
}
