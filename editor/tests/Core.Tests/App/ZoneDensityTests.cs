using System.Globalization;
using System.Numerics;
using TerrainEditor.App;
using TerrainEditor.Editing;
using TerrainEditor.Save;
using Xunit;

namespace WorldEditor.Tests;

/// <summary>
/// The objects of every zone read once and counted by group (ZoneDensity, DensityCounts), with the session's edits.
/// </summary>
public sealed class ZoneDensityTests : IDisposable
{
    private readonly TempWorld _w = new();
    private readonly WorldSave _world;
    private readonly EditStore _edits;
    private int _next = -1;

    public ZoneDensityTests()
    {
        Fixtures.UseGameData();
        _world = _w.Load();
        _edits = new EditStore(_world);
    }

    /// <inheritdoc/>
    public void Dispose() => _w.Dispose();

    /// <summary>An object to add in the middle of a zone, with or without a builder.</summary>
    private NewObject At(string prefab, int x, int z, bool built = false) => new(_next--, Fixtures.Hash(prefab), new Vector3(x * 64, 30, z * 64), Vector3.Zero, 0f,
        Data: [new ObjectField("longs", ObjectField.CreatorKey, built ? "777" : "0")]);

    /// <summary>What every zone holds now.</summary>
    private ZoneDensity Read() => ZoneDensity.Read(_world, _edits, null, TestContext.Current.CancellationToken);

    [Fact]
    public void TheSavesObjectsAreCountedButThoseDeletedInTheSession()
    {
        var before = Read().Count(DensityGroup.Everything);
        Assert.True(before.At(0, 0) > 0);
        Assert.Equal(before.Zones.Values.Sum(), before.Total);
        int gone = Enumerable.Range(0, _world.ObjectRefs.Count).First(i => _world.ObjectRefs[i].Zone == (0, 0) && !DensityGroups.IsBookkeeping(_world.ObjectRefs[i].Prefab));
        _edits.SetDeleted([gone], true);
        Assert.Equal(before.At(0, 0) - 1, Read().Count(DensityGroup.Everything).At(0, 0));
    }

    [Fact]
    public void ObjectsAddedInTheSessionAreCountedInTheirGroups()
    {
        _edits.AddObjects([At("piece_groundtorch_wood", 20, 20, built: true), At("Boar", 20, 20), At("Wood", 20, 20), At("Beech1", 20, 20), At("Beech1", 20, 20)]);
        var read = Read();
        int In(DensityGroup g) => read.Count(g).At(20, 20);
        Assert.Equal((5, 1, 1, 1, 1), (In(DensityGroup.Everything), In(DensityGroup.Built), In(DensityGroup.Creatures), In(DensityGroup.Items), In(DensityGroup.Lights)));
        // A zone holding none of a group is no zone of it.
        Assert.Equal([(20, 20)], read.Count(DensityGroup.Creatures).Zones.Keys);
    }

    [Fact]
    public void BookkeepingIsCountedOnlyWhenAsked()
    {
        _edits.AddObjects([At("_ZoneCtrl", 20, 20), At("LocationProxy", 20, 20), At("Beech1", 20, 20)]);
        var read = Read();
        Assert.Equal(1, read.Count(DensityGroup.Everything).At(20, 20));
        Assert.Equal(3, read.Count(DensityGroup.Everything, bookkeeping: true).At(20, 20));
    }

    [Fact]
    public void ObjectsOutsideTheWorldAreLeftOut()
    {
        int past = (int)(_world.Rules.TotalRadius / 64) + 5;
        _edits.AddObjects([At("Beech1", past, 0)]);
        Assert.Equal(0, Read().Count(DensityGroup.Everything).At(past, 0));
    }

    [Fact]
    public void AZoneIsCountedWithItsNeighboursTwoZonesEachWay()
    {
        _edits.AddObjects([At("Boar", 30, 30), At("Boar", 32, 28), At("Boar", 28, 32), At("Boar", 33, 30)]);
        var counts = Read().Count(DensityGroup.Creatures);
        Assert.Equal(5, DensityCounts.Side);
        Assert.Equal(1, counts.At(30, 30));
        Assert.Equal(3, counts.Around(30, 30));
    }

    [Fact]
    public void TheHeaviestZonesComeFirst()
    {
        _edits.AddObjects([At("Boar", 30, 30), At("Boar", 40, 40), At("Boar", 40, 40), At("Boar", 20, 30)]);
        var counts = Read().Count(DensityGroup.Creatures);
        Assert.Equal([((40, 40), 2), ((20, 30), 1), ((30, 30), 1)], counts.Heaviest(9));
        Assert.Equal([((40, 40), 2)], counts.Heaviest(1));
    }

    [Fact]
    public void AZonesKindsAreNamedTheMostCommonFirst()
    {
        const int Unknown = 1234567;
        _edits.AddObjects([At("Neck", 30, 30), At("Boar", 30, 30), At("Greydwarf", 30, 30), At("Greydwarf", 30, 30),
            new NewObject(_next--, Unknown, new Vector3(30 * 64, 30, 30 * 64), Vector3.Zero, 0f)]);
        var counts = Read().Count(DensityGroup.Everything);
        Assert.Equal([("Greydwarf", 2), (Unknown.ToString(CultureInfo.InvariantCulture), 1), ("Boar", 1), ("Neck", 1)], counts.Kinds(30, 30));
        Assert.Empty(counts.Kinds(31, 30));
    }

    [Fact]
    public void AKindBuiltAndNotIsOneKind()
    {
        _edits.AddObjects([At("wood_floor", 30, 30, built: true), At("wood_floor", 30, 30)]);
        Assert.Equal([("wood_floor", 2)], Read().Count(DensityGroup.Everything).Kinds(30, 30));
    }

    [Fact]
    public void TheReadingSaysHowFarItIsAndCanBeStoppedOnTheWay()
    {
        _edits.AddObjects([.. Enumerable.Range(0, 20000).Select(_ => At("Beech1", 30, 30))]);
        List<double> done = [];
        ZoneDensity.Read(_world, _edits, done.Add, TestContext.Current.CancellationToken);
        Assert.NotEmpty(done);
        Assert.All(done, d => Assert.InRange(d, 0, 1));
        using var stop = new CancellationTokenSource();
        int told = 0;
        Assert.Throws<OperationCanceledException>(() => ZoneDensity.Read(_world, _edits, _ => { told++; stop.Cancel(); }, stop.Token));
        Assert.Equal(1, told);
    }

    [Fact]
    public void AReadingStoppedBeforeItStartsReadsNothing() =>
        Assert.Throws<OperationCanceledException>(() => ZoneDensity.Read(_world, _edits, null, new CancellationToken(canceled: true)));
}
