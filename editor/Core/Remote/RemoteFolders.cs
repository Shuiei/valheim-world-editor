using System.Diagnostics;
using TerrainEditor.App;

namespace TerrainEditor.Save;

/// <summary>
/// Finds the worlds on a server reached by files only, from a folder the player gives or from where the account
/// starts: hosts keep them at different places, and the player need not know which.
/// </summary>
public static class RemoteFolders
{
    /// <summary>A world found on a server.</summary>
    /// <param name="Path">Its folder there.</param>
    /// <param name="Name">The folder's name.</param>
    /// <param name="Saved">When its newest complete save was written (UTC).</param>
    public sealed record Found(string Path, string Name, DateTime Saved);

    /// <summary>How many folders are looked into, and for how long: a server's whole disk may be readable.</summary>
    private const int MostFolders = 300;

    /// <summary>How long the search goes on.</summary>
    private static readonly TimeSpan Longest = TimeSpan.FromSeconds(40);

    /// <summary>How deep under the first folder worlds are looked for.</summary>
    private const int Deepest = 9;

    /// <summary>The names on the way to the worlds, looked into first, the nearest to them first.</summary>
    private static readonly string[] Likely = ["worlds_local", "worlds", "valheim", "irongate", "unity3d", ".config", "save", "saves", "savedir", "config", "data", "home", "serverfiles", "server"];

    /// <summary>Folders that hold the game or the system, never a world.</summary>
    private static readonly HashSet<string> Never = new(StringComparer.OrdinalIgnoreCase)
    {
        "bepinex", "valheim_server_data", "monobleedingedge", "steamapps", "steamcmd", "proc", "sys", "dev", "usr", "lib", "lib64", "bin", "sbin", "etc", "boot", "run", "tmp", "node_modules", ".git", ".cache",
    };

    /// <summary>Finds worlds: the folder itself when it is one, else those in it, however deep.</summary>
    /// <param name="files">The server's files.</param>
    /// <param name="folder">Where to look; empty: from where the account starts.</param>
    /// <returns>The worlds, the last saved first; the game's own backups are left out.</returns>
    /// <exception cref="RemoteException">The first folder cannot be read, or the connection is lost.</exception>
    public static List<Found> Find(IRemoteFiles files, string? folder)
    {
        string start = string.IsNullOrWhiteSpace(folder) ? files.Home : folder.Trim();
        start = start.Length > 1 ? start.TrimEnd('/') : start;
        var found = new List<Found>();
        var next = new PriorityQueue<(string Path, int Depth), (int, int)>();
        next.Enqueue((start, 0), (0, 0));
        var clock = Stopwatch.StartNew();
        for (int i = 0; i < MostFolders && clock.Elapsed < Longest && next.TryDequeue(out var at, out _); i++)
        {
            IReadOnlyList<RemoteEntry> entries;
            try
            {
                entries = files.List(at.Path);
            }
            catch (RemoteException ex) when (at.Depth > 0 && !ex.Lost)
            {
                Log.CaughtBrief(ex, "looking for worlds in a folder of the server (skipped)");
                continue;
            }
            if (SavedAt(entries) is { } saved)
            {
                found.Add(new Found(at.Path, NameOf(at.Path), saved));
                continue;
            }
            foreach (var e in entries.Where(e => e.Kind == RemoteKind.Folder && at.Depth < Deepest && Enters(e.Name)))
            {
                int likely = Array.IndexOf(Likely, e.Name.ToLowerInvariant());
                next.Enqueue((at.Path.TrimEnd('/') + "/" + e.Name, at.Depth + 1), (likely < 0 ? Likely.Length : likely, at.Depth + 1));
            }
        }
        return [.. found.OrderByDescending(f => f.Saved)];
    }

    /// <summary>
    /// Whether a folder is looked into: its name must be one name (no separator, no way up, nothing that breaks a line),
    /// not a backup's, and not one of the game's own folders.
    /// </summary>
    private static bool Enters(string name) =>
        name.Length > 0 && name is not ("." or "..") && !name.Any(c => c is '/' or '\\' || char.IsControl(c))
        && !name.Contains("_backup_", StringComparison.Ordinal) && !Never.Contains(name);

    /// <summary>When a folder's world was saved; null when it holds none that is complete.</summary>
    private static DateTime? SavedAt(IReadOnlyList<RemoteEntry> entries)
    {
        var files = entries.Where(e => e.Kind == RemoteKind.File).ToList();
        var indexes = files.Select(e => RemoteListing.NumberOf(e.Name) is int n && e.Name.EndsWith(".chunks", StringComparison.Ordinal) ? n : -1).Where(n => n >= 0).ToHashSet();
        return files.Where(e => e.Name.EndsWith(".ok", StringComparison.Ordinal) && RemoteListing.NumberOf(e.Name) is int n && indexes.Contains(n))
            .Select(e => (DateTime?)e.Modified).Max();
    }

    /// <summary>A path's last part.</summary>
    private static string NameOf(string path) => path.TrimEnd('/') is { Length: > 0 } p ? p[(p.LastIndexOf('/') + 1)..] : path;
}
