using TerrainEditor.App;
using WorldEditor.Tests.Unity;
using Xunit;

using static WorldEditor.Tests.GameBundlesTestAssets;

namespace WorldEditor.Tests;

/// <summary>
/// The prefabs of a mod's bundle (GameBundles.RootObjects) found by their own names though its table of contents does not
/// list them, and Unity's own meshes, which no bundle holds (GameBundles.BuiltIn).
/// </summary>
public class GameBundlesModPrefabsTests
{
    /// <summary>Where Unity's own meshes are, as bundles name it.</summary>
    private const string UnitysOwn = "Library/unity default resources";

    /// <summary>A mod whose bundle lists its build menu alone, and a prefab under another file name.</summary>
    private static TestGame Mod()
    {
        var game = new TestGame();
        var b = game.Bundle("mod");
        b.Prefab("menu");
        b.Prefab("zz_shelf", r => r.Child("plank"), path: "assets/readme.txt");
        b.Prefab("zz_table", path: "assets/New Prefab.prefab");
        game.Save();
        return game;
    }

    [Fact]
    public void AModsPrefabsAreFoundByTheirOwnNames()
    {
        using var game = Mod();

        var index = game.Bundles(mixedVersions: true).Index;

        // A child is no prefab.
        Assert.Equal(["New Prefab", "menu", "zz_shelf", "zz_table"], index.Keys.Order(StringComparer.Ordinal));
        Assert.Equal(index["New Prefab"], index["zz_table"]);
        // The game's bundles list all of theirs.
        Assert.Equal(["New Prefab", "menu"], game.Bundles().Index.Keys.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void AnIndexKeptByAnOlderEditorIsBuiltAgain()
    {
        using var game = Mod();
        string cache = Path.Combine(game.Root, "index.json");
        Assert.Equal(4, game.Bundles(cache, mixedVersions: true).Index.Count);
        string kept = File.ReadAllText(cache);
        Assert.Contains("\"zz_shelf\"", kept);

        // As it was kept before: without these prefabs, nor the word that they were looked for.
        File.WriteAllText(cache, kept.Replace("\"Roots\":true,", "", StringComparison.Ordinal).Replace("\"zz_shelf\"", "\"zz_old\"", StringComparison.Ordinal));

        Assert.Contains("zz_shelf", game.Bundles(cache, mixedVersions: true).Index.Keys);
    }

    [Fact]
    public void AnObjectThatCannotBeReadIsPassedOver()
    {
        using var game = new TestGame();
        var b = game.Bundle("mod");
        b.Prefab("zz_shelf");
        // A transform cut short.
        b.Assets.AddRaw(UnityClass.Transform, UnityTypes.Transform, [1, 2, 3]);
        game.Save();

        Assert.Equal(["zz_shelf"], game.Bundles(mixedVersions: true).Index.Keys);
    }

    [Fact]
    public void UnitysOwnMeshesArePartsOfAModel()
    {
        using var game = new TestGame();
        var b = game.Bundle("mod");
        int unity = b.Assets.External(UnitysOwn);
        var material = Fields.Ref(TestAssets.Material(b, "glass"));
        b.Prefab("zz_window", r =>
        {
            r.Child("pane", c => c.Renderer(Fields.Ref(10202, unity), [material]));
            // Not one that is known, and the same number in the mod's own file (nothing there).
            r.Child("other", c => c.Renderer(Fields.Ref(4242, unity), [material]));
            r.Child("own", c => c.Renderer(Fields.Ref(10202), [material]));
        });
        game.Save();
        var bundles = game.Bundles();

        var part = Assert.Single(bundles.LoadModel("zz_window", room: false)!.Parts);

        Assert.Equal("Cube", GameBundles.BuiltInName(part.Mesh));
        // In no bundle: nothing to read there.
        Assert.Null(bundles.LoadMesh(part.Mesh));
        Assert.Null(GameBundles.BuiltInName(new GameBundles.Where("mod", 10202)));
        Assert.Null(GameBundles.BuiltInName(new GameBundles.Where(GameBundles.BuiltIn, 4242)));
    }

    // The game shows a piece's whole part as it is placed, whatever the prefab was saved with.
    [Fact]
    public void TheWholePartSavedSwitchedOffIsDrawn()
    {
        using var game = new TestGame();
        var b = game.Bundle("mod");
        long mesh = Quad("quad").Add(b);
        var material = Fields.Ref(TestAssets.Material(b, "stone"));
        b.Prefab("zz_floor", r =>
        {
            PrefabNode Part(string name, bool active) => r.Child(name, c =>
            {
                c.Active = active;
                c.Renderer(Fields.Ref(mesh), [material]);
            });
            var whole = Part("new", false);
            var broken = Part("broken", true);
            Part("spare", false);
            r.Mono("WearNTear", new Fields { ["m_new"] = Fields.Ref(whole.Go), ["m_broken"] = Fields.Ref(broken.Go) });
        });
        game.Save();

        Assert.Single(game.Bundles().LoadModel("zz_floor", room: false)!.Parts);
    }

    [Fact]
    public void AnAssetsNameIsReadFromItsPlace()
    {
        using var game = new TestGame();
        var b = game.Bundle("mod");
        long wood = TestAssets.Material(b, "JVLmock_wood");
        long unnamed = TestAssets.Material(b, "");
        var bench = b.Prefab("Bench");
        game.Save();
        var bundles = game.Bundles();

        Assert.Equal("JVLmock_wood", bundles.NameAt(new GameBundles.Where("mod", wood)));
        Assert.Null(bundles.NameAt(new GameBundles.Where("mod", unnamed)));
        Assert.Null(bundles.NameAt(new GameBundles.Where("mod", bench.Go)));
        Assert.Null(bundles.NameAt(new GameBundles.Where("mod", 4242)));
        Assert.Null(bundles.NameAt(new GameBundles.Where("no such bundle", wood)));
    }
}
