using TerrainEditor.Save;
using Xunit;

namespace WorldEditor.Tests;

/// <summary>A stand-in server's world with its working copy in a folder of the test's, and saves made in it.</summary>
internal sealed class RemoteRun : IDisposable
{
    public StandInServer Server { get; } = new();
    public string Copies { get; } = Path.Combine(Path.GetTempPath(), "vwe-copies-" + Guid.NewGuid().ToString("N")[..10]);
    public RemoteWorld World { get; private set; }

    public RemoteRun() => World = Again();

    /// <summary>The same world opened by another run of the editor (nothing prepared yet).</summary>
    public RemoteWorld Again() => World = new RemoteWorld("user@host:22", StandInServer.Folder, Server.Connect, Copies) { Server = "box" };

    /// <summary>Looks and prepares, as opening does.</summary>
    public RemoteWorld Open(bool goOn = false)
    {
        World.Look();
        World.Prepare(goOn);
        return World;
    }

    /// <summary>Saves a change into the working copy: one more object deleted.</summary>
    public void Save()
    {
        var w = WorldSave.Load(World.Copy);
        var r = WorldWriter.Save(w, [], [w.Objects[0].Id], options: new WorldWriter.Options(KeepBase: true, Taken: World.Taken));
        Assert.True(r.Saved, r.Message);
        World.Refresh();
    }

    /// <summary>A world folder's save: its number, and every file it needs with its contents. Throws when it is not whole.</summary>
    public static string SaveIn(string folder)
    {
        var w = WorldSave.Load(folder);
        var needed = RemoteListing.Needed(w.SaveNumber, File.ReadAllBytes(Path.Combine(folder, RemoteListing.MainFile(w.SaveNumber, ".chunks")))); // nosemgrep
        return string.Join("\n", needed.Select(f => f + " " + Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(Path.Combine(folder, f)))))); // nosemgrep
    }

    /// <summary>The save the server has.</summary>
    public string There => SaveIn(Server.World);

    /// <summary>The save the working copy has.</summary>
    public string Here => SaveIn(World.Copy);

    /// <inheritdoc/>
    public void Dispose()
    {
        Server.Dispose();
        if (Directory.Exists(Copies))
        {
            Directory.Delete(Copies, recursive: true);
        }
    }
}
