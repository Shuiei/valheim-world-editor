using System.Numerics;
using TerrainEditor.App;
using WorldEditor.Tests.Unity;
using Xunit;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// A mod prefab no live game reported, drawn as its bundle holds it (BundleModels.ViewModel): the meshes, materials and
/// textures that stand in for the game's are the game's, Unity's own meshes are drawn, and effects on them are left out.
/// </summary>
public sealed class BundleModelsModBundlesTests : IDisposable
{
    private readonly TestGame _game = new(), _mods = new();
    private readonly TestBundle _g, _m;
    private readonly long _wood, _plank, _bark;

    public BundleModelsModBundlesTests()
    {
        _g = _game.Bundle("game_parts");
        _wood = TestAssets.Material(_g, "wood");
        _plank = Mesh("plank").Add(_g);
        _bark = Texture(_g, "bark");
        _m = _mods.Bundle("mod");
    }

    public void Dispose()
    {
        _game.Dispose();
        _mods.Dispose();
    }

    /// <summary>A mesh of one triangle.</summary>
    private static TestMesh Mesh(string name) => new() { Name = name, Positions = [0, 0, 0, 1, 0, 0, 0, 1, 0], Submeshes = [[0, 1, 2]] };

    /// <summary>A texture of one pixel.</summary>
    private static long Texture(TestBundle b, string name) => TestAssets.Texture(b, name, 1, 1, 4, 1, [1, 2, 3, 255]);

    /// <summary>A material with a colour texture.</summary>
    private static long Textured(TestBundle b, string name, long texture, long shader = 0) =>
        TestAssets.Material(b, name, Fields.Ref(shader), textures: [("_MainTex", Fields.Ref(texture), (1, 1), (0, 0))]);

    /// <summary>One of Unity's own meshes, as a mod's bundle refers to it.</summary>
    private Fields Unity(long id) => Fields.Ref(id, _m.Assets.External("Library/unity default resources"));

    /// <summary>The models of the game and the mod, both saved now.</summary>
    private BundleModels Models()
    {
        _game.Save();
        _mods.Save();
        var (game, mods) = (_game.Bundles(), _mods.Bundles(mixedVersions: true));
        return new BundleModels(game, () => mods);
    }

    [Fact]
    public void WhatStandsInForTheGamesIsTheGames()
    {
        long standInMesh = Mesh("JVLmock_plank").Add(_m);
        long ownMesh = Mesh("shelf").Add(_m);
        long standIn = TestAssets.Material(_m, "JVLmock_wood");
        long replaced = TestAssets.Material(_m, "_REPLACE_wood");
        long own = TestAssets.Material(_m, "wood");
        long unknown = TestAssets.Material(_m, "JVLmock_nothing");
        _m.Prefab("zz_shelf", r =>
        {
            r.Child("a", c => c.Renderer(Fields.Ref(standInMesh), [Fields.Ref(standIn)]));
            r.Child("b", c => c.Renderer(Fields.Ref(ownMesh), [Fields.Ref(replaced)]));
            r.Child("c", c => c.Renderer(Fields.Ref(ownMesh), [Fields.Ref(own)]));
            r.Child("d", c => c.Renderer(Fields.Ref(ownMesh), [Fields.Ref(unknown)]));
        });

        var parts = Models().Model("zz_shelf")!.Parts;

        Assert.Equal(
            [
                ($"game_parts:{_plank}", $"game_parts:{_wood}"),
                ($"+mod:{ownMesh}", $"game_parts:{_wood}"),
                // Its own, though the game has one of that name; and a stand-in for nothing the game has.
                ($"+mod:{ownMesh}", $"+mod:{own}"),
                ($"+mod:{ownMesh}", $"+mod:{unknown}"),
            ],
            parts.Select(p => (p.Mesh, p.Material)));
    }

    [Fact]
    public void AStandInTextureIsTheGames()
    {
        long cutOut = TestAssets.Shader(_m, "Custom/Piece", new Dictionary<int, byte[]>(), state: new(Properties: ["_MainTex", "_Cutoff"]));
        long standIn = Texture(_m, "JVLmock_bark");
        long paint = Texture(_m, "paint");
        long bark = Textured(_m, "a", standIn);
        long barkCut = Textured(_m, "b", standIn, cutOut);
        long painted = Textured(_m, "c", paint);
        var models = Models();

        Assert.Equal($"game_parts:{_bark}", models.Material($"+mod:{bark}").Map);
        Assert.Equal($"game_parts:{_bark}|cut", models.Material($"+mod:{barkCut}").Map);
        Assert.Equal($"+mod:{paint}", models.Material($"+mod:{painted}").Map);
    }

    [Fact]
    public void UnitysOwnMeshesAreDrawnButNotAnEffectOrADecalOnThem()
    {
        long mist = TestAssets.Shader(_m, "Custom/LitParticles", new Dictionary<int, byte[]>());
        long air = TestAssets.Shader(_m, "Custom/Distortion", new Dictionary<int, byte[]>());
        long glass = TestAssets.Shader(_m, "FX/Glass/Stained BumpDistort", new Dictionary<int, byte[]>());
        long dirt = TestAssets.Shader(_m, "Custom/Decal", new Dictionary<int, byte[]>(), state: new(Behind: 10));
        long smoke = Mesh("smoke").Add(_m);
        Fields With(string name, long shader) => Fields.Ref(TestAssets.Material(_m, name, Fields.Ref(shader)));
        _m.Prefab("zz_window", r =>
        {
            r.Child("frame", c => c.Renderer(Unity(10202), [With("iron", 0)]));
            r.Child("pane", c => c.Renderer(Unity(10210), [With("glass", glass)]));
            r.Child("light", c => c.Renderer(Unity(10202), [With("light", mist)]));
            r.Child("dome", c => c.Renderer(Unity(10207), [With("dome", air)]));
            r.Child("dirt", c => c.Renderer(Unity(10209), [With("dirt", dirt)]));
            // One on a mesh made for it stays.
            r.Child("smoke", c => c.Renderer(Fields.Ref(smoke), [With("smoke", mist)]));
        });
        var models = Models();

        var meshes = models.Model("zz_window")!.Parts.Select(p => p.Mesh).ToList();

        Assert.Equal(["~Cube", "~Quad", $"+mod:{smoke}"], meshes);
        Assert.All(["~Cube", "~Quad"], id => Assert.NotNull(models.Mesh(id)));
    }

    [Fact]
    public void AShaderOfAModsOwnSaysWhereItsColourIs()
    {
        // What the material kept of a shader it had before comes after what its shader has.
        var m = new GameBundles.Material("m", "Balrond/Piece", null,
            new() { ["_MainTex"] = new(new GameBundles.Where("b", 1), 1, 1, 0, 0), ["_Albedo"] = new(new GameBundles.Where("b", 2), 1, 1, 0, 0) }, [],
            new() { ["_Color"] = [0, 0, 0, 1], ["_AlbedoColor"] = [1, 1, 1, 1] });

        Assert.Equal("b:1", BundleModels.ViewMaterial(m).Map);
        Assert.Equal(new Vector4(0, 0, 0, 1), BundleModels.ViewMaterial(m).Color);
        var own = BundleModels.ViewMaterial(m with { ShaderProperties = new HashSet<string> { "_Albedo", "_AlbedoColor" } });
        Assert.Equal("b:2", own.Map);
        Assert.Equal(Vector4.One, own.Color);
    }

    [Theory]
    // The game's shader for pieces has no _Mode: whatever one is left on the material, it cuts at _Cutoff.
    [InlineData(0f, 0.3f, true, false, 0.3f)]
    [InlineData(2f, 0.3f, true, false, 0.3f)]
    [InlineData(0f, 0f, true, false, 0f)]
    // One that has a _Mode does as that says.
    [InlineData(0f, 0.3f, true, true, 0f)]
    [InlineData(1f, 0.3f, true, true, 0.3f)]
    // Nothing known of the shader.
    [InlineData(0f, 0.3f, false, false, 0f)]
    public void AShaderThatAlwaysCutsOutDoes(float mode, float cutoff, bool hasCutoff, bool hasMode, float want)
    {
        var properties = new HashSet<string>();
        if (hasCutoff)
        {
            properties.Add("_Cutoff");
        }
        if (hasMode)
        {
            properties.Add("_Mode");
        }
        var m = new GameBundles.Material("m", "Custom/Piece", null, [], new() { ["_Mode"] = mode, ["_Cutoff"] = cutoff }, []) { ShaderProperties = properties };

        Assert.Equal(want, BundleModels.ViewMaterial(m).Cutoff, 4);
    }

    [Fact]
    public void ADecalIsBlendedAndABothSidedShaderSeenFromBoth()
    {
        // _Mode 1 (cut out) is left from the shader it had before.
        var dirt = new GameBundles.Material("dirt", "Custom/Decal", null, [], new() { ["_Mode"] = 1, ["_Cutoff"] = 0.9f }, []) { Blends = true };
        var shown = BundleModels.ViewMaterial(dirt);
        Assert.True(shown.Transparent);
        Assert.Equal(0, shown.Cutoff);
        // Unity's old Decal is a whole surface.
        Assert.False(BundleModels.ViewMaterial(new("m", "Legacy Shaders/Decal", null, [], [], [])).Transparent);

        Assert.True(BundleModels.ViewMaterial(new("m", "Standard-DoubleSided", null, [], [], []) { CullsNothing = true }).DoubleSided);
        Assert.True(BundleModels.ViewMaterial(new("m", "Custom/Rug", null, [], [], [])).DoubleSided);
        Assert.False(BundleModels.ViewMaterial(new("m", "Standard", null, [], [], [])).DoubleSided);
    }
}
