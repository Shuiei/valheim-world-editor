using System.Numerics;
using TerrainEditor.App;
using TerrainEditor.Save;
using ValheimWorldEditor.Sdk;
using Xunit;

namespace WorldEditor.Tests;

/// <summary>
/// Where running extensions place linked parts (ModExtensions.LinkFrameOf, LinkPlaceOf): the first placer of the prefab
/// that gives a place is used, its turn made of unit length; a place that is not finite or has no turn is none. Runs
/// alone (the extensions in use are shared).
/// </summary>
[Collection("DataDir")]
public sealed class ModExtensionsLinkPlacersTests : IDisposable
{
    /// <summary>Forgets the extensions in use.</summary>
    public void Dispose() => ModExtensions.Forget();

    /// <summary>An extension registering these placers, all for the prefab "raft".</summary>
    private sealed class Placers(params LinkFrame?[] frames) : IWorldEditorExtension
    {
        public void Register(IExtensionRegistry registry)
        {
            foreach (var frame in frames)
            {
                registry.AddLinkPlacer(new Fixed(frame), "raft");
            }
        }
    }

    /// <summary>A placer giving one place for everything.</summary>
    private sealed class Fixed(LinkFrame? frame) : ILinkPlacer
    {
        public LinkFrame? FrameOf(IObjectView obj) => frame;

        public LinkFrame? PlaceOf(IObjectView part, IObjectView parent) => frame;
    }

    private static readonly int Raft = StableHash.Of("raft");

    private static ObjectView View => new("raft", Vector3.Zero, Vector3.Zero, new ZdoData());

    [Fact]
    public void TheFirstPlacerThatGivesAPlaceIsUsedWithAUnitTurn()
    {
        var place = new LinkFrame(new Vector3(1, 2, 3), new Quaternion(0, 0, 0, 2));
        ModExtensions.UseForTests(("None", new Placers()), ("Rafts", new Placers(null, place, new LinkFrame(Vector3.One, Quaternion.Identity))));

        Assert.Equal((new Vector3(1, 2, 3), Quaternion.Identity), ModExtensions.LinkFrameOf(Raft, View));
        Assert.Equal((new Vector3(1, 2, 3), Quaternion.Identity), ModExtensions.LinkPlaceOf(Raft, View, View));
    }

    [Fact]
    public void WithoutAPlaceThereIsNone()
    {
        ModExtensions.UseForTests(("Rafts", new Placers([null])));

        Assert.Null(ModExtensions.LinkFrameOf(Raft, View));
        Assert.Null(ModExtensions.LinkPlaceOf(Raft, View, View));
        Assert.Null(ModExtensions.LinkFrameOf(StableHash.Of("cart"), View));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    public void APlaceWithANumberThatIsNotFiniteIsNone(int at)
    {
        float[] n = [1, 2, 3, 0, 0, 0, 1];
        n[at] = float.NaN;
        ModExtensions.UseForTests(("Rafts", new Placers(new LinkFrame(new Vector3(n[0], n[1], n[2]), new Quaternion(n[3], n[4], n[5], n[6])))));

        Assert.Null(ModExtensions.LinkFrameOf(Raft, View));
    }

    [Fact]
    public void APlaceWithoutATurnIsNone()
    {
        ModExtensions.UseForTests(("Rafts", new Placers(new LinkFrame(Vector3.One, default))));

        Assert.Null(ModExtensions.LinkFrameOf(Raft, View));
    }
}
