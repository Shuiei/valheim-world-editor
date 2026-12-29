using Avalonia.Headless.XUnit;
using TerrainEditor.App;
using Xunit;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// Work kept against a crash in the window (MainWindow.Recovery): offered when its world is opened again, with how much
/// there is and from when; brought back, thrown away or left for later as answered; and the file gone once the changes
/// are saved, undone by Discard, or left behind on purpose.
/// </summary>
[Collection("DataDir")]
public sealed class MainWindowRecoveryTests : IDisposable
{
    private readonly RecoveryRun _run = new();
    private readonly int _backups = SaveBackups.Kept;

    /// <summary>What the window asked and told, in order.</summary>
    private readonly List<string> _asked = [], _told = [];

    /// <inheritdoc/>
    public void Dispose()
    {
        SaveBackups.Kept = _backups;
        _run.Dispose();
    }

    /// <summary>A window with the world opened after a crash, its offer answered so (and any other question Yes).</summary>
    private async Task<MainWindow> Opened(RecoveryAnswer answer)
    {
        var w = new MainWindow(load: false) { Width = 1600, Height = 1000 };
        w.Show();
        w.AskRecovery = (_, text) => { _asked.Add(text); return Task.FromResult(answer); };
        w.Ask = (_, text, _, _) => { _asked.Add(text); return Task.FromResult(true); };
        w.Tell = text => { _told.Add(text); return Task.CompletedTask; };
        w.ConfirmSave = _ => Task.FromResult(true);
        await w.OpenWorld(() => Task.Run(() => WorldSession.Open(_run.Dir)), "Opening…");
        await w.RecoveryOffered;
        return w;
    }

    /// <summary>The ground raised, and the editor killed.</summary>
    private void CrashWithRaisedGround()
    {
        using var world = WorldSession.Open(_run.Dir);
        WorldSessionRun.RaisedZone(world, 32, 32);
        RecoveryRun.Crash(world);
    }

    /// <summary>The ground raised in the window's area, and kept.</summary>
    private static async Task RaiseAndKeep(MainWindow w)
    {
        await w.EditArea(0, 0, 1);
        w.Session!.Shape(32, 32, Formula.Compile("2", []), 3, 0, "raise");
        w.Recovery!.Tick(DateTime.Now);
        w.Recovery.Tick(DateTime.Now.AddSeconds(5));
        await w.Recovery.Writing;
        Assert.Single(RecoveryRun.Files);
    }

    [AvaloniaFact]
    public async Task WithNothingKeptNothingIsAsked()
    {
        await Opened(RecoveryAnswer.BringBack);

        Assert.Empty(_asked);
        Assert.Empty(_told);
    }

    [AvaloniaFact]
    public async Task BroughtBackItIsPendingAndKeptUntilItIsSaved()
    {
        CrashWithRaisedGround();
        string file = Assert.Single(RecoveryRun.Files);

        var w = await Opened(RecoveryAnswer.BringBack);

        string text = Assert.Single(_asked);
        Assert.Contains("CITest", text);
        Assert.Contains("1 step(s)", text);
        Assert.Contains("1 zone(s) of ground", text);
        Assert.StartsWith("Your work is back, not saved yet", Assert.Single(_told));
        Assert.Equal((1, 0, 0, 0), w.World!.Pending);
        // Still on disk: a second crash loses nothing.
        Assert.Equal(file, Assert.Single(RecoveryRun.Files));

        await w.SaveWorld();

        Assert.Equal((0, 0, 0, 0), w.World.Pending);
        Assert.Empty(RecoveryRun.Files);
    }

    [AvaloniaFact]
    public async Task ThrownAwayItIsGone()
    {
        CrashWithRaisedGround();

        var w = await Opened(RecoveryAnswer.ThrowAway);

        Assert.Single(_asked);
        Assert.Equal((0, 0, 0, 0), w.World!.Pending);
        Assert.Empty(Directory.GetFiles(RecoveryFile.Folder));
    }

    [AvaloniaFact]
    public async Task LeftForLaterItIsOfferedAgain()
    {
        CrashWithRaisedGround();

        var w = await Opened(RecoveryAnswer.NotNow);
        Assert.Equal((0, 0, 0, 0), w.World!.Pending);
        await w.LeaveWorld();
        Assert.Single(RecoveryRun.Files);

        await Opened(RecoveryAnswer.BringBack);
        Assert.Equal(2, _asked.Count);
        Assert.Single(_told);
    }

    // Whole at its start only: offered, found damaged when it is read, said, and the world stays open.
    [AvaloniaFact]
    public async Task AFileThatCannotBeReadIsSaidAndTheWorldOpens()
    {
        CrashWithRaisedGround();
        string file = Assert.Single(RecoveryRun.Files);
        byte[] raw = HistoryFileSetup.Unzip(file);
        HistoryFileSetup.Zip(file, raw[..^40]);

        var w = await Opened(RecoveryAnswer.BringBack);

        Assert.Contains(file + ".unreadable", Assert.Single(_told));
        Assert.NotNull(w.World);
        Assert.Equal((0, 0, 0, 0), w.World.Pending);
        Assert.Empty(RecoveryRun.Files);
    }

    [AvaloniaFact]
    public async Task DiscardedTheFileGoesAtTheNextLook()
    {
        var w = await Opened(RecoveryAnswer.NotNow);
        await RaiseAndKeep(w);

        await w.DiscardHere();
        w.Recovery!.Tick(DateTime.Now.AddMinutes(10));
        w.Recovery.Tick(DateTime.Now.AddMinutes(11));

        Assert.Equal((0, 0, 0, 0), w.World!.Pending);
        Assert.Empty(RecoveryRun.Files);
    }

    [AvaloniaFact]
    public async Task LeavingTheWorldAnywayRemovesTheFile()
    {
        var w = await Opened(RecoveryAnswer.NotNow);
        await RaiseAndKeep(w);

        await w.LeaveWorld();

        Assert.Null(w.World);
        Assert.Empty(RecoveryRun.Files);
    }

    // Told to end without a question (the computer shuts down): kept, whatever the last look had.
    [AvaloniaFact]
    public async Task EndingWithoutAQuestionKeepsWhatWaits()
    {
        var w = await Opened(RecoveryAnswer.NotNow);
        await w.EditArea(0, 0, 1);
        w.Session!.Shape(32, 32, Formula.Compile("2", []), 3, 0, "raise");
        Assert.Empty(RecoveryRun.Files);

        w.KeepRecovery();

        Assert.Single(RecoveryRun.Files);
    }

    // The copy before the first save cannot be made: asked, and saved without one when told to.
    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ASaveWhoseBackupFailsIsAskedAbout(bool without)
    {
        if (OperatingSystem.IsWindows() || Environment.UserName == "root")
        {
            return;
        }
        var w = await Opened(RecoveryAnswer.NotNow);
        await RaiseAndKeep(w);
        SaveBackups.Kept = 2;
        w.Ask = (_, text, _, _) => { _asked.Add(text); return Task.FromResult(without); };
        string parent = Path.GetDirectoryName(_run.Dir)!;
        File.SetUnixFileMode(parent, UnixFileMode.UserRead | UnixFileMode.UserExecute);
        try
        {
            await w.SaveWorld();
        }
        finally
        {
            File.SetUnixFileMode(parent, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }

        Assert.StartsWith("Nothing was saved", Assert.Single(_asked));
        Assert.Equal(without ? 0 : 1, w.World!.Pending.Zones);
        // What waits stays kept when it was not saved.
        Assert.Equal(without ? 0 : 1, RecoveryRun.Files.Length);
    }
}
