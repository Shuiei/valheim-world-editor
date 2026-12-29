using TerrainEditor.App;

namespace TerrainEditor.Save;

public sealed partial class RemoteWorld
{
    /// <summary>What a save's largest file may be: the editor reads each whole.</summary>
    private const long LargestFile = 2_000_000_000;

    /// <summary>What a save's index may be: 11 bytes for each chunk file.</summary>
    private const long LargestIndex = 16_000_000;

    /// <summary>What a whole save may be: hundreds of times a large world, and not a disk full.</summary>
    private const long LargestSave = 20_000_000_000;

    /// <summary>Where a download goes until it is whole.</summary>
    private string Incoming => Path.Combine(_home, Name + ".incoming");

    /// <summary>What opening the world meets, found before anything changes.</summary>
    /// <param name="NotUploaded">The copy holds a save the server never got.</param>
    /// <param name="Changed">The server's world is not the one that save was made from any more.</param>
    public sealed record Found(bool NotUploaded, bool Changed);

    /// <summary>Compares the copy kept from last time, if any, with the server's world.</summary>
    /// <exception cref="RemoteException">The server could not be asked, or has no complete save there.</exception>
    public Found Look()
    {
        using var files = _connect();
        var now = List(files);
        NeedSave(now);
        TakeCopy();
        bool changed = Compare(now, files) == State.Changed;
        Refresh();
        return new Found(NotUploaded, changed);
    }

    /// <summary>Refuses a folder without a complete save.</summary>
    private void NeedSave(RemoteListing now)
    {
        if (now.Committed < 0)
        {
            throw new RemoteException(Said.Of("remote.error.noSave", Folder));
        }
    }

    /// <summary>Takes the record of the copy kept from last time; a copy without one is put aside, never lost.</summary>
    private void TakeCopy()
    {
        _record = RemoteRecord.Read(Copy);
        if (_record == null && Directory.Exists(Copy))
        {
            PutAsideCopy();
        }
    }

    /// <summary>
    /// Makes the copy the server's world: as it is when the server's did not change, downloaded otherwise; then keeps
    /// it untouched as a backup.
    /// </summary>
    /// <param name="goOn">
    /// Goes on with the save the server never got, when the server's world is still the one it was made from. Otherwise
    /// that save is put aside, among the world's backups (<see cref="PutAside"/>).
    /// </param>
    /// <exception cref="RemoteException">The server could not be asked, or its world could not be downloaded.</exception>
    public void Prepare(bool goOn)
    {
        using var files = _connect();
        var now = List(files);
        NeedSave(now);
        TakeCopy();
        bool same = Compare(now, files) != State.Changed;
        Refresh();
        if (!(same && NotUploaded && goOn))
        {
            if (NotUploaded || !same || !Whole())
            {
                var record = Fetch(files, now);
                TakeIncoming(record);
            }
            KeepBackup();
        }
        Newer = null;
        _shared.Clear();
        _shared.Add(_record!.Number);
        Refresh();
    }

    /// <summary>Whether the copy still holds the server's save, every file with its contents.</summary>
    private bool Whole() => _record!.Files.All(f =>
        new FileInfo(Path.Combine(Copy, f.Key)) is { Exists: true } file && file.Length == f.Value.Size && HashOf(file.FullName) == f.Value.Hash);

    /// <summary>
    /// Downloads the server's save beside the copy (<see cref="Incoming"/>), which stays as it is; the files the copy
    /// has already are taken from it. Refused when the server's world changes meanwhile.
    /// </summary>
    /// <returns>The record of what was downloaded, written there too.</returns>
    private RemoteRecord Fetch(IRemoteFiles files, RemoteListing now)
    {
        if (Directory.Exists(Incoming))
        {
            Directory.Delete(Incoming, recursive: true);
        }
        Directory.CreateDirectory(Incoming);
        try
        {
            var needed = NeededThere(files, now);
            var record = new RemoteRecord { Number = now.Committed };
            long total = needed.Sum(e => e.Size), done = 0;
            foreach (var e in needed)
            {
                Tell(Said.Of("remote.msg.downloading", Megabytes(done), Megabytes(total)));
                record.Files[e.Name] = new RemoteRecord.Known(e.Size, e.Modified, FromCopy(e) ?? Download(files, e));
                done += e.Size;
            }
            // The game saving meanwhile: files of two saves would be mixed.
            var after = List(files);
            if (after.Committed != now.Committed || needed.Any(e => !after.Files.TryGetValue(e.Name, out var a) || a != e))
            {
                throw new RemoteException(Said.Of("remote.error.savedMeanwhile"));
            }
            record.Others = after.Files.Values.Where(e => !record.Files.ContainsKey(e.Name)).ToDictionary(e => e.Name, e => new RemoteRecord.Known(e.Size, e.Modified));
            record.Write(Incoming);
            return record;
        }
        catch
        {
            DropFolder(Incoming);
            throw;
        }
    }

    /// <summary>The entries of every file the server's save needs, checked before anything large is read.</summary>
    private List<RemoteEntry> NeededThere(IRemoteFiles files, RemoteListing now)
    {
        var index = now.Files[RemoteListing.MainFile(now.Committed, ".chunks")];
        if (index.Size > LargestIndex)
        {
            throw new RemoteException(Said.Of("remote.error.tooLarge", index.Name));
        }
        using var bytes = new MemoryStream();
        using (var taken = new LimitedStream(bytes, index.Size))
        {
            files.Read(At(index.Name), taken);
        }
        List<string> names;
        try
        {
            names = RemoteListing.Needed(now.Committed, bytes.ToArray());
        }
        catch (Exception ex) when (ex is InvalidDataException or EndOfStreamException)
        {
            throw new RemoteException(Said.Of("remote.error.damaged", index.Name), ex);
        }
        var needed = names.Select(n => now.Files.TryGetValue(n, out var e) ? e : throw new RemoteException(Said.Of("remote.error.incomplete", n))).ToList();
        if (needed.FirstOrDefault(e => e.Size is < 0 or > LargestFile) is { } large)
        {
            throw new RemoteException(Said.Of("remote.error.tooLarge", large.Name));
        }
        if (needed.Sum(e => e.Size) > LargestSave)
        {
            throw new RemoteException(Said.Of("remote.error.tooLarge", Name));
        }
        return needed;
    }

    /// <summary>Takes a file from the copy when it has the very one the server has; null when it has not.</summary>
    /// <returns>The hash of its contents.</returns>
    private string? FromCopy(RemoteEntry e)
    {
        string here = Path.Combine(Copy, e.Name);
        if (_record?.Files.TryGetValue(e.Name, out var known) != true || known?.Matches(e) != true || !File.Exists(here) || HashOf(here) != known.Hash)
        {
            return null;
        }
        File.Copy(here, Path.Combine(Incoming, e.Name));
        return known.Hash;
    }

    /// <summary>Downloads one file, refused when it is not the size the server said.</summary>
    /// <returns>The hash of its contents.</returns>
    private string Download(IRemoteFiles files, RemoteEntry e)
    {
        using var file = new FileStream(Path.Combine(Incoming, e.Name), FileMode.CreateNew, FileAccess.Write);
        using var taken = new LimitedStream(file, e.Size);
        files.Read(At(e.Name), taken);
        return taken.Hash();
    }

    /// <summary>A size for the progress line.</summary>
    private static string Megabytes(long bytes) => (bytes / 1_000_000.0).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
}
