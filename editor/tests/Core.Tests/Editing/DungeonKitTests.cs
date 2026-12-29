using TerrainEditor.Editing;
using Xunit;

namespace WorldEditor.Tests;

/// <summary>
/// The biomes' palettes: a spawner stands for one creature, so an elite that comes back is the elite it names.
/// </summary>
public class DungeonKitTests
{
    [Fact]
    public void ASpawnerStandsForOneCreature()
    {
        // The Black Forest's elite was Spawner_Skeleton with Skeleton_NoArcher: with Respawn on, an ordinary skeleton
        // (archers too) came back; with it off, a sword skeleton stood.
        var pairs = DungeonKit.Biomes.SelectMany(b => b.Foes).ToList();
        // Not every elite's spawner is a usual monster's too, but some are.
        var shared = DungeonKit.Biomes.SelectMany(b => b.Elites).SelectMany(e => pairs.Where(f => f.Spawner == e.Spawner).Select(f => (Elite: e, Foe: f)));
        Assert.All(shared, p => Assert.Equal(p.Elite.Creature, p.Foe.Creature), throwIfEmpty: true);
    }

    [Fact]
    public void AMaterialABiomeAndAStyleAreFoundWhateverTheirCase()
    {
        Assert.Equal("Marble", DungeonKit.MaterialOf("marble").Name);
        Assert.Equal("Deep North", DungeonKit.BiomeOf("DEEP NORTH").Name);
        Assert.Equal("Goblin warren", DungeonKit.StyleOf("goblin Warren").Name);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("Nowhere")]
    public void ANameTheKitDoesNotHaveIsAStoneCryptOfTheBlackForest(string? name)
    {
        Assert.Equal("Stone", DungeonKit.MaterialOf(name).Name);
        Assert.Equal("Black Forest", DungeonKit.BiomeOf(name).Name);
        Assert.Equal("Crypt", DungeonKit.StyleOf(name).Name);
    }

    [Theory]
    [InlineData("Crypt", "Tomb")]
    [InlineData("Catacombs", "Ossuary")]
    [InlineData("Temple", "Shrine")]
    [InlineData("Fortress", "Keep")]
    [InlineData("Prison", "Gaol")]
    [InlineData("Dvergr hold", "Delve")]
    [InlineData("Goblin warren", "Warren")]
    [InlineData("Ruins", "Ruins")]
    public void ADungeonsNameStartsWithAWordOfItsStyle(string style, string word)
    {
        Assert.Contains(word, DungeonKit.NameStarts(style));
        // Only its own style's.
        Assert.Equal([style], DungeonKit.Styles.Select(s => s.Name).Where(s => DungeonKit.NameStarts(s).Contains(word)));
    }
}
