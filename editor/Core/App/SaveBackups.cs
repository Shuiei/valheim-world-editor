using System.Globalization;
using System.Text.RegularExpressions;

namespace TerrainEditor.App;

/// <summary>
/// The copy of a world's folder made before the editor's first save of a session, beside the world as
/// &lt;World&gt;_backup_terraineditor-&lt;date&gt;: a name the game takes for a backup of that world (its Manage saves
/// lists it, its own clean-up leaves it), and <see cref="Backups"/> lists for the Region tool. Only the newest few are
/// kept for each world, and only folders this class wrote down as its own are ever deleted (<see cref="SaveBackups"/>'
/// record in the data folder): the copies older editors made, and those made by hand, stay.
/// </summary>
/// <remarks>
/// Editors before 1.14 copied the world at every save. That went once a save checked itself before it removed anything;
/// this copy is for what such a check cannot see, an edit regretted later.
/// </remarks>
public static partial class SaveBackups
{
    /// <summary>What comes after the world's name in a copy's folder name, before its date.</summary>
    internal const string Mark = "_backup_terraineditor-";

    /// <summary>The end of a copy's folder name while it is being made.</summary>
    internal const string Unfinished = ".partial";

    /// <summary>
    /// How many copies are kept for each world (Settings, set as the editor starts); 0: none is made. Off until it is
    /// set, so nothing but the editor itself makes any.
    /// </summary>
    public static int Kept { get; set; }

    /// <summary>
    /// Copies the world's folder beside it, then deletes the oldest copies past <paramref name="keep"/>. The files that
    /// make the folder a world come last and the folder gets its name once all of them are on disk, so a copy cut short
    /// is never taken for a world. The files of the folder itself only: the game keeps nothing in subfolders.
    /// </summary>
    /// <param name="worldDir">The world's folder.</param>
    /// <param name="keep">How many copies to keep for this world, this one included (at least 1).</param>
    /// <returns>The copy's folder.</returns>
    /// <exception cref="IOException">Not enough room, or a file could not be copied: nothing is left of the copy.</exception>
    /// <exception cref="UnauthorizedAccessException">The folder beside the world cannot be written.</exception>
    public static string Make(string worldDir, int keep)
    {
        string world = Path.TrimEndingDirectorySeparator(Path.GetFullPath(worldDir));
        string parent = Path.GetDirectoryName(world) ?? throw new IOException($"{world} has no folder beside it.");
        var files = new DirectoryInfo(world).GetFiles().OrderBy(f => f.Name.StartsWith("_main.", StringComparison.Ordinal)).ThenBy(f => f.Extension == ".chunks").ToList();
        NeedRoom(parent, files.Sum(f => f.Length));
        string to = FreeName(world + Mark + DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture));
        string making = to + Unfinished;
        var sizes = files.ToDictionary(f => f.Name, f => f.Length);
        // Written down before it is there: cut short by a crash, it is known as the editor's, and goes the next time.
        Note(new Copy(Places.FolderKey(world), making, sizes));
        try
        {
            Directory.CreateDirectory(making);
            foreach (var f in files)
            {
                CopyFile(f, Path.Combine(making, f.Name));
            }
            Save.DirectorySync.Flush(making);
            Directory.Move(making, to);
        }
        catch
        {
            DropUnfinished(making);
            throw;
        }
        Note(new Copy(Places.FolderKey(world), to, sizes), making);
        Tidy(world, Math.Max(1, keep), to);
        return to;
    }

    /// <summary>Copies one file, on disk before it returns, and checks it came whole.</summary>
    private static void CopyFile(FileInfo from, string to)
    {
        from.CopyTo(to);
        var copy = new FileInfo(to);
        if (!copy.IsReadOnly)
        {
            using var stream = new FileStream(to, FileMode.Open, FileAccess.Write, FileShare.Read);
            stream.Flush(flushToDisk: true);
        }
        if (copy.Length != from.Length)
        {
            throw new IOException($"{from.Name} was copied as {copy.Length} bytes of {from.Length}: it is being written.");
        }
    }

    /// <summary>
    /// Refuses a copy there is no room for, with as much again left over for the save that follows (a new save stands
    /// beside the old one until it is checked). A drive that does not say how much is free is tried.
    /// </summary>
    private static void NeedRoom(string folder, long bytes)
    {
        long free;
        try
        {
            free = new DriveInfo(folder).AvailableFreeSpace;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            Log.CaughtBrief(ex, "asking how much room is left for a world's backup (tried anyway)");
            return;
        }
        if (free < bytes * 2)
        {
            throw new IOException(Lang.T("save.backup.noRoom", Megabytes(bytes * 2), Megabytes(free)));
        }
    }

    /// <summary>A size in whole megabytes, rounded up.</summary>
    private static long Megabytes(long bytes) => (bytes + (1 << 20) - 1) >> 20;

    /// <summary>The name, or with -1, -2… after it when there is a folder of that name.</summary>
    private static string FreeName(string path)
    {
        string name = path;
        for (int n = 1; Directory.Exists(name) || Directory.Exists(name + Unfinished); n++)
        {
            name = $"{path}-{n}";
        }
        return name;
    }

    /// <summary>What comes after <see cref="Mark"/> in the name of a copy: its date, and a number when there were two in one second.</summary>
    [GeneratedRegex(@"^\d{8}-\d{6}(-\d+)?(\.partial)?$", RegexOptions.CultureInvariant)]
    private static partial Regex Dated();
}
