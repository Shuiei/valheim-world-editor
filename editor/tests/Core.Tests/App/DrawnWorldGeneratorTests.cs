using TerrainEditor.App;
using TerrainEditor.Save;
using ValheimWorldEditor.Sdk;
using Xunit;
using K = TerrainEditor.App.MasterMap.Kind;

namespace WorldEditor.Tests;

/// <summary>
/// The editor's own generator (DrawnWorldGenerator, as WorldGenerators.Drawn): a map without a start kept in a world
/// file's header and read back, the headers it refuses, and what it leaves to the rest of the editor.
/// </summary>
public class DrawnWorldGeneratorTests
{
    private static ModGenerator Drawn => WorldGenerators.Drawn;

    /// <summary>A header read: the game's file version, the land's version, then the kept map's length.</summary>
    private static string Refused(string land, int length)
    {
        using MemoryStream header = new();
        using BinaryWriter w = new(header);
        w.Write(42);
        w.Write(land);
        w.Write(length);
        w.Flush();
        header.Position = 0;
        using ValheimReader pkg = new(header);
        return Assert.Throws<GeneratorHeaderException>(() => Drawn.ReadHeader(pkg, out _)).Message;
    }

    [Fact]
    public void AMapWithoutAStartIsReadBackWithoutOne()
    {
        var map = new MasterMap();
        map.Disc(1000, 1000, 100, K.Plains);
        using MemoryStream header = new();
        using BinaryWriter w = new(header);

        Drawn.WriteHeader(w, 42, DrawnWorldGenerator.Settings(map));
        w.Flush();
        header.Position = 0;
        using ValheimReader pkg = new(header);
        var read = Assert.IsType<MasterMap>(Drawn.ReadHeader(pkg, out int version).Value);

        Assert.Equal(42, version);
        Assert.Null(read.Start);
        Assert.Equal(map.Stamp(), read.Stamp());
    }

    [Fact]
    public void AMapOfAnotherLandVersionIsRefused() =>
        Assert.Equal(Lang.T("masterMap.error.landVersion", "99", MasterMapWorlds.LandVersion), Refused("99", 0));

    [Theory]
    [InlineData(-1)]
    [InlineData((64 << 20) + 1)]
    public void AMapOfNoLengthIsRefused(int length) =>
        Assert.Equal(Lang.T("masterMap.error.damaged"), Refused(MasterMapWorlds.LandVersion, length));

    [Fact]
    public void ItHasNoProblemNewWorldOrNotesOfItsOwn()
    {
        var settings = DrawnWorldGenerator.Settings(new MasterMap());

        Assert.Null(Drawn.Problem(settings));
        Assert.Null(Drawn.NewWorldSettings());
        Assert.Empty(Drawn.Notes(settings, new ExpandWorldSettings()));
    }

    [Fact]
    public void ItLaysNoGroundOutItself() =>
        Assert.Contains("lays no ground out itself", Assert.Throws<InvalidOperationException>(() => Drawn.Rules(new GeneratorSettings("no map", 1), null)).Message);
}
