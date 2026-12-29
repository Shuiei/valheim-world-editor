using System.Numerics;
using TerrainEditor.App;
using TerrainEditor.Editing;
using TerrainEditor.Save;
using Xunit;

namespace WorldEditor.Tests;

/// <summary>
/// Whether an object added in the session counts as a player-built piece (ZoneCensus.IsBuilt): a builder given in its
/// data decides, and "0" is no builder.
/// </summary>
public class ZoneCensusBuiltTests
{
    /// <summary>An added object with a builder given in its data.</summary>
    private static NewObject WithCreator(string value) =>
        new(-1, 7, Vector3.Zero, Vector3.Zero, 0f, Data: [new ObjectField("longs", ObjectField.CreatorKey, value)]);

    [Fact]
    public void AGivenBuilderMakesTheObjectABuiltPiece()
    {
        Assert.True((bool)PrivateCall.Static(typeof(ZoneCensus), "IsBuilt", null, WithCreator("123"))!);
    }

    [Fact]
    public void AGivenBuilderOfZeroMakesTheObjectNoBuiltPiece()
    {
        Assert.False((bool)PrivateCall.Static(typeof(ZoneCensus), "IsBuilt", null, WithCreator("0"))!);
    }

    private static bool IsBuilt(WorldSave? world, NewObject n) => (bool)PrivateCall.Static(typeof(ZoneCensus), "IsBuilt", world, n)!;

    [Fact]
    public void ABuilderTakenAwayMakesTheObjectNoBuiltPiece()
    {
        Assert.False(IsBuilt(null, new NewObject(-1, Fixtures.Hash("wood_fence"), Vector3.Zero, Vector3.Zero, 0f, Data: [new ObjectField("longs", ObjectField.CreatorKey, null)])));
    }

    [Fact]
    public void AnEditedObjectIsBuiltWhenItsOwnDataHasABuilder()
    {
        static NewObject With(byte[] raw) => new(-1, Fixtures.Hash("wood_fence"), Vector3.Zero, Vector3.Zero, 0f, Fresh: false, Raw: raw);

        Assert.True(IsBuilt(null, With(MadeObjects.Piece("wood_fence", Vector3.Zero, 777))));
        Assert.False(IsBuilt(null, With(MadeObjects.Piece("wood_fence", Vector3.Zero, 0))));
        Assert.False(IsBuilt(null, With(MadeObjects.Zdo("wood_fence", Vector3.Zero))));
    }

    [Fact]
    public void AMovedObjectIsBuiltWhenItsSourceIs()
    {
        var world = WorldSave.LoadLive(File.ReadAllBytes(Fixtures.Snapshot), "live");
        var at = new Vector3(640, 30, 640);
        var came = world.MergeLive([(10, 10)], [(4242, 1, MadeObjects.Piece("wood_fence", at, 777)), (4242, 2, MadeObjects.Zdo("wood_fence", at + Vector3.UnitX))], _ => false, _ => false)!;
        int built = came.Added.Single(id => world.ObjectRefs[id].Creator == 777), own = came.Added.Single(id => id != built);
        NewObject From(int? source) => new(-1, Fixtures.Hash("wood_fence"), at, Vector3.Zero, 0f, SourceId: source, Fresh: false);

        Assert.True(IsBuilt(world, From(built)));
        Assert.False(IsBuilt(world, From(own)));
        // Without a source the world has, its kind decides: players build it.
        Assert.All(new int?[] { null, -5, world.ObjectRefs.Count }, s => Assert.True(IsBuilt(world, From(s))));
    }
}
