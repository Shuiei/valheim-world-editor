using TerrainEditor.App;
using WorldEditor.Tests.Unity;
using Xunit;

namespace WorldEditor.Tests;

/// <summary>
/// A bundle whose files cannot be read (cut short on the disk) among the game's (GameCatalogues.Game): said in the log,
/// closed again, and passed over by what reads the others.
/// </summary>
public class GameCataloguesBrokenBundleTests
{
    [Fact]
    public void ABundleWithAFileCutShortIsClosedAndPassedOver()
    {
        using var game = new TestGame();
        var whole = game.Bundle("whole");
        long stone = TestAssets.Material(whole, "stone");
        game.Save();
        // Its first file is whole; the second ends in the middle of its types.
        var other = new TestBundle("other");
        TestAssets.Material(other, "wood");
        byte[] bytes = other.Assets.ToBytes();
        string broken = Path.Combine(game.BundlesDir, "broken");
        new UnityFsWriter().File("CAB-first", bytes).File("CAB-second", bytes[..120]).Save(broken);
        using var log = Log.Listen();

        using var read = new GameCatalogues.Game(game.BundlesDir);
        read.IndexCabs();
        Assert.Equal("broken", read.CabBundle["cab-first"]);
        Assert.Null(read.Open("broken"));
        Assert.Contains(log.Lines, l => l.Contains("opening the bundle broken (closed again, not read)", StringComparison.Ordinal));

        var visited = new List<(string Cab, long PathId)>();
        read.Visit([new("cab-first", 1), new("cab-nowhere", 1), new("cab-whole", stone)], (_, file, pid) => visited.Add((file.Cab, pid)));
        Assert.Equal([("cab-whole", stone)], visited);

        // Let go of: the file can be opened alone.
        using var alone = new FileStream(broken, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        Assert.True(alone.Length > 0);
    }
}
