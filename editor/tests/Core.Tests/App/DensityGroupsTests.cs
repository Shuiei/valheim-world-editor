using TerrainEditor.App;
using TerrainEditor.Save;
using Xunit;

namespace WorldEditor.Tests;

/// <summary>What each group of the object density holds, and what is the game's own bookkeeping.</summary>
public class DensityGroupsTests
{
    public DensityGroupsTests() => Fixtures.UseGameData();

    /// <summary>The groups an object is in, but Everything.</summary>
    private static DensityGroup[] Of(string prefab, bool built) =>
        [.. Enum.GetValues<DensityGroup>().Where(g => g != DensityGroup.Everything && DensityGroups.Holds(g, StableHash.Of(prefab), built))];

    [Theory]
    [InlineData("Boar", DensityGroup.Creatures)]
    [InlineData("Haldor", DensityGroup.Creatures)]
    [InlineData("Crow", DensityGroup.Creatures)]
    [InlineData("Wood", DensityGroup.Items)]
    [InlineData("TrophyDeer", DensityGroup.Items)]
    // By its fuel, and by its name alone.
    [InlineData("bonfire", DensityGroup.Lights)]
    [InlineData("smelter", DensityGroup.Lights)]
    [InlineData("dvergrprops_lantern", DensityGroup.Lights)]
    [InlineData("MountainKit_brazier", DensityGroup.Lights)]
    public void AnObjectNobodyBuiltIsInItsKindsGroup(string prefab, DensityGroup group) => Assert.Equal([group], Of(prefab, built: false));

    [Theory]
    [InlineData("Beech1")]
    [InlineData("Spawner_Boar")]
    [InlineData("CastleKit_metal_groundtorch_unlit")]
    [InlineData("vfx_torch_hit")]
    [InlineData("NoSuchPrefabAtAll")]
    public void WhatIsNoneOfTheseIsOnlyInEverything(string prefab)
    {
        Assert.Empty(Of(prefab, built: false));
        Assert.True(DensityGroups.Holds(DensityGroup.Everything, StableHash.Of(prefab), built: false));
    }

    [Fact]
    public void AGroupMayShareAnObjectWithAnother() =>
        Assert.Equal([DensityGroup.Built, DensityGroup.Lights], Of("piece_groundtorch_wood", built: true));

    [Fact]
    public void FoodSetOnATableIsAPieceNotADroppedItem() => Assert.Equal([DensityGroup.Built], Of("FeastMeadows", built: true));

    [Theory]
    [InlineData("_ZoneCtrl", true)]
    [InlineData("_TerrainCompiler", true)]
    [InlineData("LocationProxy", true)]
    [InlineData("Beech1", false)]
    [InlineData("NoSuchPrefabAtAll", false)]
    public void BookkeepingIsWhatTheGameKeepsForItself(string prefab, bool own) => Assert.Equal(own, DensityGroups.IsBookkeeping(StableHash.Of(prefab)));
}
