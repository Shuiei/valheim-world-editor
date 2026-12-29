using System.Numerics;
using Avalonia.Headless.XUnit;
using TerrainEditor.App;
using TerrainEditor.Editing;
using TerrainEditor.Save;
using WorldEditor.Tests;
using Xunit;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// The rarer offers of work kept against a crash (MainWindow.Recovery, .WorkshopRecovery): what the question says when
/// the world was saved since, belongs to a running game or holds no step; a file that cannot be read and a question that
/// fails, said while what is open stays; and the Workshop's building back under its blueprint's name, or left alone when
/// another was begun.
/// </summary>
[Collection("DataDir")]
public sealed class MainWindowRecoveryOffersTests : IDisposable
{
    private readonly RecoveryRun _run = new();

    /// <summary>What the window asked and told, in order.</summary>
    private readonly List<string> _asked = [], _told = [];

    /// <inheritdoc/>
    public void Dispose() => _run.Dispose();

    /// <summary>A shown window that notes what it asks and tells, its offers answered Not now.</summary>
    private MainWindow Window()
    {
        var w = new MainWindow(load: false) { Width = 1600, Height = 1000 };
        w.Show();
        w.AskRecovery = (_, text) => { _asked.Add(text); return Task.FromResult(RecoveryAnswer.NotNow); };
        w.Tell = text => { _told.Add(text); return Task.CompletedTask; };
        return w;
    }

    /// <summary>Opens the run's world in the window, and waits for its offer.</summary>
    private async Task Open(MainWindow w)
    {
        await w.OpenWorld(() => Task.Run(() => WorldSession.Open(_run.Dir)), "Opening…");
        await w.RecoveryOffered;
    }

    /// <summary>The editor killed over this change to the world.</summary>
    private void CrashAfter(Action<WorldSession> change)
    {
        using var world = WorldSession.Open(_run.Dir);
        change(world);
        RecoveryRun.Crash(world);
    }

    [AvaloniaFact]
    public async Task TheQuestionSaysWhetherTheWorldWasSavedSince()
    {
        CrashAfter(world => WorldSessionRun.RaisedZone(world, 32, 32));
        var w = Window();
        await Open(w);
        Assert.EndsWith(Lang.T("recovery.offerSame"), Assert.Single(_asked));
        await w.LeaveWorld();

        using (var other = WorldSession.Open(_run.Dir))
        {
            WorldSessionRun.RaisedZone(other, 10, 10);
            Assert.True(other.Save().Done);
        }
        await Open(w);
        Assert.Equal(2, _asked.Count);
        Assert.EndsWith(Lang.T("recovery.offerChanged"), _asked[1]);
        Assert.Single(RecoveryRun.Files);
    }

    [AvaloniaFact]
    public async Task ChangesWithoutAStepAreOfferedAsChanges()
    {
        CrashAfter(world => world.Edits.SetReset(new ZoneReset(5, 5, true, false), true));
        await Open(Window());
        string text = Assert.Single(_asked);
        Assert.Contains("• changes not saved, kept ", text);
        Assert.DoesNotContain("step(s)", text);
    }

    [AvaloniaFact]
    public async Task OfARunningGameItSaysTheGameHasGoneOn()
    {
        using var game = new FakeGame();
        string label = FakeGame.Label();
        Task<WorldSession> Live() => WorldSession.OpenLive(new LiveBridge(game.Url, game.Token), label);
        using (var world = await Live())
        {
            WorldSessionRun.RaisedZone(world, 32, 32);
            RecoveryRun.Crash(world);
        }
        var w = Window();
        await w.OpenWorld(Live, "Opening…");
        await w.RecoveryOffered;
        w.MapPage?.Stop();
        Assert.EndsWith(Lang.T("recovery.offerLive"), Assert.Single(_asked));
        Assert.Equal(default, w.World!.Pending);
    }

    // Not even its start can be read: nothing to offer, so it is put aside and said.
    [AvaloniaFact]
    public async Task AFileThatIsNoneIsSaidAndNothingIsOffered()
    {
        CrashAfter(world => WorldSessionRun.RaisedZone(world, 32, 32));
        string file = Assert.Single(RecoveryRun.Files);
        File.WriteAllBytes(file, [1, 2, 3, 4, 5]);
        var w = Window();
        await Open(w);
        Assert.Empty(_asked);
        Assert.Contains(file + ".unreadable", Assert.Single(_told));
        Assert.NotNull(w.World);
        Assert.Empty(RecoveryRun.Files);
    }

    [AvaloniaFact]
    public async Task AQuestionThatFailsIsSaidAndTheWorkStaysKept()
    {
        CrashAfter(world => WorldSessionRun.RaisedZone(world, 32, 32));
        var w = Window();
        w.AskRecovery = (_, _) => throw new InvalidOperationException("no dialog");
        await Open(w);
        Assert.Equal(Lang.T("recovery.failed", "no dialog"), Assert.Single(_told));
        Assert.NotNull(w.World);
        Assert.False(w.IsBusy);
        await w.LeaveWorld();
        // Let go too: the next window offers it.
        await Open(Window());
        Assert.Single(_asked);
    }

    /// <summary>Puts a wall on the plot.</summary>
    private static void AddWall(MainWindow w, float x) =>
        w.Session!.Commit("Wall", null, [], [(new NewObject(0, StableHash.Of("woodwall"), new Vector3(x, 31, 0), Vector3.Zero, 0), true)]);

    /// <summary>
    /// The Workshop opened again after a crash, its offer answered Bring it back once <paramref name="meanwhile"/> is
    /// done, what it asks and tells noted.
    /// </summary>
    private async Task<MainWindow> WorkshopAgain(BlueprintsPanelRun r, Action<MainWindow>? meanwhile = null)
    {
        r.W.AskRecovery = (_, text) =>
        {
            _asked.Add(text);
            r.W.Tell = told => { _told.Add(told); return Task.CompletedTask; };
            meanwhile?.Invoke(r.W);
            return Task.FromResult(RecoveryAnswer.BringBack);
        };
        var w = await r.OpenWorkshop();
        await w.RecoveryOffered;
        return w;
    }

    // Saved back to the file it was opened from, as before the crash; not over one of that name when Homestead's folder
    // is another one now.
    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ABlueprintsBuildingComesBackUnderItsName(bool sameFolder)
    {
        using var before = new BlueprintsPanelRun();
        before.Keep("Hut", "woodwall");
        var w = await before.OpenWorkshop(Path.Combine(before.Homestead, Homestead.FileName("Hut")));
        AddWall(w, 6);
        int walls = w.Session!.Edits.AddedCount;
        w.KeepRecovery();

        using var r = new BlueprintsPanelRun();
        r.Keep("Hut", "woodwall");
        if (sameFolder)
        {
            r.B.FindHomestead = before.B.FindHomestead;
            r.B.LookAgain();
        }
        var again = await WorkshopAgain(r);

        Assert.Contains("before Hut was saved as a blueprint", Assert.Single(_asked));
        Assert.Equal(Lang.T("workshop.title", "Hut"), again.TitleText.Text);
        Assert.Equal("Hut", again.WorkshopDetails?.Name);
        Assert.Equal(walls, again.Session!.Edits.AddedCount);
        Assert.True(again.WorkshopDirty);
        string? refused = again.SaveWorkshopAs(new Homestead.Details("Hut", "", []), overwrite: false, evenIfFalling: true);
        if (sameFolder)
        {
            Assert.Null(refused);
            Assert.False(again.WorkshopDirty);
        }
        else
        {
            Assert.StartsWith("There is a blueprint called Hut already", refused);
        }
        Assert.Equal(sameFolder ? 0 : 1, RecoveryRun.Files.Length);
    }

    [AvaloniaFact]
    public async Task ABuildingBegunMeanwhileIsNotReplaced()
    {
        using (var before = new BlueprintsPanelRun())
        {
            AddWall(await before.OpenWorkshop(), 0);
            before.W.KeepRecovery();
        }
        string kept = Assert.Single(RecoveryRun.Files);
        using var r = new BlueprintsPanelRun();
        var w = await WorkshopAgain(r, meanwhile: now => AddWall(now, 10));
        Assert.Equal(Lang.T("recovery.plotBusy"), Assert.Single(_told));
        Assert.Equal(10, Assert.Single(w.Session!.Edits.Added).Position.X);
        Assert.Contains(kept, RecoveryRun.Files);
    }

    // Whole at its start only: offered, found damaged when it is read, said, and the plot stays as it is.
    [AvaloniaFact]
    public async Task ABuildingThatCannotBeReadIsSaidAndThePlotStaysOpen()
    {
        using (var before = new BlueprintsPanelRun())
        {
            AddWall(await before.OpenWorkshop(), 0);
            before.W.KeepRecovery();
        }
        string kept = Assert.Single(RecoveryRun.Files);
        byte[] raw = HistoryFileSetup.Unzip(kept);
        HistoryFileSetup.Zip(kept, raw[..^4]);
        using var r = new BlueprintsPanelRun();
        var w = await WorkshopAgain(r);
        Assert.Contains(kept + ".unreadable", Assert.Single(_told));
        Assert.True(w.InWorkshop);
        Assert.Empty(w.Session!.Edits.Added);
        Assert.Empty(RecoveryRun.Files);
    }
}
