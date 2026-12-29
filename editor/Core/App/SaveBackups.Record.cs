using System.Text.Json;

namespace TerrainEditor.App;

public static partial class SaveBackups
{
    /// <summary>A copy the editor made, as it is written down in the data folder.</summary>
    /// <param name="World">The world's folder (Places.FolderKey).</param>
    /// <param name="Path">The copy's folder.</param>
    /// <param name="Files">Its files, each with its size: a folder that holds anything else is not deleted.</param>
    internal sealed record Copy(string World, string Path, Dictionary<string, long> Files);

    /// <summary>Guards the record: read, changed and written as one.</summary>
    private static readonly Lock Lock = new();

    /// <summary>Where the editor writes down the copies it made (backups.json of the data folder).</summary>
    internal static string RecordPath => Path.Combine(AppSettings.DataDir, "backups.json");

    /// <summary>
    /// The copies written down, oldest first; none when the record is missing or cannot be read (said in the log): the
    /// copies it named are then left where they are.
    /// </summary>
    internal static List<Copy> Recorded()
    {
        try
        {
            return File.Exists(RecordPath)
                ? [.. (JsonSerializer.Deserialize<List<Copy>>(File.ReadAllText(RecordPath)) ?? []).Where(c => c is { World: not null, Path: not null, Files: not null })]
                : [];
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            Log.Caught(ex, "reading the record of the backups made (they are left where they are)");
            return [];
        }
    }

    /// <summary>Writes a copy down, in place of an earlier entry when it is given.</summary>
    /// <param name="copy">The copy.</param>
    /// <param name="was">The folder the entry it replaces names (the same copy while it was being made); null for none.</param>
    private static void Note(Copy copy, string? was = null)
    {
        lock (Lock)
        {
            Write([.. Recorded().Where(c => c.Path != was), copy]);
        }
    }

    /// <summary>Takes folders out of the record: deleted, or not the editor's any more.</summary>
    private static void Forget(HashSet<string> paths)
    {
        lock (Lock)
        {
            Write([.. Recorded().Where(c => !paths.Contains(c.Path))]);
        }
    }

    private static void Write(List<Copy> copies) => SafeFile.WriteAllText(RecordPath, JsonSerializer.Serialize(copies));
}
