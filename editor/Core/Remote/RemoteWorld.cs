using System.Security.Cryptography;
using System.Text;
using TerrainEditor.App;

namespace TerrainEditor.Save;

/// <summary>
/// A world on a server reached by files only (SFTP), and its working copy on this computer. The copy is an ordinary
/// world folder, opened and saved as one; the server's world is only read, until a save made here is uploaded:
/// <list type="number">
/// <item><description><see cref="Prepare"/> downloads the server's save (what did not change since the last time is
/// taken from the copy), and keeps it untouched as a backup beside the copy, where Back to a backup finds it;</description></item>
/// <item><description><see cref="Check"/> compares the server's world with what it was then;</description></item>
/// <item><description><see cref="Send"/> uploads the copy's save, so that the server has a complete one, the old or the
/// new, whenever it is cut short.</description></item>
/// </list>
/// Each connects by itself and closes the connection: a world stays open for hours. Nothing runs on the server.
/// </summary>
public sealed partial class RemoteWorld
{
    /// <summary>Connects to the server's files.</summary>
    private readonly Func<IRemoteFiles> _connect;

    /// <summary>What is known of the server's world: null before the first download.</summary>
    private RemoteRecord? _record;

    /// <summary>
    /// The saves the server and this session have both had: a world read from one of them can have its changes brought
    /// onto the server's newer save. A save that never reached the server cannot: what it holds would be taken for
    /// something the game removed.
    /// </summary>
    private readonly HashSet<int> _shared = [];

    /// <summary>A world on a server.</summary>
    /// <param name="server">What tells the server and the account apart (never shown, nor in a file name).</param>
    /// <param name="folder">The world's folder on the server.</param>
    /// <param name="connect">Connects to the server's files.</param>
    /// <param name="root">Where the working copies are kept; null: in the editor's data folder.</param>
    public RemoteWorld(string server, string folder, Func<IRemoteFiles> connect, string? root = null)
    {
        _connect = connect;
        Folder = folder.TrimEnd('/');
        Name = LocalName(Folder);
        // A folder of its own per server and world: two worlds of one name never share a copy.
        string key = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(server + "\n" + Folder)))[..10];
        _home = Path.Combine(root ?? Path.Combine(AppSettings.DataDir, "server-worlds"), $"{Name}-{key}");
        Copy = Path.Combine(_home, Name);
    }

    /// <summary>The folder on this computer holding the working copy and its backups.</summary>
    private readonly string _home;

    /// <summary>The working copy: a world folder like any other.</summary>
    public string Copy { get; }

    /// <summary>The world's folder name.</summary>
    public string Name { get; }

    /// <summary>The server as the player named it, to say where a save goes.</summary>
    public string Server { get; init; } = "";

    /// <summary>The world's folder on the server.</summary>
    public string Folder { get; }

    /// <summary>Told how a download or an upload goes, from the thread doing it.</summary>
    public Action<Said>? Progress { get; set; }

    /// <summary>The copy holds a save the server has not got (its upload failed, or was never tried).</summary>
    public bool NotUploaded { get; private set; }

    /// <summary>The number of the save the server made since (as last looked at); null when there is none.</summary>
    public int? Newer { get; private set; }

    /// <summary>Where a save not uploaded was put when a download took the copy's place; null when that did not happen.</summary>
    public string? PutAside { get; private set; }

    /// <summary>
    /// The names a new save must not take: those the server's folder has, so that nothing there is ever written over,
    /// and those the game would give its own next save (the next number, each chunk file's next version), so that a
    /// server someone left running and the upload never write one file.
    /// </summary>
    internal HashSet<string> Taken
    {
        get
        {
            if (_record is not { } record)
            {
                return [];
            }
            var taken = new HashSet<string>([.. record.Files.Keys, .. record.Others.Keys, .. record.Sending?.New ?? []], StringComparer.Ordinal)
            {
                RemoteListing.MainFile(record.Number + 1, ".chunks"),
            };
            taken.UnionWith(record.Files.Keys.Select(RemoteListing.NextVersion).OfType<string>());
            return taken;
        }
    }

    /// <summary>Whether the server has had the save of this number, so changes made from it can go onto a newer one.</summary>
    internal bool Shared(int number) => _shared.Contains(number);

    /// <summary>Looks again at whether the copy's save is the server's.</summary>
    internal void Refresh() => NotUploaded = _record != null && Directory.Exists(Copy) && WorldSave.CommittedSave(Copy) != _record.Number;

    /// <summary>
    /// The world's folder name for this computer: the last part of its path, without what a file name cannot have on
    /// some system.
    /// </summary>
    internal static string LocalName(string folder)
    {
        string last = folder[(folder.LastIndexOf('/') + 1)..];
        var name = new StringBuilder();
        foreach (char c in last.Take(60))
        {
            name.Append(char.IsControl(c) || "<>:\"/\\|?*".Contains(c) ? '_' : c);
        }
        // Windows drops dots and spaces at the end, and keeps a few names for devices.
        string safe = name.ToString().Trim().TrimEnd('.', ' ');
        return safe.Length == 0 ? "World" : SafeFile.IsDeviceName(safe) ? "_" + safe : safe;
    }

    /// <summary>The path of one of the world's files on the server.</summary>
    private string At(string name) => Folder + "/" + name;

    /// <summary>The world's folder on the server as it is now.</summary>
    private RemoteListing List(IRemoteFiles files) => new(files.List(Folder.Length == 0 ? "/" : Folder));

    /// <summary>Says how it goes.</summary>
    private void Tell(Said how) => Progress?.Invoke(how);

    /// <summary>A file's contents' hash.</summary>
    private static string HashOf(string path)
    {
        using var s = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(s));
    }
}
