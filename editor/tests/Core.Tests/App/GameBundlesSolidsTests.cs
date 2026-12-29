using System.Numerics;
using TerrainEditor.App;
using WorldEditor.Tests.Unity;
using Xunit;

using static WorldEditor.Tests.GameBundlesTestAssets;

namespace WorldEditor.Tests;

/// <summary>
/// What a prefab stops a player with (GameBundles.LoadSolids): its solid colliders as triangles, those that are off,
/// triggers or on a layer a player goes through left out, and whether a player opens or breaks it to get past.
/// </summary>
public class GameBundlesSolidsTests
{
    /// <summary>The solids of a prefab made by <paramref name="build"/>.</summary>
    private static GameBundles.Solids Solids(Action<TestBundle, PrefabNode> build, bool room = false)
    {
        using var game = new TestGame();
        var b = game.Bundle("b_house");
        b.Prefab("House", r => build(b, r));
        var solids = SavedGameBundles.Of(game).LoadSolids("House", room);
        Assert.NotNull(solids);
        return solids;
    }

    /// <summary>The box round the triangles, and how many there are.</summary>
    private static (Vector3 Min, Vector3 Max, int Count) Bounds(GameBundles.Solids s)
    {
        var at = Enumerable.Range(0, s.Corners.Length / 3).Select(i => new Vector3(s.Corners[i * 3], s.Corners[i * 3 + 1], s.Corners[i * 3 + 2])).ToList();
        return (at.Aggregate(Vector3.Min), at.Aggregate(Vector3.Max), at.Count / 3);
    }

    /// <summary>Two places nearly the same.</summary>
    private static void Near(Vector3 expected, Vector3 actual) => Assert.True(Vector3.Distance(expected, actual) < 0.001f, $"{expected} / {actual}");

    [Fact]
    public void ABoxIsPlacedByItsObjectAndTheRootsScaleIsLeftOut()
    {
        var s = Solids((_, r) =>
        {
            r.Scale = (2, 2, 2);
            r.Child("wall", c =>
            {
                c.Position = (10, 0, 0);
                c.Box((0, 1, 0), (4, 2, 1));
            });
        });
        var (min, max, count) = Bounds(s);
        Assert.Equal(12, count);
        Near(new Vector3(8, 0, -0.5f), min);
        Near(new Vector3(12, 2, 0.5f), max);
        Assert.Equal([2f, 2f, 2f], s.RootScale);
        Assert.Equal("House", s.Name);
        Assert.False(s.GivesWay);
    }

    [Fact]
    public void ABallAndACapsuleAreRound()
    {
        var (min, max, count) = Bounds(Solids((_, r) => r.Sphere((0, 2, 0), 1)));
        Assert.Equal((1f, 3f), (min.Y, max.Y));
        Assert.Equal(1f, max.Z, 3);
        Assert.True(count > 20);
        // Lying along x, 4 m long.
        (min, max, _) = Bounds(Solids((_, r) => r.Capsule((0, 0, 0), 0.5, 4, 0)));
        Assert.Equal((-2f, 2f), (min.X, max.X));
        Assert.Equal(0.5f, max.Y, 3);
        // Shorter than it is wide: a ball.
        (min, max, _) = Bounds(Solids((_, r) => r.Capsule((0, 0, 0), 0.5, 0.2, 1)));
        Assert.Equal((-0.5f, 0.5f), (min.Y, max.Y));
    }

    [Fact]
    public void AMeshColliderIsItsMesh()
    {
        var (min, max, count) = Bounds(Solids((b, r) => r.MeshCollider(Quad("wall").Add(b))));
        Assert.Equal(2, count);
        Near(Vector3.Zero, min);
        Near(new Vector3(1, 1, 0), max);
    }

    [Theory]
    // Unity's own cube, ball, capsule, cylinder, plane and quad: no file of the game holds them.
    [InlineData(10202, 12, 0.5f, 0.5f)]
    [InlineData(10207, 100, 0.5f, 0.5f)]
    [InlineData(10208, 100, 0.5f, 1f)]
    [InlineData(10206, 100, 0.5f, 1f)]
    [InlineData(10209, 2, 5f, 0f)]
    [InlineData(10210, 2, 0f, 0.5f)]
    public void UnitysOwnShapesAreKnown(long shape, int triangles, float deep, float high)
    {
        var (_, max, count) = Bounds(Solids((_, r) => r.MeshCollider(shape)));
        Assert.Equal(triangles, count);
        Assert.Equal(deep, max.Z, 3);
        Assert.Equal(high, max.Y, 3);
    }

    [Fact]
    public void WhatStopsNoPlayerIsLeftOut()
    {
        var s = Solids((b, r) =>
        {
            r.Box((0, 0, 0), (1, 1, 1), enabled: false);
            r.Box((0, 0, 0), (1, 1, 1), trigger: true);
            // A mesh that is nowhere.
            r.MeshCollider(4242);
            // A layer of effects, and a part switched off.
            r.Child("glow", c =>
            {
                c.Layer = 4;
                c.Box((0, 0, 0), (1, 1, 1));
            });
            r.Child("off", c =>
            {
                c.Active = false;
                c.Box((0, 0, 0), (1, 1, 1));
            });
            // Drawn, but nothing to bump into.
            r.Child("cloth", c => c.Renderer(Fields.Ref(Quad("cloth").Add(b)), [Fields.Ref(TestAssets.Material(b, "red"))]));
        });
        Assert.Empty(s.Corners);
    }

    [Fact]
    public void ARoomLeavesOutItsSavedObjects()
    {
        static void Build(TestBundle b, PrefabNode r)
        {
            r.Box((0, 0, 0), (1, 1, 1));
            r.Child("chest", c =>
            {
                c.Mono("ZNetView", new Fields { ["m_persistent"] = true });
                c.Box((5, 0, 0), (1, 1, 1));
            });
        }
        Assert.Equal(12, Bounds(Solids(Build, room: true)).Count);
        Assert.Equal(24, Bounds(Solids(Build)).Count);
    }

    [Theory]
    [InlineData("Door", null, true)]
    [InlineData("Destructible", null, true)]
    // A rusty gate: worn down, with a name shown over it.
    [InlineData("WearNTear", "HoverText", true)]
    // A building piece, and a sign.
    [InlineData("WearNTear", null, false)]
    [InlineData("HoverText", null, false)]
    public void WhatAPlayerOpensOrBreaksGivesWay(string script, string? other, bool givesWay)
    {
        var s = Solids((_, r) =>
        {
            r.Mono(script);
            if (other != null)
            {
                r.Mono(other);
            }
            r.Box((0, 0, 0), (1, 1, 1));
        });
        Assert.Equal(givesWay, s.GivesWay);
    }

    [Fact]
    public void APrefabTheGameDoesNotHaveHasNone()
    {
        using var game = new TestGame();
        game.Bundle("b_house").Prefab("House");
        Assert.Null(SavedGameBundles.Of(game).LoadSolids("Castle", room: false));
    }
}
