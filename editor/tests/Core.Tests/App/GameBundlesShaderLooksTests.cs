using TerrainEditor.App;
using WorldEditor.Tests.Unity;
using Xunit;

namespace WorldEditor.Tests;

/// <summary>
/// What a material takes from its shader (GameBundles.ShaderLooks): its name, its properties, and whether it draws both
/// sides or lets what is behind show through whatever the material says.
/// </summary>
public class GameBundlesShaderLooksTests
{
    /// <summary>A material with a shader that draws so, read.</summary>
    private static GameBundles.Material Read(TestAssets.ShaderState state)
    {
        using var game = new TestGame();
        var b = game.Bundle("looks");
        long shader = TestAssets.Shader(b, "Custom/Cloth", new Dictionary<int, byte[]>(), state: state);
        long material = TestAssets.Material(b, "cloth", Fields.Ref(shader));
        game.Save();
        return game.Bundles().LoadMaterial(new GameBundles.Where("looks", material))!;
    }

    [Fact]
    public void AMaterialKnowsItsShadersNameAndProperties()
    {
        var m = Read(new(Properties: ["_MainTex", "_Cutoff"]));

        Assert.Equal("Custom/Cloth", m.Shader);
        Assert.Equal(["_Cutoff", "_MainTex"], m.ShaderProperties.Order(StringComparer.Ordinal));
        Assert.False(m.CullsNothing);
        Assert.False(m.Blends);
    }

    [Fact]
    public void AShaderWrittenToDrawBothSidesAndBlendSaysSo()
    {
        var m = Read(new(Cull: 0, Behind: 10));

        Assert.True(m.CullsNothing);
        Assert.True(m.Blends);
    }

    // The value beside the property's name is not the one used: the material's is.
    [Fact]
    public void WhatIsTakenFromTheMaterialIsNotTheShaders()
    {
        var m = Read(new(Cull: 0, CullFrom: "_Cull", Behind: 10, BehindFrom: "_DstBlend"));

        Assert.False(m.CullsNothing);
        Assert.False(m.Blends);
    }

    [Fact]
    public void AMaterialWhoseShaderIsNowhereSaysNothingOfIt()
    {
        using var game = new TestGame();
        var b = game.Bundle("looks");
        long lost = TestAssets.Material(b, "lost", Fields.Ref(4242));
        long none = TestAssets.Material(b, "none");
        game.Save();
        var bundles = game.Bundles();

        foreach (long id in new[] { lost, none })
        {
            var m = bundles.LoadMaterial(new GameBundles.Where("looks", id))!;
            Assert.Equal("", m.Shader);
            Assert.Empty(m.ShaderProperties);
            Assert.False(m.CullsNothing);
        }
    }
}
