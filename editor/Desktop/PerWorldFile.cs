using System.Text.Json;
using TerrainEditor.App;

namespace TerrainEditor.Desktop;

/// <summary>
/// A file of the data folder that keeps a list for each world, by the world's name (saved selections, bookmarks): read
/// whole, a broken one kept aside, and written through a temporary file.
/// </summary>
/// <typeparam name="T">What the lists hold.</typeparam>
/// <param name="name">The file's name, for the log.</param>
/// <param name="path">Where the file is, asked each time.</param>
/// <param name="whole">Whether an entry has all it needs (a hand-edited file may hold anything): others are left out.</param>
internal sealed class PerWorldFile<T>(string name, Func<string> path, Func<T, bool> whole) where T : class
{
    /// <summary>What was wrong with the file at the last read.</summary>
    internal enum Trouble
    {
        /// <summary>Nothing: read, or not there yet.</summary>
        None,
        /// <summary>It is not valid JSON: copied aside with ".bad" after its name, and taken as empty.</summary>
        PutAside,
        /// <summary>It could not be read, or not be copied aside: it is not written over.</summary>
        Unread,
    }

    /// <summary>
    /// Every world's list, by world name; empty when there is no file. One that is not valid JSON is first copied aside
    /// with ".bad" after its name (the next write goes over it) and counts as empty. Null when the file could not be
    /// read, or kept aside: it must not be written over.
    /// </summary>
    /// <param name="trouble">What was wrong with the file.</param>
    public Dictionary<string, List<T>>? Read(out Trouble trouble)
    {
        trouble = Trouble.Unread;
        string text;
        try
        {
            // Read at once: File.Exists says no for a file there that cannot be read, which must not count as none.
            text = File.ReadAllText(path());
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            // None yet: brief.
            Log.CaughtBrief(ex, $"reading {name} (none yet)");
            trouble = Trouble.None;
            return [];
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Caught(ex, $"reading {name} (not saving over it)");
            return null;
        }
        try
        {
            var all = JsonSerializer.Deserialize<Dictionary<string, List<T>>>(text);
            trouble = Trouble.None;
            // A hand-edited file may hold nulls: those entries are left out.
            return all == null ? [] : all.Where(kv => kv.Value != null).ToDictionary(kv => kv.Key, kv => kv.Value.Where(e => e != null && whole(e)).ToList());
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException)
        {
            Log.Caught(ex, $"parsing {name} (kept as {name}.bad, starting from none)");
            try
            {
                File.Copy(path(), path() + ".bad", overwrite: true);
                trouble = Trouble.PutAside;
                return [];
            }
            catch (Exception copy) when (copy is IOException or UnauthorizedAccessException)
            {
                Log.Caught(copy, $"keeping the unreadable {name} as {name}.bad (not saving over it)");
                return null;
            }
        }
    }

    /// <summary>
    /// Writes every world's list through a temporary file, so a write cut short leaves the old file whole; false when the
    /// file could not be written.
    /// </summary>
    public bool Write(Dictionary<string, List<T>> all)
    {
        try
        {
            SafeFile.WriteAllText(path(), JsonSerializer.Serialize(all));
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Caught(ex, $"writing {name}");
            return false;
        }
    }
}
