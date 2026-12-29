using TerrainEditor.App;
using TerrainEditor.Save;

namespace WorldEditor.Tests;

/// <summary>
/// A server's files without a server: a folder of the test's, reached through the same calls as SFTP, that can lose the
/// connection at any change asked of it, refuse to write, or have the game save meanwhile.
/// </summary>
internal sealed class StandInServer : IDisposable
{
    /// <summary>The folder standing for the server's root.</summary>
    public string Root { get; } = Path.Combine(Path.GetTempPath(), "vwe-server-" + Guid.NewGuid().ToString("N")[..10]);

    /// <summary>The world's folder, as the server names it.</summary>
    public const string Folder = "/data/worlds_local/CITest";

    /// <summary>The world's folder on the disk.</summary>
    public string World => Path.Combine(Root, "data", "worlds_local", "CITest");

    /// <summary>The changes asked for and made, in order ("put", "name", "drop" and the file).</summary>
    public List<string> Done { get; } = [];

    /// <summary>How many files were read.</summary>
    public int Reads { get; private set; }

    /// <summary>How many changes are still made before the connection is lost; null: it holds.</summary>
    public int? CutAfter { get; set; }

    /// <summary>The change the connection is lost at is made all the same: only its answer is lost.</summary>
    public bool AnswerLost { get; set; }

    /// <summary>The server refuses every change.</summary>
    public bool ReadOnly { get; set; }

    /// <summary>Called before each change, with it.</summary>
    public Action<string>? Before { get; set; }

    /// <summary>What the server says of its folders, changed as the test wants.</summary>
    public Func<IReadOnlyList<RemoteEntry>, IReadOnlyList<RemoteEntry>> Listed { get; set; } = e => e;

    /// <summary>Whether the connection is lost.</summary>
    private bool _lost;

    /// <summary>A server with the test world.</summary>
    public StandInServer() => TempWorld.CopyDir(Path.Combine(Fixtures.Root, "CITest"), World);

    /// <summary>The connection works again.</summary>
    public void Heal() => (_lost, CutAfter) = (false, null);

    /// <summary>The game saves the world, an object of its own removed.</summary>
    public void GameSaves()
    {
        var w = WorldSave.Load(World);
        var r = WorldWriter.Save(w, [], [w.Objects[^1].Id]);
        Xunit.Assert.True(r.Saved, r.Message);
    }

    /// <summary>Connects.</summary>
    public IRemoteFiles Connect()
    {
        Ask();
        return new Connection(this);
    }

    /// <summary>Refuses to answer once the connection is lost.</summary>
    private void Ask()
    {
        if (_lost)
        {
            throw Lost();
        }
    }

    /// <summary>The connection is gone.</summary>
    private static RemoteException Lost() => new(Said.Raw("The connection was lost.")) { Lost = true };

    /// <summary>Makes a change, unless the connection is lost at it (then half made, not at all, or made without an answer).</summary>
    private void Change(string what, string path, Action make, Action? half = null)
    {
        Ask();
        string done = what + " " + Path.GetFileName(path);
        Before?.Invoke(done);
        if (ReadOnly)
        {
            throw new RemoteException(Said.Raw("Permission denied"));
        }
        bool cut = CutAfter == 0;
        CutAfter -= 1;
        if (cut && !AnswerLost)
        {
            half?.Invoke();
        }
        else
        {
            make();
            Done.Add(done);
        }
        if (cut)
        {
            _lost = true;
            throw Lost();
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (Directory.Exists(Root))
        {
            Directory.Delete(Root, recursive: true);
        }
    }

    /// <summary>One connection.</summary>
    private sealed class Connection(StandInServer server) : IRemoteFiles
    {
        public string Home => "/";

        public string? Identity => "SHA256:standin";

        private string At(string path) => Path.Combine(server.Root, path.TrimStart('/'));

        public IReadOnlyList<RemoteEntry> List(string folder)
        {
            server.Ask();
            var dir = new DirectoryInfo(At(folder));
            return !dir.Exists ? throw new RemoteException(Said.Raw("No such file"))
                : server.Listed([.. dir.GetFileSystemInfos().Select(f => new RemoteEntry(f.Name,
                    f.LinkTarget != null ? RemoteKind.Other : f is DirectoryInfo ? RemoteKind.Folder : RemoteKind.File,
                    f is FileInfo file ? file.Length : 0,
                    // To the second, as SFTP gives them.
                    new DateTime(f.LastWriteTimeUtc.Ticks / TimeSpan.TicksPerSecond * TimeSpan.TicksPerSecond, DateTimeKind.Utc)))]);
        }

        public void Read(string path, Stream target)
        {
            server.Ask();
            server.Reads++;
            target.Write(File.ReadAllBytes(At(path)));
        }

        public void Write(string path, Stream source)
        {
            using var bytes = new MemoryStream();
            source.CopyTo(bytes);
            byte[] all = bytes.ToArray();
            server.Change("put", path, () => File.WriteAllBytes(At(path), all), () => File.WriteAllBytes(At(path), all[..(all.Length / 2)]));
        }

        public void Rename(string path, string newPath) => server.Change("name", newPath, () => File.Move(At(path), At(newPath)));

        public void Delete(string path) => server.Change("drop", path, () => File.Delete(At(path)));

        public void Dispose()
        {
        }
    }
}
