using System.Numerics;
using Xunit;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// The edges of the ground's arithmetic: picking past the area's edge and through a mesh flattened to nothing, slopes on
/// ground one point wide, brushes with and without the Mask, and a path's points clicked past the ground.
/// </summary>
public class GroundMathEdgesTests
{
    private const int N = 65, Middle = 32 * N + 32;

    /// <summary>One zone of ground at 30 m with an 8 m cone in its middle, or flat.</summary>
    private static Ground Zone(bool cone = false)
    {
        var g = new Ground(N, N, 0, 0, 1);
        for (int p = 0; p < N * N; p++)
        {
            float d = Vector2.Distance(new Vector2(p % N, p / N), new Vector2(32, 32));
            g.Base[p] = 30 + (cone ? MathF.Max(0, 8 - d) : 0);
        }
        return g;
    }

    /// <summary>One frame of this brush's tool on the middle of the ground.</summary>
    private static Stroke Frame(Ground g, Brush b, BrushTool tool, Func<int, float>? mask = null, float? target = null)
    {
        var s = new Stroke { Tool = tool, Start = g.Snapshot(), Target = target };
        Sculpt.Apply(g, b, s, 32, 32, 0.1f, mask);
        return s;
    }

    [Fact]
    public void PastTheAreasEdgeThereIsNoGroundAndNoHole()
    {
        var s = TestScenes.FlatScene();
        // No holes known yet, then one in the middle (view space: the area's middle is 0, 0).
        Assert.False(Picking.CutAt(s, 0, 0));
        s.Cut = new float[s.W * s.H];
        s.Cut[Middle] = 1;
        Assert.True(Picking.CutAt(s, 0, 0));
        Assert.False(Picking.CutAt(s, 5, 5));
        Assert.False(Picking.CutAt(s, 40, 0));
        Assert.Equal(35, Picking.HeightAt(s, 0, 0));
        Assert.Equal(-1000, Picking.HeightAt(s, 40, 0));
    }

    [Fact]
    public void ARayMeetsAMeshUnlessItIsFlattenedToNothing()
    {
        float[] triangle = [-1, 0, -1, 1, 0, -1, 0, 0, 1];
        uint[] corners = [0, 1, 2];
        var box = (new Vector3(-1, 0, -1), new Vector3(1, 0, 1));
        var above = new Vector3(0, 5, 0);
        Assert.Equal(5, Picking.HitMesh(above, -Vector3.UnitY, triangle, corners, box, Matrix4x4.Identity)!.Value, 3);
        Assert.Null(Picking.HitMesh(above, -Vector3.UnitY, triangle, corners, box, Matrix4x4.CreateScale(0)));
    }

    [Fact]
    public void SlopesNeedANeighbourEachWay()
    {
        var mask = new Mask { On = true, SlopeMin = 10 };
        Assert.Equal(0, new MaskJudge(mask, new Ground(1, 1, 0, 0, 1), new int[1]).Slope(0));
        var g = new Ground(3, 3, 0, 0, 1);
        for (int p = 0; p < 9; p++)
        {
            g.Base[p] = p % 3;
        }
        // A metre up a metre across: 45°.
        Assert.Equal(45, new MaskJudge(mask, g, new int[9]).Slope(4), 3);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ErosionWearsTheConeWhereTheMaskAllowsIt(bool water)
    {
        var brush = new Brush { Radius = 8, Strength = 1, ErodeWater = water, Random = new Random(1) };
        var g = Zone(cone: true);
        Assert.NotEmpty(Frame(g, brush, BrushTool.Erode).Touched);
        Assert.Contains(Enumerable.Range(0, N * N), p => g.HeightOf(p) < g.Base[p] - 0.001f);
        g = Zone(cone: true);
        Frame(g, brush, BrushTool.Erode, mask: _ => 0);
        Assert.All(Enumerable.Range(0, N * N), p => Assert.Equal(g.Base[p], g.HeightOf(p), 3));
    }

    [Fact]
    public void FlattenGoesToTheClicksHeightOrTheBrushs()
    {
        var brush = new Brush { Radius = 6, Strength = 1, Target = 34 };
        var g = Zone();
        Frame(g, brush, BrushTool.Flatten);
        Assert.InRange(g.HeightOf(Middle), 30.5f, 34);
        g = Zone();
        Frame(g, brush, BrushTool.Flatten, target: 26);
        Assert.InRange(g.HeightOf(Middle), 26, 29.5f);
    }

    [Fact]
    public void AStampIsPressedInOnceWhereItsPictureAndTheMaskSaySo()
    {
        float[] full = new float[Stamps.BuiltIn[0].Data.Length];
        Array.Fill(full, 1f);
        var brush = new Brush { Shape = BrushShape.Stamp, StampData = full, Radius = 5 };
        var g = Zone();
        var (touched, _, clamped) = Sculpt.StampOnce(g, brush, 32, 32, 2, null);
        Assert.Contains(Middle, touched);
        Assert.False(clamped);
        Assert.Equal(32, g.HeightOf(Middle), 3);
        g = Zone();
        (touched, _, _) = Sculpt.StampOnce(g, brush, 32, 32, 2, p => p == Middle ? 0 : 0.5f);
        Assert.DoesNotContain(Middle, touched);
        Assert.Equal((30f, 31f), (MathF.Round(g.HeightOf(Middle), 3), MathF.Round(g.HeightOf(Middle + 1), 3)));
        // No picture: nothing pressed in.
        brush.StampData = null;
        Assert.Empty(Sculpt.StampOnce(g, brush, 32, 32, 2, null).Touched);
    }

    [Fact]
    public void OnlyTheRingHasAnInnerEdge()
    {
        var brush = new Brush { Radius = 10 };
        Assert.Null(brush.InnerOutline(8));
        brush.Shape = BrushShape.Ring;
        var inner = brush.InnerOutline(8)!;
        Assert.Equal(8, inner.Count);
        Assert.All(inner, p => Assert.Equal(4, MathF.Sqrt(p.X * p.X + p.Z * p.Z), 3));
    }

    [Fact]
    public void APathGetsNoPointFromAClickPastTheGround()
    {
        var path = new PathTool();
        void Click(Vector2? hit) => path.Down(hit, new Avalonia.Point(100, 100), _ => null, ctrl: false, alt: false, _ => 30);
        Click(null);
        Assert.Empty(path.Points);
        Assert.False(path.Drawing);
        Click(new Vector2(10, 12));
        Assert.Equal([new Vector2(10, 12)], path.Points);
        Assert.True(path.Drawing);
    }
}
