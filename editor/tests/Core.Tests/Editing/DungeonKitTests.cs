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
}
