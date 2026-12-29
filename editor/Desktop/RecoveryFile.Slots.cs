using TerrainEditor.App;

namespace TerrainEditor.Desktop;

internal static partial class RecoveryFile
{
    /// <summary>
    /// The place of one editor's recovery file: the file, and a lock beside it held for as long as that editor uses it
    /// (the system lets go of it when the editor ends, however it ends). So of two editors open at once each has its own
    /// file, and neither offers or deletes the other's: only a file nobody holds is left over from a crash.
    /// </summary>
    internal sealed class Slot : IDisposable
    {
        /// <summary>The lock file, held open.</summary>
        private readonly FileStream _lock;

        /// <summary>Guards the file: written on another thread, deleted at once on the window's.</summary>
        private readonly Lock _gate = new();

        /// <summary>Counts the deletions: a write begun before the last one does not bring the file back.</summary>
        private int _deleted;

        /// <summary>Released or deleted: nothing is written any more.</summary>
        private bool _closed;

        private Slot(string path, FileStream held)
        {
            Path = path;
            _lock = held;
        }

        /// <summary>The recovery file (there or not yet).</summary>
        public string Path { get; }

        /// <summary>A new place for a world's file, or the plot's.</summary>
        /// <param name="key">Its key.</param>
        /// <exception cref="IOException">The data folder cannot be written.</exception>
        public static Slot New(string key)
        {
            Directory.CreateDirectory(Folder);
            string path = System.IO.Path.Combine(Folder, $"{NameOf(key)}-{Guid.NewGuid():N}{Extension}");
            return new Slot(path, new FileStream(LockOf(path), FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None));
        }

        /// <summary>Takes a file left over; null when another editor uses it, or it is gone.</summary>
        /// <param name="path">The recovery file.</param>
        public static Slot? Take(string path)
        {
            FileStream held;
            try
            {
                held = new FileStream(LockOf(path), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            }
            catch (IOException ex)
            {
                Log.CaughtBrief(ex, "taking a recovery file (another editor uses it)");
                return null;
            }
            var slot = new Slot(path, held);
            // What a crash cut short while the file was written anew: nobody writes it any more.
            DropPart(path + ".new");
            // Deleted by the editor that held it, just before.
            if (!File.Exists(path))
            {
                slot.Dispose();
                return null;
            }
            return slot;
        }

        /// <summary>The lock file of a recovery file.</summary>
        internal static string LockOf(string path) => path + ".lock";

        /// <summary>
        /// Writes the file anew: beside the old one, which it takes the place of in one move once it is on disk, so there
        /// is always a whole one. Deleted meanwhile, it is not put back.
        /// </summary>
        /// <exception cref="IOException">The disk is full, or the file cannot be written: the old one stays.</exception>
        public void Write(Snapshot s)
        {
            int turn;
            lock (_gate)
            {
                turn = _deleted;
            }
            string fresh = Path + ".new";
            try
            {
                using (var to = new FileStream(fresh, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    RecoveryFile.Write(s, to);
                    to.Flush(flushToDisk: true);
                }
                lock (_gate)
                {
                    if (!_closed && turn == _deleted)
                    {
                        File.Move(fresh, Path, overwrite: true);
                        return;
                    }
                }
                File.Delete(fresh);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                DropPart(fresh);
                throw;
            }
        }

        /// <summary>Removes what there is of a file that could not be written: a full disk gets its room back.</summary>
        private static void DropPart(string path)
        {
            try
            {
                File.Delete(path);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Log.CaughtBrief(ex, "removing a recovery file cut short");
            }
        }

        /// <summary>Deletes the file: what it held is saved, or not wanted any more. The place stays, for the next one.</summary>
        /// <exception cref="IOException">It cannot be deleted.</exception>
        /// <exception cref="UnauthorizedAccessException">It cannot be deleted.</exception>
        public void Delete()
        {
            lock (_gate)
            {
                _deleted++;
                File.Delete(Path);
            }
        }

        /// <summary>
        /// Puts the file aside under another name, unread: it cannot be read, and is not offered again.
        /// </summary>
        /// <returns>Its new path.</returns>
        public string PutAside()
        {
            string to = Path + ".unreadable";
            lock (_gate)
            {
                File.Move(Path, to, overwrite: true);
            }
            return to;
        }

        /// <summary>Lets go of the place: a file still there is offered the next time.</summary>
        public void Dispose()
        {
            lock (_gate)
            {
                if (_closed)
                {
                    return;
                }
                _closed = true;
                _lock.Dispose();
                try
                {
                    File.Delete(LockOf(Path));
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    // Taken by another editor meanwhile, or left behind: harmless either way.
                    Log.CaughtBrief(ex, "removing a recovery file's lock");
                }
            }
        }
    }

    /// <summary>A file left over from an editor that did not close as it should.</summary>
    /// <param name="Slot">Its place, held.</param>
    /// <param name="Header">What it says of itself.</param>
    internal sealed record Left(Slot Slot, Header Header);

    /// <summary>The files left over for a world, or for the plot, the last written first, each held; and what to say of those that cannot be read.</summary>
    /// <param name="key">Its key.</param>
    public static (List<Left> Files, List<Said> Unreadable) Find(string key)
    {
        var files = new List<Left>();
        var unreadable = new List<Said>();
        if (!Directory.Exists(Folder))
        {
            return (files, unreadable);
        }
        foreach (string path in Directory.GetFiles(Folder, NameOf(key) + "-*" + Extension))
        {
            if (Slot.Take(path) is not { } slot)
            {
                continue;
            }
            try
            {
                using var from = File.OpenRead(path);
                var header = ReadHeader(from);
                if (header.Key == key)
                {
                    files.Add(new Left(slot, header));
                    continue;
                }
                slot.Dispose();
            }
            catch (NewerException ex)
            {
                Log.CaughtBrief(ex, "reading the work kept against a crash (left for the newer editor)");
                slot.Dispose();
                unreadable.Add(Said.Of("recovery.newer", path));
            }
            catch (Exception ex) when (Unreadable(ex))
            {
                unreadable.Add(CannotRead(slot, ex));
            }
        }
        Sweep(key, files);
        files.Sort((a, b) => b.Header.KeptAt.CompareTo(a.Header.KeptAt));
        return (files, unreadable);
    }

    /// <summary>
    /// A file that cannot be read is put aside, so it is said once and the world opens as usual; its place is let go.
    /// One that cannot be put aside either stays where it is, and is said again the next time.
    /// </summary>
    /// <returns>What to tell the user.</returns>
    internal static Said CannotRead(Slot slot, Exception why)
    {
        Log.Caught(why, "reading the work kept against a crash (put aside)");
        var said = Said.Of("recovery.unreadableLeft", why.Message, slot.Path);
        try
        {
            said = Said.Of("recovery.unreadable", why.Message, slot.PutAside());
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Caught(ex, "putting aside a recovery file that cannot be read");
        }
        slot.Dispose();
        return said;
    }

    /// <summary>Clears away what a crash left beside the files: locks with no file, and files cut short while written.</summary>
    /// <param name="key">The world's key, or the plot's.</param>
    /// <param name="held">The files held now, whose locks are in use.</param>
    private static void Sweep(string key, List<Left> held)
    {
        foreach (string path in Directory.GetFiles(Folder, NameOf(key) + "-*" + Extension + ".lock"))
        {
            string file = path[..^".lock".Length];
            if (held.Any(h => h.Slot.Path == file))
            {
                continue;
            }
            try
            {
                // Held by nobody, or it cannot be opened.
                using (new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                {
                    File.Delete(file + ".new");
                }
                if (!File.Exists(file))
                {
                    File.Delete(path);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Log.CaughtBrief(ex, "clearing away an old recovery lock (another editor's, or one this editor holds)");
            }
        }
    }
}
