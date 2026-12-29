using System.Text.Json;
using TerrainEditor.App;
using TerrainEditor.Editing;
using Xunit;

namespace WorldEditor.Tests;

/// <summary>
/// The one list of fronts (PieceFronts): what was looked at by hand first, then what the game's files tell (the tests'
/// copy of "piece-fronts"), and nothing for a piece without a front. Runs alone: one test changes what was read.
/// </summary>
[Collection("DataDir")]
public class PieceFrontsTests
{
    [Theory]
    // Seats: most look to +z.
    [InlineData("piece_chair", 0)]
    [InlineData("piece_throne01", 0)]
    [InlineData("piece_bench01", 0)]
    [InlineData("piece_logbench01", 180)]
    // Machines, by the side they put things out.
    [InlineData("charcoal_kiln", 0)]
    [InlineData("windmill", 0)]
    [InlineData("smelter", 90)]
    [InlineData("piece_oven", 90)]
    [InlineData("blastfurnace", 270)]
    // Looked at by hand.
    [InlineData("piece_chest_wood", 0)]
    [InlineData("piece_workbench", 0)]
    [InlineData("prop_chest_warderobe", 180)]
    [InlineData("chest_hildir1", 270)]
    // By hand over what the files tell: the seat on a ram looks back.
    [InlineData("BatteringRam", 0)]
    // Seats that look several ways, a round table, a pot, a wall, not a prefab.
    [InlineData("piece_blackwood_bench", null)]
    [InlineData("piece_blackwood_bench01", null)]
    [InlineData("piece_bathtub", null)]
    [InlineData("piece_table_round", null)]
    [InlineData("piece_cauldron", null)]
    [InlineData("woodwall", null)]
    [InlineData("no_such_piece", null)]
    public void APrefabsFrontIsTheSideTheListTells(string prefab, int? front) => Assert.Equal(front, PieceFronts.Of(prefab));

    [Fact]
    public void ThePrefabsLookedAtAreTurnedByQuarters()
    {
        Assert.True(PieceFronts.Looked.Count > 100);
        Assert.All(PieceFronts.Looked, p => Assert.Contains(PieceFronts.Of(p), new int?[] { 0, 90, 180, 270 }));
    }

    [Fact]
    public void WhatTheFilesTellIsTakenInWholeAndTheHandListStays()
    {
        string game = File.ReadAllText(Path.Combine(Fixtures.Root, "piece-fronts.json"));
        try
        {
            PieceFronts.Use("""{"zz_seat":90,"piece_chest_wood":90}""");

            Assert.Equal(90, PieceFronts.Of("zz_seat"));
            Assert.Equal(0, PieceFronts.Of("piece_chest_wood"));
            Assert.Null(PieceFronts.Of("piece_chair"));
            Assert.ThrowsAny<JsonException>(() => PieceFronts.Use("{"));
            Assert.Equal(90, PieceFronts.Of("zz_seat"));
        }
        finally
        {
            PieceFronts.Use(game);
        }
        Assert.Equal(0, PieceFronts.Of("piece_chair"));
        Assert.Contains("piece-fronts", GameData.KindNames);
    }
}
