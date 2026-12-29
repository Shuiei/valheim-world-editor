using TerrainEditor.App;
using ValheimGen;
using Xunit;

namespace WorldEditor.Tests;

/// <summary>
/// The rules of worlds not made yet (WorldGenerators): a drawn world's never another generator's, a new world's the
/// game's own when the generator in use cannot get ready, and which Expand World settings count as shaping the ground.
/// Runs alone (the extensions in use are shared).
/// </summary>
[Collection("DataDir")]
public sealed class WorldGeneratorsNewWorldTests : AppSettingsTestBase, IDisposable
{
    /// <summary>Forgets the extensions in use, so the next test starts without any.</summary>
    public new void Dispose()
    {
        ModExtensions.Forget();
        base.Dispose();
    }

    [Fact]
    public void ADrawnWorldIsLaidOverTheGamesRulesWhateverTheGeneratorsInUse()
    {
        ModExtensions.UseForTests(("Made up", new MadeUpGenerator()));

        Assert.Equal("Made up", WorldGenerators.ForNewWorld(new AppSettings()).Generator?.Name);
        Assert.Null(WorldGenerators.ForDrawnWorld(new AppSettings()).Generator);
    }

    [Fact]
    public void ANewWorldIsTheGamesWhenTheGeneratorCannotGetReady()
    {
        ModExtensions.UseForTests(("Made up", new MadeUpGenerator { Ready = () => throw new InvalidOperationException("Its files are missing.") }));

        Assert.True(WorldGenerators.ForNewWorld(new AppSettings()).IsVanilla);
        // Said for the player, not a fault: it stays in use.
        Assert.NotNull(WorldGenerators.Find("test.madeup"));
    }

    [Fact]
    public void AGeneratorThatMakesNoNewWorldsLeavesThemTheGames()
    {
        ModExtensions.UseForTests(("Made up", new MadeUpGenerator { New = () => null }));

        Assert.True(WorldGenerators.ForNewWorld(new AppSettings()).IsVanilla);
    }

    [Fact]
    public void EachSettingOfTheGroundsHeightOrPlaceShapesIt()
    {
        foreach (var rules in new[] { new WorldRules { AltitudeMultiplier = 2f }, new WorldRules { AltitudeDelta = 5f }, new WorldRules { OffsetX = 10f }, new WorldRules { OffsetY = 10f }, new WorldRules { HeightSeed = 7f } })
        {
            Assert.True(WorldGenerators.ExpandWorldOf(rules).ShapesGround);
        }
        Assert.False(WorldGenerators.ExpandWorldOf(new WorldRules { Stretch = 2f }).ShapesGround);
    }
}
