using TerrainEditor.Editing;
using WorldEditor.Tests;
using Xunit;
using static TerrainEditor.Desktop.Tests.WorldSessionRun;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// The history file (HistoryFile) where it is not the world's, or damaged, and a step's points on the corner of four
/// zones.
/// </summary>
[Collection("DataDir")]
public sealed class HistoryFileForeignTests
{
    // The file's name is a short hash of the world's key: the key inside is what counts.
    [Fact]
    public void AnotherWorldsHistoryIsNotTaken()
    {
        using var r = new RecoveryRun();
        using var other = new TempWorld();
        string theirs;
        using (var world = WorldSession.Open(other.Dir))
        {
            Assert.True(RaisedZone(world, 32, 32).Save().Saved);
            theirs = HistoryFile.PathOf(HistoryFile.KeyOf(world));
        }
        using (var probe = WorldSession.Open(r.Dir))
        {
            File.Copy(theirs, HistoryFile.PathOf(HistoryFile.KeyOf(probe)));
        }

        using var mine = WorldSession.Open(r.Dir);
        Assert.Null(mine.Restored);
        using var again = WorldSession.Open(other.Dir);
        Assert.Equal(1, again.Restored!.Steps);
    }

    [Fact]
    public void AHistoryDamagedOnItsWayAcrossAReloadStartsOver()
    {
        using var r = new RecoveryRun();
        using var world = WorldSession.Open(r.Dir);
        RaisedZone(world, 32, 32);

        Assert.NotNull(HistoryFile.TakeBack(world, HistoryFile.Carry(world, world.Area!.Export())!, []));
        Assert.Null(HistoryFile.TakeBack(world, [1, 2, 3], []));
    }

    [Fact]
    public void APointOnTheCornerOfFourZonesGoesWithTheResetOfAnyOfThem()
    {
        // x 32 and z 32 are the edges between zones 0 and 1.
        List<(int X, int Z)> points = [(32, 32), (33, 32), (32, 33), (40, 40)];
        var values = new Ground.State(new float[4], new float[4], new byte[4], new float[16], new byte[4], [1f, 2f, 3f, 4f]);

        (List<(int X, int Z)> Points, float[] Lift) Without(int x, int z)
        {
            var reset = new Dictionary<(int, int), ZoneReset> { [(x, z)] = new ZoneReset(x, z, KeepBuildings: true, Ground: true) };
            var (left, _, after, _) = new HistoryFile.Fitting((_, _) => 0f, reset, Carried: true).LeaveOutReset(points, values, values, [(0, 0), (1, 0), (0, 1), (1, 1)]);
            return (left, after.Lift);
        }

        // Only the corner itself is on zone 0, 0.
        Assert.Equal([(33, 32), (32, 33), (40, 40)], Without(0, 0).Points);
        Assert.Equal([2f, 3f, 4f], Without(0, 0).Lift);
        Assert.Equal([(32, 33), (40, 40)], Without(1, 0).Points);
        Assert.Equal([(33, 32), (40, 40)], Without(0, 1).Points);
        Assert.Empty(Without(1, 1).Points);
    }
}
