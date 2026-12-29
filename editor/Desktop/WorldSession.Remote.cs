using TerrainEditor.App;
using TerrainEditor.Editing;
using TerrainEditor.Save;

namespace TerrainEditor.Desktop;

public sealed partial class WorldSession
{
    /// <summary>
    /// The server the world is on, reached by files only (SFTP); null for any other world. The session then works on the
    /// working copy, and each save of it is uploaded (<see cref="SaveRemote"/>).
    /// </summary>
    public RemoteWorld? Remote { get; private set; }

    /// <summary>The last save is on this computer only: it could not be uploaded to the server yet.</summary>
    public bool NotUploaded => Remote?.NotUploaded == true;

    /// <summary>Opens the working copy of a server's world, made ready before (<see cref="RemoteWorld.Prepare"/>).</summary>
    /// <param name="remote">The world on its server.</param>
    public static WorldSession OpenRemote(RemoteWorld remote)
    {
        var s = Open(remote.Copy);
        s.Remote = remote;
        return s;
    }

    /// <summary>
    /// Saves a server's world: looks at the server's first (another save there: nothing is saved, and the changes can be
    /// brought onto it), writes and checks the working copy as any world, then uploads that save. A server that cannot
    /// be reached keeps no work from being saved: the copy is written, and the next save uploads it.
    /// </summary>
    /// <param name="save">Writes the changes into the working copy (the world's Save, or the open area's).</param>
    /// <param name="generates">The save generates zones: something to write, with no change waiting too.</param>
    /// <exception cref="InvalidOperationException">The world is on no server.</exception>
    public Outcome SaveRemote(Func<Outcome> save, bool generates = false)
    {
        var remote = Remote ?? throw new InvalidOperationException("This world is on no server reached by its files.");
        Said? notSent = null;
        try
        {
            var state = remote.Check();
            if (Refused(state) is { } why)
            {
                // Changes that cannot be brought onto the server's save (or no save there any more) are kept here at least.
                if (state == RemoteWorld.State.Saving || RemoteSaveSince() != null)
                {
                    return NothingSaved(why);
                }
                notSent = why;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Caught(ex, "looking at the server's world before a save (saved on this computer only)");
            notSent = Reason(ex);
        }
        Outcome? saved = null;
        if (generates || Pending.Any)
        {
            saved = save();
            remote.Refresh();
            if (!saved.Done)
            {
                return saved;
            }
        }
        var report = saved?.Report ?? Said.Empty;
        if (notSent == null)
        {
            try
            {
                if (Refused(remote.Send()) is not { } why)
                {
                    return Uploaded(saved, report + Said.Of("remote.msg.sent", remote.Server));
                }
                notSent = why;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Log.Caught(ex, "uploading the save to the server (it stays on this computer)");
                notSent = Reason(ex);
            }
        }
        report += Said.Of("remote.msg.notSent", notSent);
        return saved != null ? saved with { Report = report, Saved = saved.Saved! with { Message = report.Shown, Report = report } } : NothingSaved(report);
    }

    /// <summary>Why something did not work with the server or on this computer, in both languages where it can be.</summary>
    private static Said Reason(Exception ex) => ex is RemoteException r ? r.Why : Said.Raw(ex.Message);

    /// <summary>Why the server's world cannot take a save as it is now; null when it can.</summary>
    private Said? Refused(RemoteWorld.State state) => state switch
    {
        RemoteWorld.State.Same => null,
        RemoteWorld.State.Saving => Said.Of("remote.msg.saving"),
        _ when Remote!.Newer == null => Said.Of("remote.error.noSave", Remote.Folder),
        // A save that never got there is the one the changes were made from: they cannot be told from the game's.
        _ when !Remote!.Shared(World.SaveNumber) => Said.Of("remote.msg.changedAlone"),
        _ => Said.Of("remote.msg.changed"),
    };

    /// <summary>An outcome that wrote nothing.</summary>
    private static Outcome NothingSaved(Said why) =>
        new(false, why, false, new WorldWriter.Result(false, why.Shown, null, 0, 0, []) { Report = why });

    /// <summary>An outcome whose save is on the server (with no change waiting: the one written before).</summary>
    private static Outcome Uploaded(Outcome? saved, Said report) => saved != null
        ? saved with { Report = report, Saved = saved.Saved! with { Message = report.Shown, Report = report } }
        : new Outcome(true, report, false, new WorldWriter.Result(true, report.Shown, null, 0, 0, []) { Report = report });

    /// <summary>
    /// The number of the save the game made on the server since, when the changes can be brought onto it; null when
    /// there is none, or when they cannot.
    /// </summary>
    private int? RemoteSaveSince() => Remote is { Newer: int n } r && r.Shared(World.SaveNumber) ? n : null;

    /// <summary>
    /// Puts the server's newer save, read for a replay, in the working copy's place. The world as it was is read from
    /// where it is now until the changes are over.
    /// </summary>
    /// <param name="plan">What <see cref="PrepareReplay"/> worked out from the save downloaded.</param>
    /// <returns>
    /// Lets go of the older copy, once nothing reads it any more; or, when the changes could not be brought over, puts
    /// it back.
    /// </returns>
    private (Action LetGo, Action PutBack) TakeRemoteSave(EditReplay plan)
    {
        var remote = Remote!;
        var world = World;
        var (older, putBack) = remote.TakeNewer();
        world.Directory = older;
        plan.Newer.Directory = remote.Copy;
        return (() => remote.ForgetOlder(older), PutBack);

        void PutBack()
        {
            putBack();
            world.Directory = remote.Copy;
        }
    }
}
