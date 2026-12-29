using System.Numerics;
using TerrainEditor.Save;
using Xunit;
using static TerrainEditor.Desktop.Tests.ClipboardSetup;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// Place and paste under a Mask with a soft edge: objects thinned out by it, the same ones each time, single objects and
/// runs of pieces not, and a paste's site dug only a share of the way.
/// </summary>
public class MaskSoftPlaceTests
{
    /// <summary>A grid of trees every metre over most of the area (Grid mode).</summary>
    private static PlaceTool Trees(Func<int, float>? mask)
    {
        var (t, _) = SharedPlaceTool.Tool();
        t.Mode = PlaceTool.Modes.Grid;
        t.Cell = 2;
        t.GridA = new Vector2(10, 10);
        t.GridB = new Vector2(70, 70);
        t.Mask = () => mask;
        return t;
    }

    [Fact]
    public void ObjectsAreThinnedOutByTheMasksShare()
    {
        int all = Trees(null).Preview(null).Count;
        Assert.Equal(900, all);
        Assert.Equal(all, Trees(_ => 1).Preview(null).Count);
        Assert.Empty(Trees(_ => 0).Preview(null));
        Assert.InRange(Trees(_ => 0.25f).Preview(null).Count, 150, 300);
        Assert.InRange(Trees(_ => 0.75f).Preview(null).Count, 600, 750);
    }

    [Fact]
    public void TheSameLayoutIsThinnedOutTheSameWay()
    {
        var t = Trees(_ => 0.5f);
        var first = t.Preview(null).Select(o => o.G).ToList();
        Assert.Equal(first, t.Preview(null).Select(o => o.G));
        // A stronger mask keeps those and adds others.
        t.Mask = () => _ => 0.8f;
        var more = t.Preview(null).Select(o => o.G).ToHashSet();
        Assert.True(more.Count > first.Count);
        Assert.All(first, g => Assert.Contains(g, more));
    }

    [Fact]
    public void ASingleObjectGoesWhereItIsPut()
    {
        var (t, _) = SharedPlaceTool.Tool();
        t.OneAtATime = true;
        t.Mask = () => _ => 0.001f;
        Assert.Single(t.Preview(new Vector2(40, 40)));
        t.Mask = () => _ => 0;
        Assert.Empty(t.Preview(new Vector2(40, 40)));
    }

    [Fact]
    public void ARunOfPiecesHasNoHolesInTheEdge()
    {
        var w = TestScenes.Flat(2).Scene;
        Assert.All(Enumerable.Range(5, 100), x => Assert.True(PlaceTool.OnRunBlock(w, x, 20, _ => 0.01f)));
        Assert.False(PlaceTool.OnRunBlock(w, 5, 20, _ => 0));
    }

    [Fact]
    public void PaintingForLongDoesNotFillTheEdge()
    {
        int Painted(float share)
        {
            var (t, _) = SharedPlaceTool.Tool();
            t.Brush.Radius = 15;
            t.Rate = 1;
            t.Density = 50;
            t.Spacing = 1;
            // The room a beech needs to grow would thin them all out, with or without the Mask.
            t.GrowRoom = false;
            t.Mask = () => _ => share;
            var all = new List<PlaceTool.Placement>();
            for (int i = 0; i < 150; i++)
            {
                all.AddRange(t.PaintStep(new Vector2(64, 64), 0.1f, all));
            }
            Assert.All(all, o => Assert.True(PlaceTool.SpotDraw((int)MathF.Round(o.G.Y) * 129 + (int)MathF.Round(o.G.X)) < share), throwIfEmpty: true);
            return all.Count;
        }
        Assert.True(Painted(0.1f) < Painted(1) * 0.4f);
    }

    [Fact]
    public void ErasingTakesTheShareOfTheSpotsItWouldPaint()
    {
        int beech = StableHash.Of("Beech1");
        var trees = Enumerable.Range(0, 400).Select(i => new WorldScene.Thing(i + 1, beech, new Vector3(20 + i % 20 - 32, 30, 20 + i / 20 - 32), Vector3.Zero, 1, false)).ToArray();
        var (t, s) = SharedPlaceTool.Tool(trees);
        t.Brush.Radius = 50;
        t.Mask = () => _ => 0.3f;
        var gone = t.EraseAt(new Vector2(30, 30));
        Assert.InRange(gone.Count, 80, 160);
        Assert.Equal(gone, t.EraseAt(new Vector2(30, 30)));
        Assert.All(gone, i => Assert.True(PlaceTool.SpotDraw((20 + i / 20) * s.Scene.W + 20 + i % 20) < 0.3f));
        t.Mask = () => null;
        Assert.Equal(400, t.EraseAt(new Vector2(30, 30)).Count);
    }

    [Fact]
    public void TheSpotsDrawsAreSpreadEvenly()
    {
        var draws = Enumerable.Range(0, 10000).Select(PlaceTool.SpotDraw).ToList();
        Assert.All(draws, d => Assert.InRange(d, 0, 0.9999999f));
        for (int k = 0; k < 10; k++)
        {
            Assert.InRange(draws.Count(d => d >= k / 10f && d < (k + 1) / 10f), 850, 1150);
        }
    }

    [Fact]
    public void APastesSiteIsDugTheMasksShareOfTheWay()
    {
        // A wall set 3 m into the ground, with no ground of its own.
        static float Dug(Func<int, float>? mask)
        {
            var s = TestScenes.Flat();
            var paste = new PasteTool { Clip = SingleObjectClip(new CopyData.Obj(StableHash.Of("woodwall"), "woodwall", 0, 0, -3, Vector3.Zero, 0, null), [new(-2, -2), new(2, -2), new(2, 2), new(-2, 2)]) };
            paste.Apply(s.Ground, new Vector2(60, 60), mask);
            return 30 - s.Ground.HeightOf(60 * s.Ground.W + 60);
        }
        float whole = Dug(null);
        Assert.True(whole > 2, $"{whole} m dug");
        Assert.Equal(whole, Dug(_ => 1));
        Assert.Equal(whole / 4, Dug(_ => 0.25f), 3);
        Assert.Equal(0, Dug(_ => 0));
    }
}
