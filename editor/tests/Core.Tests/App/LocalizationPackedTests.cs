using AssetsTools.NET;
using TerrainEditor.App;
using WorldEditor.Tests.Unity;
using Xunit;

namespace WorldEditor.Tests;

/// <summary>
/// The game's texts (GameCatalogues.Localization) read from resources.assets, loose in the game's data folder or packed
/// in data.unity3d there, and what is said when neither has them.
/// </summary>
public class LocalizationPackedTests
{
    private const string Table = "Token,English,German\nitem_wood,Wood,Holz\nitem_stone,Stone,\nitem_wood,Timber,Bauholz\n,Nameless,Namenlos\nalone\n";

    /// <summary>
    /// A game whose texts are packed in data.unity3d: a bundle with this file in it, holding the table.
    /// </summary>
    private static TestGame Packed(string file = "resources.assets", bool lzma = false)
    {
        var game = new TestGame();
        var texts = new SerializedFileWriter();
        texts.Add(UnityClass.TextAsset, UnityTypes.TextAsset, new Fields { ["m_Name"] = "localization_items", ["m_Script"] = Table });
        byte[] bundle = new UnityFsWriter { Lz4 = !lzma }.File("globalgamemanagers", new SerializedFileWriter().ToBytes()).File(file, texts.ToBytes()).ToBytes();
        File.WriteAllBytes(Path.Combine(game.DataDir, "data.unity3d"), lzma ? AsLzma(bundle) : bundle);
        return game;
    }

    /// <summary>A stored bundle packed as LZMA.</summary>
    private static byte[] AsLzma(byte[] stored)
    {
        var file = new AssetBundleFile();
        file.Read(new AssetsFileReader(new MemoryStream(stored)));
        using var packed = new MemoryStream();
        file.Pack(new AssetsFileWriter(packed), AssetBundleCompressionType.LZMA);
        file.Close();
        return packed.ToArray();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheTextsAreReadFromAPackedGame(bool lzma)
    {
        using var game = Packed(lzma: lzma);

        var english = GameCatalogues.Localization.English(game.BundlesDir);

        // The first text of a token wins.
        Assert.Equal("Wood", english["item_wood"]);
        Assert.Equal("Stone", english["item_stone"]);
        Assert.DoesNotContain("alone", english.Keys);
    }

    [Fact]
    public void TheTextsAreGivenInTheLanguagesAskedFor()
    {
        using var game = Packed();

        var texts = GameCatalogues.Localization.In(game.BundlesDir, ["German", "Klingon", "English"]);

        Assert.Equal(["item_stone", "item_wood"], texts.Keys.Order(StringComparer.Ordinal));
        Assert.Equal(["Holz", null, "Wood"], texts["item_wood"]);
        // Not translated: none in that language.
        Assert.Equal([null, null, "Stone"], texts["item_stone"]);
    }

    [Fact]
    public void AGameWithoutItsTextsIsSaid()
    {
        using var game = new TestGame();
        Assert.Contains("resources.assets", Assert.Throws<FileNotFoundException>(() => GameCatalogues.Localization.English(game.BundlesDir)).Message, StringComparison.Ordinal);

        using var other = Packed(file: "sharedassets0.assets");
        Assert.Contains("holds no resources.assets", Assert.Throws<FileNotFoundException>(() => GameCatalogues.Localization.English(other.BundlesDir)).Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ABrokenPackedGameIsLetGoOf()
    {
        using var game = new TestGame();
        string packed = Path.Combine(game.DataDir, "data.unity3d");
        File.WriteAllText(packed, "not a bundle");

        Assert.ThrowsAny<Exception>(() => GameCatalogues.Localization.English(game.BundlesDir));

        // Not held open: it can be opened by this test alone.
        using var alone = new FileStream(packed, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        Assert.Equal(12, alone.Length);
    }
}
