using TerrainEditor.App;

namespace TerrainEditor.Save;

public sealed partial class RemoteWorld
{
    /// <summary>What the server's world is, compared with what it was when last read or written here.</summary>
    public enum State
    {
        /// <summary>The same save: a save made from it can be uploaded.</summary>
        Same,
        /// <summary>Another save is there (the game saved it since, or someone put another one back).</summary>
        Changed,
        /// <summary>
        /// The same save, with files of another beside it that were not there: the game is writing one, or was stopped as it did.
        /// </summary>
        Saving,
    }

    /// <summary>The files seen when the world was last found being saved: still the same the next time, nothing writes them.</summary>
    private Dictionary<string, RemoteRecord.Known> _seen = [];

    /// <summary>Looks at the server's world before a save.</summary>
    /// <exception cref="RemoteException">The server could not be asked.</exception>
    public State Check()
    {
        Tell(Said.Of("remote.msg.checking"));
        using var files = _connect();
        var state = Compare(List(files), files);
        Refresh();
        return state;
    }

    /// <summary>
    /// Compares the server's folder with the record, which takes in what it finds unchanged: new dates on the same
    /// contents, and an upload whose end was not known that is there after all (<see cref="_record"/> is then another
    /// one: what was read from it before is out of date).
    /// </summary>
    private State Compare(RemoteListing now, IRemoteFiles files)
    {
        Newer = null;
        if (_record is not { } record)
        {
            return State.Changed;
        }
        if (record.Sending is { } sent && now.Committed == sent.Number && now.Committed != record.Number && Arrived(sent, now, files))
        {
            record = TakeUploaded(sent, now);
        }
        if (now.Committed != record.Number || !SameFiles(record, now, files))
        {
            Newer = now.Committed >= 0 ? now.Committed : null;
            return State.Changed;
        }
        var others = Unknown(record, now);
        if (others.Count > 0 && !Same(others, _seen))
        {
            _seen = others;
            return State.Saving;
        }
        // Left as they were since the last look: nothing writes them.
        foreach (var (name, known) in others)
        {
            record.Others[name] = known;
        }
        _seen = [];
        record.Write(Copy);
        return State.Same;
    }

    /// <summary>Whether an upload whose end was not known is on the server whole: every file, and the _main files' contents.</summary>
    private bool Arrived(RemoteRecord.Upload sent, RemoteListing now, IRemoteFiles files) =>
        sent.Files.All(f => now.Files.TryGetValue(f.Key, out var e) && e.Size == f.Value.Size
            && (RemoteListing.NumberOf(f.Key) == null || HashThere(files, e) == f.Value.Hash));

    /// <summary>
    /// Whether the save's files are the ones recorded: the same size and date, or, when only the date differs (a host
    /// that moved or restored the folder), the same contents.
    /// </summary>
    private bool SameFiles(RemoteRecord record, RemoteListing now, IRemoteFiles files)
    {
        foreach (var (name, known) in record.Files.ToList())
        {
            if (!now.Files.TryGetValue(name, out var e) || e.Size != known.Size)
            {
                return false;
            }
            if (e.Modified != known.Modified)
            {
                if (HashThere(files, e) != known.Hash)
                {
                    return false;
                }
                record.Files[name] = known with { Modified = e.Modified };
            }
        }
        return true;
    }

    /// <summary>The save files there that are none of the recorded save's, not seen before or written since.</summary>
    private static Dictionary<string, RemoteRecord.Known> Unknown(RemoteRecord record, RemoteListing now) =>
        now.Files.Values.Where(e => !record.Files.ContainsKey(e.Name) && record.Sending?.New.Contains(e.Name) != true
                && !(record.Others.TryGetValue(e.Name, out var o) && o.Matches(e)))
            .ToDictionary(e => e.Name, e => new RemoteRecord.Known(e.Size, e.Modified));

    /// <summary>Whether two looks saw the same files, of the same sizes and dates.</summary>
    private static bool Same(Dictionary<string, RemoteRecord.Known> a, Dictionary<string, RemoteRecord.Known> b) =>
        a.Count == b.Count && a.All(f => b.TryGetValue(f.Key, out var o) && o == f.Value);

    /// <summary>The hash of a file's contents on the server, read whole.</summary>
    private string HashThere(IRemoteFiles files, RemoteEntry e)
    {
        using var hash = new LimitedStream(null, e.Size);
        files.Read(At(e.Name), hash);
        return hash.Hash();
    }

    /// <summary>The server's save is the one uploaded from now on.</summary>
    /// <returns>The record of it, which takes the older one's place.</returns>
    private RemoteRecord TakeUploaded(RemoteRecord.Upload sent, RemoteListing now)
    {
        var record = new RemoteRecord
        {
            Number = sent.Number,
            Files = sent.Files.ToDictionary(f => f.Key, f => f.Value with { Modified = now.Files[f.Key].Modified }),
            Others = now.Files.Values.Where(e => !sent.Files.ContainsKey(e.Name)).ToDictionary(e => e.Name, e => new RemoteRecord.Known(e.Size, e.Modified)),
        };
        record.Write(Copy);
        _record = record;
        _shared.Add(sent.Number);
        Refresh();
        return record;
    }
}
