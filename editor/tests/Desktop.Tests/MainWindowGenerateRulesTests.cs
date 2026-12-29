using Avalonia.Headless.XUnit;
using TerrainEditor.App;
using TerrainEditor.Editing;
using TerrainEditor.Save;
using ValheimGen;
using ValheimWorldEditor.Sdk;
using WorldEditor.Tests;
using Xunit;
using Vector3 = System.Numerics.Vector3;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// Zones generated in a world whose mod grows some things only once a boss is beaten: by the bosses as the World page
/// has them, not saved yet, whether the zones were asked for on the map or offered by a save.
/// </summary>
[Collection("DataDir")]
public sealed class MainWindowGenerateRulesTests : IDisposable
{
    /// <summary>Forgets the extension.</summary>
    public void Dispose() => ModExtensions.Forget();

    /// <summary>A mod that grows beeches, and oaks in their place once Eikthyr is beaten.</summary>
    private sealed class AfterBoss : IWorldEditorExtension, IWorldRulesProvider
    {
        public void Register(IExtensionRegistry registry) => registry.AddWorldRules(this);

        public static WorldRules Rules(bool beaten) => new() { DataInstalled = true, Vegetation = [new VegetationRule { prefab = beaten ? "Oak1" : "Beech1" }] };

        public Task<WorldRules?> ForWorld(WorldRulesRequest world) =>
            Task.FromResult<WorldRules?>(Rules(world.LoadedGlobalKeys?.Contains("defeated_eikthyr") == true));

        public Task<WorldRules?> ForNewWorld() => Task.FromResult<WorldRules?>(null);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task WhatGrowsFollowsTheBossesNotSavedYet(bool offered)
    {
        Fixtures.UseLocations();
        using var r = new WorldWindowRun();
        await r.Open();
        var w = r.W.World!;
        // Opening a world reads the player's own extensions again: the mod comes after, with the rules it gave then.
        ModExtensions.UseForTests(("AfterBoss", new AfterBoss()));
        w.World.Rules = AfterBoss.Rules(beaten: false);
        w.Terrain.UseVegetation(w.World.Rules.Vegetation!);
        string Grows() => Assert.Single(w.Terrain.Rules.Vegetation!).prefab;
        Assert.Equal("Beech1", Grows());
        Assert.True(w.ChangeSettings(SettingsEdit.None.With(new KeyEdit("defeated_eikthyr", "defeated_eikthyr", Setting: false)), Said.Raw("boss")));
        r.Answers.Enqueue(false);

        if (offered)
        {
            // Built where no file of the world reaches.
            var (x, z) = MainWindowGenerateTests.Uncovered(w.World);
            w.Edits.AddObjects([new NewObject(-1000, StableHash.Of("wood_floor"), new Vector3(x * 64f, 40f, z * 64f), Vector3.Zero, 0f)]);
            Assert.NotEmpty(w.UnsavedZones());
            await r.W.OfferToGenerate(w);
        }
        else
        {
            await r.W.GenerateZones([(6, 6)]);
        }

        Assert.Single(r.Asked);
        Assert.Equal("Oak1", Grows());
    }
}
