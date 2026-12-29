using Avalonia.Headless.XUnit;
using TerrainEditor.App;
using TerrainEditor.Editing;
using TerrainEditor.Save;
using WorldEditor.Tests;
using Xunit;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// A server's world in the window (MainWindow.Remote): Save says where it goes, a save not uploaded is asked about
/// before the world is left, one put aside is told, and a world the game saved meanwhile is offered to be taken over.
/// </summary>
[Collection("DataDir")]
public sealed class MainWindowRemoteTests : IDisposable
{
    private readonly StandInServer _server = new();
    private readonly string _copies = Path.Combine(Path.GetTempPath(), "vwe-copies-" + Guid.NewGuid().ToString("N")[..10]);

    /// <inheritdoc/>
    public void Dispose()
    {
        _server.Dispose();
        if (Directory.Exists(_copies))
        {
            Directory.Delete(_copies, recursive: true);
        }
    }

    /// <summary>The server's world, downloaded; a save never uploaded is put aside.</summary>
    private WorldSession Download()
    {
        var remote = new RemoteWorld("user@host:22", StandInServer.Folder, _server.Connect, _copies) { Server = "box" };
        remote.Look();
        remote.Prepare(goOn: false);
        return WorldSession.OpenRemote(remote);
    }

    /// <summary>One world setting changed.</summary>
    private static void TurnOn(WorldSession w, string key) =>
        Assert.True(w.ChangeSettings(w.Edits.Settings.With(new KeyEdit(key, key, Setting: true)), Said.Raw(key)));

    [AvaloniaFact]
    public async Task ASaveNotUploadedIsAskedAboutUntilItIsOnTheServer()
    {
        using var r = new WorldWindowRun();
        var questions = new List<string>();
        r.W.ConfirmSave = text => { questions.Add(text); return Task.FromResult(true); };
        await r.W.OpenWorld(() => Task.Run(Download), "Opening…");
        var w = r.W.World!;
        TurnOn(w, "nomap");
        _server.CutAfter = 0;

        await r.W.SaveWorld();

        Assert.Equal(Lang.T("remote.ask.save.text", "1 world setting(s)", "box", StandInServer.Folder), Assert.Single(questions));
        Assert.Contains("Not uploaded to the server: The connection was lost.", Assert.Single(r.Told));
        // Nothing is unsaved, but the server does not have it: leaving and quitting ask all the same.
        string leave = Lang.T("remote.ask.leave.text", "box");
        await r.W.LeaveWorld();
        r.W.Close();
        Assert.Equal([leave, leave], r.Asked);
        Assert.Same(w, r.W.World);
        // With something unsaved too, both are said.
        TurnOn(w, "fire");
        await r.W.LeaveWorld();
        Assert.Equal(Lang.T("save.ask.leave.text", "1 world setting(s)") + "\n\n" + leave, r.Asked[^1]);
        Assert.NotNull(w.UndoSettings());
        Assert.False(w.Pending.Any);

        _server.Heal();
        await r.W.SaveWorld();

        Assert.Equal(Lang.T("remote.ask.upload.text", "box", StandInServer.Folder), questions[^1]);
        Assert.Contains("Uploaded to box and checked", r.Told[^1]);
        Assert.Contains("nomap", WorldSave.Load(_server.World).StartingGlobalKeys);
        await r.W.LeaveWorld();
        Assert.Equal(3, r.Asked.Count);
        Assert.Null(r.W.World);
    }

    [AvaloniaFact]
    public async Task ASavePutAsideIsTold()
    {
        using (var first = Download())
        {
            TurnOn(first, "nomap");
            _server.CutAfter = 0;
            Assert.True(first.SaveRemote(first.Save).Done);
            _server.Heal();
        }
        using var r = new WorldWindowRun();

        await r.W.OpenWorld(() => Task.Run(Download), "Opening…");

        string aside = r.W.World!.Remote!.PutAside!;
        Assert.Contains("nomap", WorldSave.Load(aside).StartingGlobalKeys);
        Assert.Equal(Lang.T("remote.msg.putAside", Path.GetFileName(aside)), Assert.Single(r.Told));
        Assert.False(r.W.World.NotUploaded);
    }

    [AvaloniaFact]
    public async Task AWorldTheGameSavedMeanwhileIsLeftAsItIsWhenTheOfferIsRefused()
    {
        using var r = new WorldWindowRun();
        await r.W.OpenWorld(() => Task.Run(Download), "Opening…");
        TurnOn(r.W.World!, "nomap");
        _server.GameSaves();
        int game = WorldSave.CommittedSave(_server.World);

        await r.W.SaveWorld();

        Assert.Equal(Lang.T("remote.ask.replay.text", game), Assert.Single(r.Asked));
        Assert.Equal(Lang.T("remote.msg.changed"), Assert.Single(r.Told));
        Assert.Equal(game, WorldSave.CommittedSave(_server.World));
        Assert.Equal(1, r.W.World!.Pending.Settings);
    }
}
