using System.Numerics;
using Avalonia.Headless.XUnit;
using TerrainEditor.Editing;
using TerrainEditor.Save;
using Xunit;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// The Workshop's plot after a crash (MainWindow.WorkshopRecovery): its building comes back onto the plot with its
/// history, not saved as a blueprint yet; leaving it on purpose removes what was kept.
/// </summary>
[Collection("DataDir")]
public sealed class MainWindowWorkshopRecoveryTests : IDisposable
{
    private readonly RecoveryRun _run = new();

    /// <inheritdoc/>
    public void Dispose() => _run.Dispose();

    /// <summary>Puts a wall on the plot.</summary>
    private static void AddWall(MainWindow w, float x) =>
        w.Session!.Commit("Wall", null, [], [(new NewObject(0, StableHash.Of("woodwall"), new Vector3(x, 31, 0), Vector3.Zero, 0), true)]);

    /// <summary>The walls on the plot: their places.</summary>
    private static List<float> Walls(MainWindow w) => [.. w.Session!.Edits.Added.Select(n => n.Position.X).Order()];

    [AvaloniaFact]
    public async Task ABuildingComesBackWithItsHistory()
    {
        using (var before = new BlueprintsPanelRun())
        {
            var w = await before.OpenWorkshop();
            AddWall(w, 0);
            AddWall(w, 2);
            AddWall(w, 4);
            Assert.True(w.Session!.Undo());
            // Told to end, as good as killed: what was there is kept.
            w.KeepRecovery();
        }
        Assert.Single(RecoveryRun.Files);

        using var r = new BlueprintsPanelRun();
        var asked = new List<string>();
        r.W.AskRecovery = (_, text) => { asked.Add(text); return Task.FromResult(RecoveryAnswer.BringBack); };
        var again = await r.OpenWorkshop();
        await again.RecoveryOffered;

        Assert.Contains("2 piece(s)", Assert.Single(asked));
        Assert.True(again.InWorkshop);
        Assert.True(again.WorkshopDirty);
        Assert.Equal([0, 2], Walls(again));
        Assert.True(again.Session!.Redo());
        Assert.Equal([0, 2, 4], Walls(again));
        Assert.True(again.Session.Undo());
        Assert.True(again.Session.Undo());
        Assert.Equal([0], Walls(again));
        // Left without saving it (asked, answered Yes): not kept any more.
        await again.LeaveWorkshop();
        again.StartPage?.Stop();
        Assert.Empty(RecoveryRun.Files);
    }

    [AvaloniaFact]
    public async Task TheGroundOfTheBlueprintOpenedComesBackToo()
    {
        using (var before = new BlueprintsPanelRun())
        {
            var w = await before.OpenWorkshop(GroundedFiles.Cellar(before.Homestead));
            AddWall(w, 0);
            w.KeepRecovery();
        }

        using var r = new BlueprintsPanelRun();
        r.W.AskRecovery = (_, _) => Task.FromResult(RecoveryAnswer.BringBack);
        var again = await r.OpenWorkshop();
        await again.RecoveryOffered;
        r.B.AskDetails = (d, _) => Task.FromResult<TerrainEditor.App.Homestead.Details?>(d);
        await again.SaveWorkshop();

        var saved = Assert.Single(r.Listed);
        Assert.Equal(GroundedFiles.Ground().Line(), GroundedFiles.LineOf(saved.Path));
        await again.LeaveWorkshop();
        again.StartPage?.Stop();
    }

    [AvaloniaFact]
    public async Task AnEmptyPlotKeepsNothing()
    {
        using var r = new BlueprintsPanelRun();
        var w = await r.OpenWorkshop();
        await w.RecoveryOffered;

        w.KeepRecovery();

        Assert.Empty(RecoveryRun.Files);
    }
}
