using TerrainEditor.Editing;
using TerrainEditor.Save;
using Xunit;

namespace WorldEditor.Tests;

/// <summary>
/// Which locations lead into a dungeon one can look into, and what the dungeon behind each is called
/// (DungeonEntrances.LeadsIn and NameBehind). Locations made up under the game's names take the catalogue's place for a
/// moment: in the "World files" collection, so nothing reads it meanwhile.
/// </summary>
[Collection("World files")]
public class DungeonEntrancesBehindTests
{
    /// <summary>A location as the dungeon scan describes it, with an inside of its own or not, and the dungeon it makes.</summary>
    private static string Location(string name, bool interior, string? dungeon) =>
        $$"""
        "{{name}}":{"clearArea":0,"randomDamage":0,"interior":{{(interior ? 1 : 0)}},"contents":[{{(dungeon == null ? "" : $"[\"{dungeon}\",0,5000,0,0,0,0,1,0]")}}],"spawns":[],"picks":[],"nodes":[-1]}
        """;

    /// <summary>Runs with only these locations known.</summary>
    private static void With(string locations, Action run)
    {
        try
        {
            LocationPrefabs.Use("{\"dungeons\":{},\"rooms\":{},\"locations\":{" + locations + "}}");
            run();
        }
        finally
        {
            LocationPrefabs.Use(File.ReadAllText(Path.Combine(Fixtures.Root, "dungeon-rooms.json")));
        }
    }

    [Theory]
    [InlineData("SunkenCrypt4", true, "DG_SunkenCrypt", "Sunken Crypt")]
    [InlineData("MountainCave02", true, "DG_Cave", "Frost Cave")]
    // An inside that is one cave, not a dungeon of rooms.
    [InlineData("TrollCave02", true, null, "Troll Cave")]
    [InlineData("BearCave", true, null, "Bear Cave")]
    [InlineData("MorgenHole2", true, null, "Morgen Hole")]
    // One the editor has no name for: its own.
    [InlineData("TheDarkestHole", true, null, "TheDarkestHole")]
    // On the ground, but closed: Hildir's tower.
    [InlineData("Hildir_plainsfortress", false, "DG_Hildir_PlainsFortress", "Sealed Tower (Hildir)")]
    public void AnEntranceLeadsIntoItsDungeon(string location, bool interior, string? dungeon, string name)
    {
        With(Location(location, interior, dungeon), () =>
        {
            Assert.True(DungeonEntrances.LeadsIn(StableHash.Of(location)));
            Assert.Equal(name, DungeonEntrances.NameBehind(StableHash.Of(location)).English);
        });
    }

    [Theory]
    [InlineData("WoodHouse1", null)]
    // Laid out the same way as a dungeon, but it is a camp under the sky.
    [InlineData("GoblinCamp2", "DG_GoblinCamp")]
    public void OtherPlacesLeadNowhere(string location, string? dungeon)
    {
        With(Location(location, false, dungeon), () => Assert.False(DungeonEntrances.LeadsIn(StableHash.Of(location))));
    }

    [Fact]
    public void WithoutTheGamesDescriptionTheKnownEntrancesStillLeadIn()
    {
        With("", () =>
        {
            Assert.True(DungeonEntrances.LeadsIn(StableHash.Of("Crypt2")));
            Assert.False(DungeonEntrances.LeadsIn(StableHash.Of("NoSuchLocation")));
            Assert.Equal("", DungeonEntrances.NameBehind(StableHash.Of("NoSuchLocation")).English);
        });
    }

    [Fact]
    public void ALocationIsFoundByItsHash()
    {
        Assert.Equal("Crypt2", LocationPrefabs.Get(StableHash.Of("Crypt2"))?.Name);
        Assert.Null(LocationPrefabs.Get(StableHash.Of("NoSuchLocation")));
    }
}
