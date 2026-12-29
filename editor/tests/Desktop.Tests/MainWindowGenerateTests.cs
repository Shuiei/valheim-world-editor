using System.Numerics;
using Avalonia.Headless.XUnit;
using TerrainEditor.App;
using TerrainEditor.Editing;
using TerrainEditor.Save;
using WorldEditor.Tests;
using Xunit;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// Zones generated from the map: asked first with how many and how much, written by a save with what else waits, and what
/// is left to the game said with why. A save whose changes lie in zones no file holds yet offers to generate them.
/// </summary>
[Collection("World files")]
public sealed class MainWindowGenerateTests
{
    /// <summary>A zone of the test world in no chunk file.</summary>
    internal static (int X, int Z) Uncovered(WorldSave w)
    {
        var find = ChunkMath.Finder(w.Chunks, w.GridWidth);
        return Enumerable.Range(20, 40).Select(x => (x, 20)).First(z => find(z.x, 20) == null);
    }

    private static WorldWindowRun Run()
    {
        Fixtures.UseLocations();
        return new WorldWindowRun();
    }

    private static bool IsGenerated(WorldSave w, int x, int z) => w.Zones!.Generated.Contains(((short)x, (short)z));

    [AvaloniaFact]
    public async Task TheZonesAreAskedForThenWrittenWithWhatElseWaits()
    {
        using var r = Run();
        await r.Open();
        r.Raise();
        r.Answers.Enqueue(true);
        int objects = r.W.World!.World.ObjectCount;

        await r.W.GenerateZones([(6, 6), (7, 6)]);

        string asked = Assert.Single(r.Asked);
        Assert.StartsWith("Generate 2 zone(s) as the game would", asked);
        Assert.Contains("The unsaved changes (1 zone(s) of ground) are saved with them.", asked);
        Assert.Contains("2 generated zone(s)", Assert.Single(r.Told));
        // The world is the one written: its zones generated, its ground saved, nothing waiting.
        var now = r.W.World!.World;
        Assert.True(IsGenerated(now, 6, 6) && IsGenerated(now, 7, 6));
        Assert.True(now.ObjectCount > objects);
        Assert.Equal(default, r.W.World.Pending);
        Assert.Equal(now.SaveNumber, WorldSave.Load(r.Dir).SaveNumber);
        // Asked for again: nothing is written.
        await r.W.GenerateZones([(6, 6)]);
        Assert.StartsWith("No zone to generate there (1 generated already).", r.Told[^1]);
        Assert.Equal(now.SaveNumber, WorldSave.Load(r.Dir).SaveNumber);
    }

    // The bosses, the modifiers and the day go into the same save as the zones, and are taken back without them.
    [AvaloniaFact]
    public async Task WorldSettingsWaitingAreSavedWithTheZones()
    {
        using var r = Run();
        await r.Open();
        var w = r.W.World!;
        double time = w.SettingsRead!.Time + 1800;
        var edit = SettingsEdit.None.With(new KeyEdit("nomap", "nomap", Setting: true)).With(new KeyEdit("defeated_eikthyr", "defeated_eikthyr", Setting: false)).At(time);
        Assert.True(w.ChangeSettings(edit, Said.Raw("three")));
        Assert.Equal(new PendingChanges(0, 0, 0, 0, 3), w.Pending);
        r.Answers.Enqueue(true);

        await r.W.GenerateZones([(6, 6)]);

        Assert.Contains("3 world setting(s)", Assert.Single(r.Asked));
        Assert.Contains("1 generated zone(s)", Assert.Single(r.Told));
        Assert.False(w.Pending.Any);
        var saved = WorldSave.Load(r.Dir);
        Assert.True(IsGenerated(saved, 6, 6));
        Assert.Contains("nomap", saved.StartingGlobalKeys);
        Assert.Contains("defeated_eikthyr", saved.Zones!.GlobalKeys);
        Assert.Equal(time, saved.Zones.NetTime);

        Assert.NotNull(w.UndoSettings());
        var o = w.Save();
        Assert.True(o.Done, o.Message);
        saved = WorldSave.Load(r.Dir);
        Assert.True(IsGenerated(saved, 6, 6));
        Assert.DoesNotContain("nomap", saved.StartingGlobalKeys);
        Assert.DoesNotContain("defeated_eikthyr", saved.Zones!.GlobalKeys);
    }

    [AvaloniaFact]
    public async Task DecliningOrAskingForTooManyWritesNothing()
    {
        using var r = Run();
        await r.Open();
        int number = r.W.World!.World.SaveNumber;
        r.Answers.Enqueue(false);
        await r.W.GenerateZones([(6, 6)]);
        Assert.Single(r.Asked);
        Assert.Empty(r.Told);
        await r.W.GenerateZones(MapPage.Round(0, 0, 40));
        Assert.EndsWith("Pick a smaller area.", Assert.Single(r.Told));
        Assert.Single(r.Asked);
        Assert.Equal(number, WorldSave.Load(r.Dir).SaveNumber);
    }

    [AvaloniaFact]
    public async Task ASaveOffersToGenerateTheZonesItCouldNotWrite()
    {
        using var r = Run();
        await r.Open();
        var w = r.W.World!;
        var (x, z) = Uncovered(w.World);
        AddFloor(w, x, z);
        var ground = new ZoneEdit(x, z);
        ground.Modified[2000] = true;
        ground.Level[2000] = 1.5f;
        w.Edits.Put(ground);
        Assert.Equal([(x, z)], w.UnsavedZones());

        // Declined: left out and said, as before.
        r.Answers.Enqueue(false);
        await r.W.SaveWorld();
        Assert.StartsWith("Some of your changes lie in 1 zone(s) the game has not generated yet", Assert.Single(r.Asked));
        Assert.False(IsGenerated(WorldSave.Load(r.Dir), x, z));

        r.Answers.Enqueue(true);
        await r.W.SaveWorld();
        var saved = WorldSave.Load(r.Dir);
        Assert.True(IsGenerated(saved, x, z));
        // What was built and shaped there is in the save, once, as it was made (a piece: not among the save's Objects).
        var floor = Assert.Single(saved.ObjectRefs, o => o.Prefab == StableHash.Of("wood_floor") && o.Zone == (x, z));
        Assert.Equal(new Vector3(x * 64f, 40f, z * 64f), floor.Position);
        var shaped = Assert.Single(saved.TerrainZones, t => (t.ZoneX, t.ZoneZ) == (x, z));
        Assert.True(shaped.ModifiedHeight[2000]);
        Assert.Equal(1.5f, shaped.LevelDelta[2000]);
        Assert.Empty(w.UnsavedZones());
        Assert.Equal(default, w.Pending);

        // Built there after that: saved as anywhere else, with what was there.
        AddFloor(w, x, z, 45f);
        await r.W.SaveWorld();
        Assert.Equal(2, r.Asked.Count);
        Assert.Equal([40f, 45f], WorldSave.Load(r.Dir).ObjectRefs.Where(o => o.Prefab == StableHash.Of("wood_floor") && o.Zone == (x, z)).Select(o => o.Position.Y).Order());
    }

    /// <summary>A floor built in the middle of a zone.</summary>
    private static void AddFloor(WorldSession w, int x, int z, float y = 40f) =>
        w.Edits.AddObjects([new NewObject(w.Edits.Added.Count - 1000, StableHash.Of("wood_floor"), new Vector3(x * 64f, y, z * 64f), Vector3.Zero, 0f)]);

    [AvaloniaFact]
    public async Task ClosingTheWindowWhileTheZonesAreCountedAsksNothing()
    {
        using var r = Run();
        await r.Open();
        int number = r.W.World!.World.SaveNumber;
        r.Answers.Enqueue(true);
        var counting = r.W.GenerateZones([(6, 6)]);
        Assert.True(r.W.IsBusy);
        r.W.Close();
        Assert.False(r.W.IsVisible);
        await counting;
        Assert.Empty(r.Asked);
        Assert.Empty(r.Told);
        Assert.Equal(number, WorldSave.Load(r.Dir).SaveNumber);
    }

    /// <summary>The changes were given up with the window: the save the offer came before is not made any more.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task QuittingOnTheOfferSavesNothing(bool area)
    {
        using var r = Run();
        await r.Open();
        var w = r.W.World!;
        int number = w.World.SaveNumber;
        r.Raise();
        var (x, z) = Uncovered(w.World);
        AddFloor(w, x, z);
        r.W.Ask = (_, text, _, _) =>
        {
            r.Asked.Add(text);
            r.W.CloseWithoutAsking();
            return Task.FromResult(false);
        };
        await (area ? r.W.Save() : r.W.SaveWorld());
        Assert.StartsWith("Some of your changes lie in 1 zone(s)", Assert.Single(r.Asked));
        Assert.Empty(r.Told);
        Assert.Equal(number, WorldSave.Load(r.Dir).SaveNumber);
    }

    [AvaloniaFact]
    public async Task ASaveTheGameMadeSinceIsNotWrittenOver()
    {
        using var r = Run();
        await r.Open();
        var w = r.W.World!;
        var plan = w.PlanZones([(6, 6)]);
        // The game saved meanwhile.
        int number = w.World.SaveNumber;
        foreach (string f in Directory.GetFiles(r.Dir, $"_main.{number}.*"))
        {
            File.Copy(f, f.Replace($"_main.{number}.", $"_main.{number + 5}.", StringComparison.Ordinal));
        }
        var o = w.Save(plan);
        Assert.False(o.Done);
        Assert.Null(o.Made);
        Assert.Equal(number + 5, WorldSave.Load(r.Dir).SaveNumber);
        Assert.False(IsGenerated(WorldSave.Load(r.Dir), 6, 6));
    }

    [AvaloniaFact]
    public async Task TheHistoryGoesOnAcrossIt()
    {
        using var r = Run();
        await r.Open();
        var w = r.W.World!;
        r.Raise();
        var o = r.W.Session!.SaveOutcome(w.PlanZones([(6, 6)]));
        Assert.True(o.Done, o.Message);
        Assert.True(o.Reloaded);
        Assert.Equal((6, 6), Assert.Single(o.Made!.Zones));
        r.W.Session.Undo();
        Assert.Equal(1, w.Pending.Zones);
    }

    [AvaloniaFact]
    public async Task ARunningGameMakesItsOwn()
    {
        using var r = Run();
        await r.OpenLive();
        Assert.Empty(r.W.World!.UnsavedZones());
        await r.W.GenerateZones([(6, 6)]);
        Assert.StartsWith("Zones cannot be generated in a running game", Assert.Single(r.Told));
        Assert.Empty(r.Asked);
    }

    [Fact]
    public void WhatIsLeftToTheGameIsSaidByReason()
    {
        Assert.Equal("", MainWindow.LeftText([]));
        string text = MainWindow.LeftText(
        [
            new(1, 0, "Crypt3", ZoneMaker.Why.Dungeon), new(0, 0, "Crypt2", ZoneMaker.Why.Dungeon), new(2, 0, "WoodFarm1", ZoneMaker.Why.Village),
            new(3, 0, "Vendor_BlackForest", ZoneMaker.Why.OnlyOne), new(4, 0, "42", ZoneMaker.Why.Unknown),
            .. Enumerable.Range(0, 7).Select(i => new ZoneMaker.Left(i, 1, $"Camp{i}", ZoneMaker.Why.Village)),
        ]);
        string[] lines = text.Trim().Split('\n');
        Assert.StartsWith("12 zone(s) are left to the game", lines[0]);
        Assert.Equal("• 2 with a dungeon, whose rooms the game lays out (Crypt2, Crypt3)", lines[1]);
        Assert.StartsWith("• 8 with a camp or village", lines[2]);
        Assert.EndsWith("…)", lines[2]);
        Assert.Contains("(Vendor_BlackForest)", lines[3]);
        Assert.Contains("(42)", lines[4]);
    }
}
