using System.Numerics;
using TerrainEditor.App;
using TerrainEditor.Editing;
using TerrainEditor.Save;
using WorldEditor.Tests;
using Xunit;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// The setup of the tests of work kept against a crash: a copy of the test world, a data folder of their own, and keeping
/// turned on as the editor does when it starts; a crash, and what is left of it. Put back and deleted when disposed.
/// </summary>
internal sealed class RecoveryRun : IDisposable
{
    private readonly string? _dataDir = AppSettings.DataDirOverride;
    private readonly bool _on = RecoveryKeeper.On;
    private readonly TempWorld _world = new();

    /// <summary>The data folder.</summary>
    public string Data { get; } = Path.Combine(Path.GetTempPath(), "vwe-recovery-" + Guid.NewGuid().ToString("N")[..8]);

    /// <summary>The world's folder.</summary>
    public string Dir => _world.Dir;

    public RecoveryRun()
    {
        Directory.CreateDirectory(Data);
        AppSettings.DataDirOverride = Data;
        RecoveryKeeper.On = true;
    }

    /// <summary>The recovery files there are.</summary>
    public static string[] Files => Directory.Exists(RecoveryFile.Folder) ? Directory.GetFiles(RecoveryFile.Folder, "*" + RecoveryFile.Extension) : [];

    /// <summary>What the editor has written when it is killed now, its place let go as the system does.</summary>
    public static void Crash(WorldSession world)
    {
        using var slot = RecoveryFile.Slot.New(HistoryFile.KeyOf(world));
        using var s = world.TakeRecovery(new RecoveryFile.Cache());
        slot.Write(s);
    }

    /// <summary>The one file left for the world, read, and gone.</summary>
    public static RecoveryFile.Contents Left(WorldSession world)
    {
        var (files, unreadable) = RecoveryFile.Find(HistoryFile.KeyOf(world));
        Assert.Empty(unreadable);
        var left = Assert.Single(files);
        using var from = File.OpenRead(left.Slot.Path);
        var contents = RecoveryFile.Read(from, world.RecoveryFit());
        left.Slot.Delete();
        left.Slot.Dispose();
        return contents;
    }

    /// <summary>A rock placed at a point near the world's middle, as one step.</summary>
    public static Vector3 PlaceRock(EditSession s)
    {
        var at = new Vector3(5, s.Scene.Heights[37 * s.Scene.W + 37], 5);
        s.Commit("Place", null, [], [(new NewObject(0, StableHash.Of("Rock_4"), at, Vector3.Zero, 0f), false)]);
        return at;
    }

    /// <summary>Whether the world's save holds a rock at this point.</summary>
    public bool HasRock(Vector3 at) => WorldSave.Load(Dir).ObjectRefs.Any(o => o.Prefab == StableHash.Of("Rock_4") && Vector3.Distance(o.Position, at) < 0.01f);

    /// <inheritdoc/>
    public void Dispose()
    {
        AppSettings.DataDirOverride = _dataDir;
        RecoveryKeeper.On = _on;
        _world.Dispose();
        Directory.Delete(Data, recursive: true);
    }
}
