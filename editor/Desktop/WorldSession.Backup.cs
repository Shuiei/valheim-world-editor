using TerrainEditor.App;
using TerrainEditor.Save;

namespace TerrainEditor.Desktop;

public sealed partial class WorldSession
{
    /// <summary>The world's folder was copied beside it already, for the save this session goes on from.</summary>
    private bool _backedUp;

    /// <summary>The user chose to save without a backup, after one could not be made: none is tried again in this session.</summary>
    public bool WithoutBackup { get; set; }

    /// <summary>
    /// Before the first save of the session: the world's folder copied beside it (<see cref="SaveBackups"/>), when
    /// Settings asks for it and there is something to save. Nothing is written into the world before the copy is whole.
    /// Not for a server's world reached by its files: each download of it is kept untouched already (<see cref="RemoteWorld"/>).
    /// </summary>
    /// <param name="generate">The zones the save generates: something to save, with no change waiting too.</param>
    /// <param name="made">The copy's folder name, to tell the user; null when none was made now.</param>
    /// <returns>Why the copy could not be made: the save must not go on. Null: it may.</returns>
    private Outcome? BackUp(ZoneMaker.Plan? generate, out string? made)
    {
        made = null;
        if (Remote != null || _backedUp || WithoutBackup || SaveBackups.Kept <= 0 || (generate == null && !Pending.Any))
        {
            return null;
        }
        try
        {
            made = Path.GetFileName(SaveBackups.Make(World.Directory, SaveBackups.Kept));
            _backedUp = true;
            return null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Caught(ex, "copying the world's folder before its first save (nothing was saved)");
            var why = Said.Of("save.backup.failed", ex.Message);
            return new Outcome(false, why, false, new WorldWriter.Result(false, why.Shown, null, 0, 0, []) { Report = why }) { NoBackup = true };
        }
    }
}
