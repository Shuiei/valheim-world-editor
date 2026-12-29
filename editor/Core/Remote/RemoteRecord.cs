using System.Text.Json;
using TerrainEditor.App;

namespace TerrainEditor.Save;

/// <summary>
/// What the editor knows of the server's world folder, kept beside the working copy's files (<see cref="FileName"/>,
/// which neither the game nor the editor takes for a save's file): the save there when the two last matched, each file
/// with its size, date and contents' hash. It moves with the folder, so it never speaks of another copy.
/// </summary>
internal sealed class RemoteRecord
{
    /// <summary>Its name in the working copy's folder.</summary>
    internal const string FileName = "server-copy.json";

    /// <summary>The layout's version: another one is not read.</summary>
    private const int CurrentFormat = 1;

    /// <summary>The layout's version.</summary>
    public int Format { get; set; } = CurrentFormat;

    /// <summary>The number of the save the server had.</summary>
    public int Number { get; set; } = -1;

    /// <summary>The files of that save, by name.</summary>
    public Dictionary<string, Known> Files { get; set; } = new(StringComparer.Ordinal);

    /// <summary>The other save files there (an older save's, or one's cut short), by name: seen, and none of that save's.</summary>
    public Dictionary<string, Known> Others { get; set; } = new(StringComparer.Ordinal);

    /// <summary>An upload whose files may have their names on the server already, until it is known how it ended.</summary>
    public Upload? Sending { get; set; }

    /// <summary>A file as the server had it.</summary>
    /// <param name="Size">Its size.</param>
    /// <param name="Modified">When it was last written there.</param>
    /// <param name="Hash">Its contents' SHA-256 (empty: not read).</param>
    public sealed record Known(long Size, DateTime Modified, string Hash = "")
    {
        /// <summary>Whether a listed file has the same size and date.</summary>
        internal bool Matches(RemoteEntry e) => e.Size == Size && e.Modified == Modified;
    }

    /// <summary>A save being uploaded: its number and every file it needs.</summary>
    /// <param name="Number">The save's number.</param>
    /// <param name="Files">Its files, by name (their dates are not known yet).</param>
    /// <param name="New">The names of those the upload puts there.</param>
    public sealed record Upload(int Number, Dictionary<string, Known> Files, List<string> New);

    /// <summary>The record in a working copy; null when there is none, or none that can be read.</summary>
    internal static RemoteRecord? Read(string folder)
    {
        string path = Path.Combine(folder, FileName);
        if (!File.Exists(path))
        {
            return null;
        }
        try
        {
            var r = JsonSerializer.Deserialize<RemoteRecord>(File.ReadAllText(path));
            return r is { Format: CurrentFormat, Number: >= 0, Files: not null, Others: not null } ? r : null;
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            Log.Caught(ex, "reading what a server's world was when it was downloaded (taken as not known)");
            return null;
        }
    }

    /// <summary>Writes it into a working copy.</summary>
    internal void Write(string folder) => SafeFile.WriteAllText(Path.Combine(folder, FileName), JsonSerializer.Serialize(this));
}
