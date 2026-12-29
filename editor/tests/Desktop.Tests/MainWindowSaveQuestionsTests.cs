using System.Numerics;
using Avalonia.Headless.XUnit;
using TerrainEditor.App;
using TerrainEditor.Editing;
using TerrainEditor.Save;
using WorldEditor.Tests;
using Xunit;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// Save in the open area (MainWindow.Save) and the zones it offers to generate: what it left out is said, a backup that
/// cannot be made is asked about, zones generated go into the same save; and when nothing is offered or done: no area,
/// something under way, a world that cannot be generated yet, too many zones, a window closed meanwhile.
/// </summary>
[Collection("DataDir")]
public sealed class MainWindowSaveQuestionsTests : IDisposable
{
    private readonly int _backups = SaveBackups.Kept;

    /// <inheritdoc/>
    public void Dispose() => SaveBackups.Kept = _backups;

    /// <summary>Floors built in the middle of these zones.</summary>
    private static void BuildIn(WorldSession w, IEnumerable<(int X, int Z)> zones) =>
        w.Edits.AddObjects([.. zones.Select((z, i) => new NewObject(-1000 - i, StableHash.Of("wood_floor"), new Vector3(z.X * 64f, 40f, z.Z * 64f), Vector3.Zero, 0f))]);

    /// <summary>The zones from 20 to <paramref name="to"/> each way that no file of the world holds.</summary>
    private static List<(int X, int Z)> NoFileHolds(WorldSave w, int to)
    {
        var find = ChunkMath.Finder(w.Chunks, w.GridWidth);
        return
        [
            .. from x in Enumerable.Range(20, to - 20)
               from z in Enumerable.Range(20, to - 20)
               where find(x, z) == null
               select (x, z),
        ];
    }

    [AvaloniaFact]
    public async Task WhatTheAreasSaveLeftOutIsSaid()
    {
        using var r = new WorldWindowRun();
        await r.Open();
        r.Raise();
        // A kind the world has no object of to copy: it cannot be made.
        r.W.Session!.Commit("Unknown", null, [], [(new NewObject(0, StableHash.Of("no_such_kind"), new Vector3(7, 40, 9), Vector3.Zero, 0), false)]);

        await r.W.Save();

        Assert.EndsWith("\n\nNot saved:\n• a new object at 7, 9: unknown kind of object", Assert.Single(r.Told));
        Assert.Equal(0, r.W.World!.Pending.Zones);
    }

    // The copy of the world before its first save cannot be made: a link in its folder leads nowhere.
    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task WithoutABackupTheAreaIsSavedOnlyWhenToldTo(bool without)
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }
        using var r = new WorldWindowRun();
        await r.Open();
        r.Raise();
        int number = r.W.World!.World.SaveNumber;
        SaveBackups.Kept = 2;
        File.CreateSymbolicLink(Path.Combine(r.Dir, "lost"), Path.Combine(r.Dir, "nowhere"));
        r.Answers.Enqueue(without);

        await r.W.Save();

        string asked = Assert.Single(r.Asked);
        Assert.StartsWith("Nothing was saved", asked);
        Assert.EndsWith(Lang.T("save.backup.ask"), asked);
        Assert.Equal(without ? 0 : 1, r.W.World.Pending.Zones);
        Assert.Equal(without, WorldSave.CommittedSave(r.Dir) != number);
        // Told to stop: the user knows that nothing was saved, and no dialog says it again.
        Assert.Equal(without ? 1 : 0, r.Told.Count);
        Assert.False(r.W.IsBusy);
    }

    [AvaloniaFact]
    public async Task TheZonesAnAreasSaveOffersAreGeneratedWithIt()
    {
        Fixtures.UseLocations();
        using var r = new WorldWindowRun();
        await r.Open();
        r.Raise();
        var w = r.W.World!;
        var (x, z) = MainWindowGenerateTests.Uncovered(w.World);
        BuildIn(w, [(x, z)]);
        r.Answers.Enqueue(true);

        await r.W.Save();

        Assert.StartsWith("Some of your changes lie in 1 zone(s)", Assert.Single(r.Asked));
        Assert.Contains("1 generated zone(s)", Assert.Single(r.Told));
        Assert.Equal(default, w.Pending);
        var saved = WorldSave.Load(r.Dir);
        Assert.Contains(((short)x, (short)z), saved.Zones!.Generated);
        Assert.Single(saved.ObjectRefs, o => o.Prefab == StableHash.Of("wood_floor") && o.Zone == (x, z));
    }

    [AvaloniaFact]
    public async Task ZonesAlreadyGeneratedAreSaidInTheQuestion()
    {
        Fixtures.UseLocations();
        using var r = new WorldWindowRun();
        await r.Open();
        r.Answers.Enqueue(true);
        await r.W.GenerateZones([(6, 6)]);
        await r.W.GenerateZones([(6, 6), (7, 6)]);
        Assert.Equal(2, r.Asked.Count);
        Assert.StartsWith("Generate 1 zone(s) as the game would", r.Asked[1]);
        Assert.EndsWith("\n\n" + Lang.T("generate.ask.already", 1), r.Asked[1]);
    }

    [AvaloniaFact]
    public async Task NothingIsDoneWithoutAnAreaOrWhileTheWindowIsBusy()
    {
        Fixtures.UseLocations();
        using var r = new WorldWindowRun();
        int confirmed = 0;
        r.W.ConfirmSave = _ => { confirmed++; return Task.FromResult(true); };
        await r.W.Save();
        await r.W.GenerateZones([(6, 6)]);
        Assert.Empty(r.Told);

        await r.Open();
        r.Raise();
        var counting = r.W.GenerateZones([(6, 6)]);
        Assert.True(r.W.IsBusy);
        await r.W.Save();
        await r.W.GenerateZones([(7, 6)]);
        Assert.Equal(0, confirmed);
        Assert.Empty(r.Asked);

        await counting;
        // The first one's question only.
        Assert.StartsWith("Generate 1 zone(s) as the game would", Assert.Single(r.Asked));
        Assert.Equal(1, r.W.World!.Pending.Zones);
    }

    // A save goes on without the offer where the editor could not make the zones anyway.
    [AvaloniaFact]
    public async Task ZonesThatCannotBeGeneratedAreNotOffered()
    {
        Fixtures.UseLocations();
        using var r = new WorldWindowRun();
        await r.Open();
        var w = r.W.World!;
        var free = NoFileHolds(w.World, 80);
        // Left to the game, which makes the place there.
        var plan = w.PlanZones(free);
        var left = plan.LeftToGame[0];
        BuildIn(w, [(left.X, left.Z)]);
        Assert.Equal([(left.X, left.Z)], w.UnsavedZones());
        Assert.Null(await r.W.OfferToGenerate(w));

        // More than are generated at once.
        Assert.True(plan.Zones.Count > ZoneMaker.MaxZones, $"{plan.Zones.Count} zones");
        BuildIn(w, plan.Zones);
        Assert.Null(await r.W.OfferToGenerate(w));

        // The world's places are not laid out by the current game.
        w.World.Zones!.LocationsGenerated = false;
        Assert.Null(await r.W.OfferToGenerate(w));
        Assert.Empty(r.Asked);
        Assert.False(r.W.IsBusy);
        await r.W.GenerateZones([(6, 6)]);
        Assert.Equal(Lang.T("generate.no.layout"), Assert.Single(r.Told));
    }

    [AvaloniaFact]
    public async Task AWindowClosedWhileTheZonesAreLookedAtOffersNothing()
    {
        Fixtures.UseLocations();
        using var r = new WorldWindowRun();
        await r.Open();
        var w = r.W.World!;
        BuildIn(w, [MainWindowGenerateTests.Uncovered(w.World)]);
        r.Answers.Enqueue(true);
        var offer = r.W.OfferToGenerate(w);
        Assert.True(r.W.IsBusy);
        r.W.CloseWithoutAsking();
        Assert.Null(await offer);
        Assert.Empty(r.Asked);
    }

    [AvaloniaFact]
    public async Task InTheWorkshopSaveIsSaveBlueprint()
    {
        using var r = new BlueprintsPanelRun();
        var w = await r.OpenWorkshop();
        var told = new List<string>();
        w.Tell = text => { told.Add(text); return Task.CompletedTask; };
        await w.Save();
        Assert.Equal(Lang.T("workshop.noPiecesToSave"), Assert.Single(told));
        await w.LeaveWorkshop();
        w.StartPage?.Stop();
    }
}
