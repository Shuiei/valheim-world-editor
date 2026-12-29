using System.Globalization;
using System.Text.RegularExpressions;
using TerrainEditor.App;

namespace TerrainEditor.Save;

/// <summary>
/// A world's folder on a server as it is now: the files a world's save has, by name. Whatever else is there is left
/// out, and never touched: only names a save's files have are taken, so none leads out of the folder.
/// </summary>
internal sealed partial class RemoteListing
{
    /// <summary>The save files there, by name.</summary>
    internal Dictionary<string, RemoteEntry> Files { get; } = new(StringComparer.Ordinal);

    /// <summary>The files an upload has there under a temporary name, by that name.</summary>
    internal Dictionary<string, RemoteEntry> Unfinished { get; } = new(StringComparer.Ordinal);

    /// <summary>The newest complete save's number (the highest with its index and its marker, as the game takes it); -1: none.</summary>
    internal int Committed { get; } = -1;

    /// <summary>What an upload's temporary names start with: nothing the game or the editor takes for a save's file.</summary>
    internal const string UnfinishedPrefix = "vwe-upload.";

    /// <summary>A save's _main file: its number, plain digits, then what it is.</summary>
    [GeneratedRegex(@"\A_main\.(0|[1-9][0-9]{0,8})\.(?:chunks|db2|fwl2|ok)\z", RegexOptions.CultureInvariant)]
    private static partial Regex MainName();

    /// <summary>A chunk file, as <see cref="ChunkFile.NameFor"/> names it.</summary>
    [GeneratedRegex(@"\A([0-9a-f]{2}_[0-9a-f]{2}__[0-9]{1,3}_)([0-9]{1,10})\.chunk\z", RegexOptions.CultureInvariant)]
    private static partial Regex ChunkName();

    /// <summary>Takes what a folder holds.</summary>
    /// <param name="entries">Its entries, as the server gives them.</param>
    /// <exception cref="RemoteException">A save's file is a link or a folder.</exception>
    internal RemoteListing(IEnumerable<RemoteEntry> entries)
    {
        foreach (var e in entries)
        {
            if (e.Kind == RemoteKind.File && e.Name.StartsWith(UnfinishedPrefix, StringComparison.Ordinal) && IsSaveFile(e.Name[UnfinishedPrefix.Length..]))
            {
                Unfinished[e.Name] = e;
                continue;
            }
            if (!IsSaveFile(e.Name))
            {
                continue;
            }
            if (e.Kind != RemoteKind.File)
            {
                throw new RemoteException(Said.Of("remote.error.notFile", e.Name));
            }
            Files[e.Name] = e;
        }
        foreach (string name in Files.Keys)
        {
            if (name.EndsWith(".ok", StringComparison.Ordinal) && NumberOf(name) is int n && n > Committed && Files.ContainsKey(MainFile(n, ".chunks")))
            {
                Committed = n;
            }
        }
    }

    /// <summary>Whether a name is one a world's save gives its files (so it holds no separator, and is no other folder's).</summary>
    internal static bool IsSaveFile(string name) => MainName().IsMatch(name) || ChunkName().IsMatch(name);

    /// <summary>The save number in a _main file's name; null for any other name.</summary>
    internal static int? NumberOf(string name) =>
        MainName().Match(name) is { Success: true } m ? int.Parse(m.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture) : null;

    /// <summary>The name the next version of a chunk file has; null for another file's name.</summary>
    internal static string? NextVersion(string name) =>
        ChunkName().Match(name) is { Success: true } m && uint.TryParse(m.Groups[2].Value, NumberStyles.None, CultureInfo.InvariantCulture, out uint v) && v < uint.MaxValue
            ? string.Create(CultureInfo.InvariantCulture, $"{m.Groups[1].Value}{v + 1}.chunk") : null;

    /// <summary>The name of a save's _main file.</summary>
    internal static string MainFile(int number, string extension) => string.Create(CultureInfo.InvariantCulture, $"_main.{number}{extension}");

    /// <summary>What a save number's _main files end with, the marker last.</summary>
    internal static readonly string[] MainExtensions = [".chunks", ".db2", ".fwl2", ".ok"];

    /// <summary>
    /// Every file a save needs, the marker last: its _main files and the chunk files its index names (made from the
    /// index's numbers, not taken as text).
    /// </summary>
    /// <param name="number">The save's number.</param>
    /// <param name="index">Its index (_main.&lt;n&gt;.chunks).</param>
    /// <exception cref="InvalidDataException">The index is damaged.</exception>
    /// <exception cref="EndOfStreamException">The index is cut short.</exception>
    internal static List<string> Needed(int number, byte[] index)
    {
        using var r = new ValheimReader(new MemoryStream(index));
        r.ReadShort();
        r.ReadInt();
        // Each: chunk (2), size (1), version (4), object count (4), as WorldSave reads them.
        int count = r.ReadCount(11);
        var names = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < count; i++)
        {
            names.Add(ChunkFile.NameFor(r.ReadUShort(), r.ReadByte(), r.ReadUInt()));
            r.ReadInt();
        }
        return [.. names, .. MainExtensions.Select(e => MainFile(number, e))];
    }
}
