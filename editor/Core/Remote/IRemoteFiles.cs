using TerrainEditor.App;

namespace TerrainEditor.Save;

/// <summary>
/// The files of a server, as its file access gives them (SFTP: <see cref="SftpFiles"/>; the tests' stand-in): only
/// what a world's download and upload need. One connection; every call waits for the server's answer.
/// </summary>
/// <remarks>Every call throws <see cref="RemoteException"/> when the server cannot be asked or refuses.</remarks>
public interface IRemoteFiles : IDisposable
{
    /// <summary>The folder the account starts in.</summary>
    string Home { get; }

    /// <summary>What proves the server's identity (its SSH host key's fingerprint), null when there is none.</summary>
    string? Identity { get; }

    /// <summary>What a folder holds, its links as links (not what they lead to).</summary>
    /// <param name="folder">The folder.</param>
    IReadOnlyList<RemoteEntry> List(string folder);

    /// <summary>Reads a whole file into a stream; what the stream throws goes on to the caller.</summary>
    /// <param name="path">The file.</param>
    /// <param name="target">Where its bytes go.</param>
    void Read(string path, Stream target);

    /// <summary>Writes a file, over one there.</summary>
    /// <param name="path">The file.</param>
    /// <param name="source">Its bytes.</param>
    void Write(string path, Stream source);

    /// <summary>Renames a file; refused when the new name is taken.</summary>
    /// <param name="path">Its path now.</param>
    /// <param name="newPath">Its new path.</param>
    void Rename(string path, string newPath);

    /// <summary>Removes a file.</summary>
    /// <param name="path">The file.</param>
    void Delete(string path);
}

/// <summary>What an entry of a server's folder is.</summary>
public enum RemoteKind
{
    /// <summary>A file.</summary>
    File,
    /// <summary>A folder.</summary>
    Folder,
    /// <summary>A link, a device or anything else: never followed.</summary>
    Other,
}

/// <summary>One entry of a server's folder.</summary>
/// <param name="Name">Its name, as the server gives it (not to be trusted).</param>
/// <param name="Kind">What it is.</param>
/// <param name="Size">A file's size in bytes.</param>
/// <param name="Modified">When it was last written (UTC, to the second).</param>
public sealed record RemoteEntry(string Name, RemoteKind Kind, long Size, DateTime Modified);

/// <summary>A server's files could not be read or changed: why, for the player.</summary>
/// <param name="why">Why, in both languages.</param>
/// <param name="inner">What went wrong underneath.</param>
public sealed class RemoteException(Said why, Exception? inner = null) : IOException(why.Shown, inner)
{
    /// <summary>Why, in the language in use and in English.</summary>
    public Said Why { get; } = why;

    /// <summary>The connection is gone (or could not be made): nothing more can be asked on it.</summary>
    public bool Lost { get; init; }
}
