using System.Globalization;
using TerrainEditor.App;

namespace TerrainEditor.Save;

public sealed partial class RemoteWorld
{
    /// <summary>How many downloads are kept as backups, the newest; saves never uploaded are kept until the player removes them.</summary>
    internal const int KeptBackups = 5;

    /// <summary>
    /// A backup's name, as Back to a backup lists it (<see cref="Backups"/>): what it is, and when. Of two in one second
    /// the later has the higher number, also when one between them is gone.
    /// </summary>
    private string BackupPath(string what)
    {
        string name = $"{Name}_backup_{what}-{DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture)}";
        int last = Directory.GetDirectories(_home, name + "*").Select(d => Number(Path.GetFileName(d), name.Length)).DefaultIfEmpty(0).Max();
        return Path.Combine(_home, last == 0 ? name : $"{name}-{last + 1}");
    }

    /// <summary>The number a backup has among those of its second: after the name's first part, 1 when it has none.</summary>
    /// <param name="name">The folder's name.</param>
    /// <param name="stem">How long the name is without the number.</param>
    private static int Number(string name, int stem) =>
        name.Length > stem + 1 && int.TryParse(name.AsSpan(stem + 1), NumberStyles.None, CultureInfo.InvariantCulture, out int n) ? n : 1;

    /// <summary>
    /// Keeps the save just downloaded, untouched, among the world's backups; not when the newest one kept is that very
    /// save. The oldest past <see cref="KeptBackups"/> go.
    /// </summary>
    private void KeepBackup()
    {
        var kept = Kept();
        if (kept.Count > 0 && IsSave(kept[0]))
        {
            return;
        }
        Tell(Said.Of("remote.msg.backup"));
        // Under another name until it is whole: a copy cut short is never taken for a backup.
        string making = Path.Combine(_home, Name + ".making");
        DropFolder(making);
        Directory.CreateDirectory(making);
        foreach (string name in _record!.Files.Keys)
        {
            File.Copy(Path.Combine(Copy, name), Path.Combine(making, name));
        }
        string made = BackupPath("server");
        Directory.Move(making, made);
        // Never the one just made, whatever the clock said (set back, or summer time over).
        foreach (string old in Kept().Where(b => b != made).Skip(KeptBackups - 1))
        {
            DropFolder(old);
        }
    }

    /// <summary>The downloads kept as backups, newest first: by the date in their names, then the number after it.</summary>
    private List<string> Kept()
    {
        int stem = $"{Name}_backup_server-yyyyMMdd-HHmmss".Length;
        return [.. Directory.GetDirectories(_home, Name + "_backup_server-*").Select(d => (Path: d, Name: Path.GetFileName(d)))
            .OrderByDescending(d => d.Name[..Math.Min(stem, d.Name.Length)], StringComparer.Ordinal).ThenByDescending(d => Number(d.Name, stem))
            .Select(d => d.Path)];
    }

    /// <summary>Whether a backup is the save the record speaks of: its files, and the _main ones' contents.</summary>
    private bool IsSave(string backup) => _record!.Files.All(f =>
        new FileInfo(Path.Combine(backup, f.Key)) is { Exists: true } file && file.Length == f.Value.Size
        && (RemoteListing.NumberOf(f.Key) == null || HashOf(file.FullName) == f.Value.Hash));

    /// <summary>Puts the copy among the world's backups (it holds a save the server never got, or nobody knows what it is).</summary>
    private void PutAsideCopy()
    {
        string aside = BackupPath("notuploaded");
        Directory.Move(Copy, aside);
        File.Delete(Path.Combine(aside, RemoteRecord.FileName));
        PutAside = aside;
    }

    /// <summary>The download takes the copy's place: the copy goes, or aside when it holds a save the server never got.</summary>
    private void TakeIncoming(RemoteRecord record)
    {
        if (NotUploaded)
        {
            PutAsideCopy();
        }
        else if (Directory.Exists(Copy))
        {
            Directory.Delete(Copy, recursive: true);
        }
        Directory.Move(Incoming, Copy);
        _record = record;
        _seen = [];
        Refresh();
    }

    /// <summary>
    /// Downloads the save the server made since, beside the copy: the changes waiting are worked out against it, and
    /// <see cref="TakeNewer"/> then puts it in the copy's place.
    /// </summary>
    /// <returns>The folder it is in.</returns>
    /// <exception cref="RemoteException">The server could not be asked, or its world could not be downloaded.</exception>
    public string FetchNewer()
    {
        using var files = _connect();
        var now = List(files);
        NeedSave(now);
        _newer = Fetch(files, now);
        return Incoming;
    }

    /// <summary>What <see cref="FetchNewer"/> downloaded.</summary>
    private RemoteRecord? _newer;

    /// <summary>
    /// Puts the newer save in the copy's place. The copy as it was stays readable where this says (the changes being
    /// brought over are still read from it) until <see cref="ForgetOlder"/>.
    /// </summary>
    /// <returns>The folder the older copy is in now, and what puts everything back as it was.</returns>
    /// <exception cref="IOException">A folder could not be moved: the copy is as it was.</exception>
    internal (string Older, Action PutBack) TakeNewer()
    {
        var record = _newer ?? throw new InvalidOperationException("No newer save was downloaded.");
        // One never uploaded goes among the backups, as when the world is opened again.
        string aside = NotUploaded ? BackupPath("notuploaded") : Path.Combine(_home, Name + ".older");
        if (!NotUploaded)
        {
            DropFolder(aside);
        }
        Directory.Move(Copy, aside);
        try
        {
            Directory.Move(Incoming, Copy);
        }
        catch
        {
            Directory.Move(aside, Copy);
            throw;
        }
        var was = (_record, _seen, Newer, PutAside, Shared: _shared.ToList());
        PutAside = NotUploaded ? aside : null;
        (_record, _newer, _seen, Newer) = (record, null, [], null);
        _shared.Clear();
        _shared.Add(record.Number);
        Refresh();
        return (aside, PutBack);

        void PutBack()
        {
            Directory.Move(Copy, Incoming);
            Directory.Move(aside, Copy);
            (_record, _seen, Newer, PutAside) = (was._record, was._seen, was.Newer, was.PutAside);
            _shared.Clear();
            _shared.UnionWith(was.Shared);
            Refresh();
        }
    }

    /// <summary>
    /// The older copy is not read any more: it goes, unless it is kept as a backup. The newer save is kept untouched as
    /// one too; failing to is said in the log (the save itself is in place).
    /// </summary>
    /// <param name="older">What <see cref="TakeNewer"/> gave.</param>
    internal void ForgetOlder(string older)
    {
        try
        {
            if (PutAside == older)
            {
                File.Delete(Path.Combine(older, RemoteRecord.FileName));
            }
            else
            {
                DropFolder(older);
            }
            KeepBackup();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Caught(ex, "keeping the server's newer save as a backup (none is made)");
        }
    }

    /// <summary>Removes a folder of the editor's own; what cannot be removed stays, said in the log.</summary>
    private static void DropFolder(string folder)
    {
        try
        {
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, recursive: true);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Caught(ex, "removing a folder of a server's world (left behind)");
        }
    }
}
