using TerrainEditor.App;

namespace TerrainEditor.Save;

public sealed partial class RemoteWorld
{
    /// <summary>
    /// Uploads the copy's save, when the server's world is still the one it was made from (looked at again here, and once
    /// more before the last step). In the order a save is written on a disk, so that the server has a complete save
    /// whenever this is cut short:
    /// <list type="number">
    /// <item><description>the files the server has not got go up under temporary names, and are read back;</description></item>
    /// <item><description>they get their names, which none of the server's files has (<see cref="Taken"/>);</description></item>
    /// <item><description>the marker (.ok) gets its name: from then on this is the server's save, and not before;</description></item>
    /// <item><description>the older save's files go.</description></item>
    /// </list>
    /// </summary>
    /// <returns><see cref="State.Same"/>: uploaded. Otherwise nothing of the server's save was touched.</returns>
    /// <exception cref="RemoteException">Not uploaded: why. The older save is still the server's, unless the answer to
    /// the very last step was lost, which the next look finds out.</exception>
    public State Send()
    {
        using var files = _connect();
        return SendOver(files);
    }

    /// <summary>Uploads the copy's save over a connection.</summary>
    private State SendOver(IRemoteFiles files)
    {
        Tell(Said.Of("remote.msg.checking"));
        var before = List(files);
        var state = Compare(before, files);
        Refresh();
        if (state != State.Same || !NotUploaded)
        {
            return state;
        }
        int number = WorldSave.CommittedSave(Copy);
        var save = CopySave(number);
        var record = _record!;
        List<string> fresh = [.. save.Keys.Where(n => !(record.Files.TryGetValue(n, out var there) && there.Hash == save[n].Hash))];
        // One the server's own save needs, with other contents: that save would be damaged until the end. The writer
        // takes free names, so this is a copy changed by something else.
        if (fresh.FirstOrDefault(record.Files.ContainsKey) is string needed)
        {
            throw new RemoteException(Said.Of("remote.error.collision", needed));
        }
        var upload = new RemoteRecord.Upload(number, save, fresh);
        // What an earlier try at this save left under its names stays as it is: that try may still end.
        List<string> send = [.. fresh.Where(n => !Whole(n, save[n], before, files))];
        var put = new Dictionary<string, RemoteEntry?>();
        try
        {
            SendFiles(files, before, send, save, put);
            state = NameFiles(files, upload, put);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            TakeBack(files, put, ex);
            throw;
        }
        if (state != State.Same)
        {
            TakeBack(files, put, null);
            return state;
        }
        // An earlier upload turned out to have ended meanwhile: what the server lacks is worked out again from its save.
        // Once at most: that upload is settled now.
        if (_record != record)
        {
            TakeBack(files, put, null);
            return SendOver(files);
        }
        // From here on nothing is taken back: the marker may be there although the answer was lost.
        string marker = RemoteListing.MainFile(number, ".ok");
        files.Rename(At(RemoteListing.UnfinishedPrefix + marker), At(marker));
        var after = List(files);
        if (after.Committed != number || save.Any(f => !after.Files.TryGetValue(f.Key, out var e) || e.Size != f.Value.Size))
        {
            throw new RemoteException(Said.Of("remote.error.notThere"));
        }
        HashSet<string> older = [.. before.Files.Keys, .. record.Files.Keys, .. record.Others.Keys];
        TakeUploaded(upload, after);
        RemoveOlder(files, after, older);
        return State.Same;
    }

    /// <summary>Whether the server's folder has a file with these contents (never the marker, whose name is given last).</summary>
    private bool Whole(string name, RemoteRecord.Known file, RemoteListing there, IRemoteFiles files) =>
        !name.EndsWith(".ok", StringComparison.Ordinal) && there.Files.TryGetValue(name, out var e) && e.Size == file.Size && HashThere(files, e) == file.Hash;

    /// <summary>The save in the copy: each file it needs with its size and its contents' hash.</summary>
    private Dictionary<string, RemoteRecord.Known> CopySave(int number)
    {
        byte[] index = File.ReadAllBytes(Path.Combine(Copy, RemoteListing.MainFile(number, ".chunks")));
        return RemoteListing.Needed(number, index).ToDictionary(n => n, n =>
        {
            string path = Path.Combine(Copy, n);
            return new RemoteRecord.Known(new FileInfo(path).Length, default, HashOf(path));
        });
    }

    /// <summary>Uploads files under temporary names, each read back: what a full disk or a bad line left out shows here.</summary>
    /// <param name="files">The server's files.</param>
    /// <param name="before">The folder as it was, with what an earlier upload left there.</param>
    /// <param name="names">The files to upload.</param>
    /// <param name="save">Every file of the save.</param>
    /// <param name="put">Takes the names put on the server, to take them back if the upload fails.</param>
    private void SendFiles(IRemoteFiles files, RemoteListing before, List<string> names, Dictionary<string, RemoteRecord.Known> save, Dictionary<string, RemoteEntry?> put)
    {
        foreach (string left in before.Unfinished.Keys)
        {
            files.Delete(At(left));
        }
        long total = names.Sum(n => save[n].Size), done = 0;
        foreach (string name in names)
        {
            Tell(Said.Of("remote.msg.uploading", Megabytes(done), Megabytes(total)));
            string temporary = RemoteListing.UnfinishedPrefix + name;
            put[temporary] = null;
            using (var from = File.OpenRead(Path.Combine(Copy, name)))
            {
                files.Write(At(temporary), from);
            }
            if (HashThere(files, new RemoteEntry(temporary, RemoteKind.File, save[name].Size, default)) != save[name].Hash)
            {
                throw new RemoteException(Said.Of("remote.error.notSame", name));
            }
            done += save[name].Size;
        }
    }

    /// <summary>
    /// Gives the uploaded files their names, all but the marker, with a look at the server's world just before (the
    /// upload may have taken minutes) and just after. The names are recorded first: found there later, they are this
    /// upload's. Nothing is named when that look finds an earlier upload there after all (<see cref="_record"/> is then
    /// another one): its files are the server's save.
    /// </summary>
    private State NameFiles(IRemoteFiles files, RemoteRecord.Upload upload, Dictionary<string, RemoteEntry?> put)
    {
        Tell(Said.Of("remote.msg.finishing"));
        var record = _record!;
        var before = List(files);
        var state = Compare(before, files);
        if (state != State.Same || _record != record)
        {
            return state;
        }
        // What an earlier upload cut short left under its names is an older save's from now on.
        foreach (string left in record.Sending?.New ?? [])
        {
            if (before.Files.TryGetValue(left, out var e))
            {
                record.Others[left] = new RemoteRecord.Known(e.Size, e.Modified);
            }
        }
        record.Sending = upload;
        record.Write(Copy);
        foreach (string name in upload.New.Where(n => !n.EndsWith(".ok", StringComparison.Ordinal) && put.ContainsKey(RemoteListing.UnfinishedPrefix + n)))
        {
            // Left by a save cut short, with other contents: no complete save needs it.
            if (before.Files.ContainsKey(name))
            {
                files.Delete(At(name));
            }
            string temporary = RemoteListing.UnfinishedPrefix + name;
            files.Rename(At(temporary), At(name));
            put.Remove(temporary);
            put[name] = before.Unfinished.GetValueOrDefault(temporary);
        }
        var named = List(files);
        state = Compare(named, files);
        // The marker says that every file is there.
        if (state == State.Same && upload.Files.Any(f => !f.Key.EndsWith(".ok", StringComparison.Ordinal) && !(named.Files.TryGetValue(f.Key, out var e) && e.Size == f.Value.Size)))
        {
            throw new RemoteException(Said.Of("remote.error.notThere"));
        }
        return state;
    }

    /// <summary>
    /// Takes back what an upload that failed before its last step put on the server. What cannot be (the connection is
    /// gone) stays there, harmless without the marker; the next upload removes it. A file the server's save needs is
    /// never one of them.
    /// </summary>
    /// <param name="files">The server's files.</param>
    /// <param name="put">What was put there: under its name, as it was then, since a file written there since is not the upload's.</param>
    /// <param name="why">What failed; null when the server's world changed.</param>
    private void TakeBack(IRemoteFiles files, Dictionary<string, RemoteEntry?> put, Exception? why)
    {
        if (why is RemoteException { Lost: true })
        {
            return;
        }
        RemoteListing now;
        try
        {
            now = List(files);
        }
        catch (RemoteException ex)
        {
            Log.CaughtBrief(ex, "looking at what an upload that failed put on the server (left there)");
            return;
        }
        foreach (string name in now.Unfinished.Keys.Where(put.ContainsKey)
            .Concat(now.Files.Values.Where(e => _record?.Files.ContainsKey(e.Name) != true && put.TryGetValue(e.Name, out var was) && was != null && was.Size == e.Size && was.Modified == e.Modified).Select(e => e.Name)))
        {
            try
            {
                files.Delete(At(name));
            }
            catch (RemoteException ex)
            {
                Log.CaughtBrief(ex, "taking back a file of an upload that failed (left on the server, the next upload removes it)");
                if (ex.Lost)
                {
                    return;
                }
            }
        }
    }

    /// <summary>
    /// Removes what the new save took the place of: the _main files of older saves, each marker first so that none
    /// passes for complete with files missing, and the chunk files the save does not name. Only files seen there before.
    /// One that cannot be removed stays, which the game does not mind, and is said in the log.
    /// </summary>
    /// <param name="files">The server's files.</param>
    /// <param name="there">What the folder holds now.</param>
    /// <param name="seen">The names seen there before the upload got its names.</param>
    private void RemoveOlder(IRemoteFiles files, RemoteListing there, HashSet<string> seen)
    {
        var record = _record!;
        var kept = new HashSet<int>();
        var older = there.Files.Keys.Where(n => seen.Contains(n) && !record.Files.ContainsKey(n) && !(RemoteListing.NumberOf(n) > record.Number))
            .OrderBy(n => n.EndsWith(".ok", StringComparison.Ordinal) ? 0 : n.EndsWith(".chunk", StringComparison.Ordinal) ? 2 : 1).ToList();
        foreach (string name in older)
        {
            int? number = RemoteListing.NumberOf(name);
            // Its marker stayed: so do its files, and the chunk files it may name.
            if (kept.Count > 0 && (number == null || kept.Contains(number.Value)))
            {
                continue;
            }
            try
            {
                files.Delete(At(name));
                record.Others.Remove(name);
            }
            catch (RemoteException ex)
            {
                Log.Caught(ex, "removing an older save's file from the server after an upload (left there)");
                if (ex.Lost)
                {
                    break;
                }
                if (number is int n && name.EndsWith(".ok", StringComparison.Ordinal))
                {
                    kept.Add(n);
                }
            }
        }
        record.Write(Copy);
    }
}
