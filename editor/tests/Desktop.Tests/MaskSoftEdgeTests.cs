using Xunit;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// The Mask's soft edges: how much of a height and a slope pass near their limits, that nothing past a limit ever does,
/// and that without a soft edge every tool leaves the ground as it did, to the last bit.
/// </summary>
public class MaskSoftEdgeTests
{
    /// <summary>The ground's width and height in grid points.</summary>
    private const int N = 65;

    /// <summary>A height's share under these limits.</summary>
    private static float Height(float value, float? min, float? max, float soft) =>
        MaskJudge.Share(value, min, max, soft, float.NegativeInfinity, float.PositiveInfinity);

    /// <summary>A slope's share under these limits.</summary>
    private static float Slope(float value, float? min, float? max, float soft) => MaskJudge.Share(value, min, max, soft, 0, 90);

    /// <summary>One zone rising 0.25 m a metre from 30 m in the west, with waves across it, edited and painted in places.</summary>
    private static Ground Hills()
    {
        var g = new Ground(N, N, 0, 0, 1);
        for (int p = 0; p < N * N; p++)
        {
            int x = p % N, z = p / N;
            g.Base[p] = 30 + x * 0.25f + 2 * MathF.Sin(x * 0.4f) * MathF.Cos(z * 0.3f);
            g.BaseMask[p * 4 + 3] = 0.5f;
            if (z % 7 == 0)
            {
                g.SetHeight(p, g.Base[p] + 1.3f);
            }
            if (x % 5 == 0)
            {
                g.PMod[p] = 1;
                g.Paint[p * 4] = 0.7f;
            }
        }
        return g;
    }

    [Theory]
    [InlineData(20, 0)]
    [InlineData(30, 0)]
    [InlineData(31, 0.5f)]
    [InlineData(32, 1)]
    [InlineData(45, 1)]
    [InlineData(48, 1)]
    [InlineData(49, 0.5f)]
    [InlineData(50, 0)]
    [InlineData(60, 0)]
    public void TheEdgeFadesInsideBothHeightLimits(float height, float share) => Assert.Equal(share, Height(height, 30, 50, 2), 5);

    [Fact]
    public void OneLimitFadesOnItsOwnSideOnly()
    {
        Assert.Equal(0.5f, Height(31, 30, null, 2), 5);
        Assert.Equal(1, Height(5000, 30, null, 2));
        Assert.Equal(0.5f, Height(49, null, 50, 2), 5);
        Assert.Equal(1, Height(-5000, null, 50, 2));
    }

    [Fact]
    public void ARangeTooSmallForItsEdgesStillPassesInFullInItsMiddle()
    {
        Assert.Equal(1, Height(30, 28, 32, 10));
        Assert.Equal(0.5f, Height(29, 28, 32, 10), 5);
        // A range of one height: that height.
        Assert.Equal(1, Height(30, 30, 30, 10));
        Assert.Equal(0, Height(30.1f, 30, 30, 10));
        // Turned round: nothing.
        Assert.Equal(0, Height(30, 40, 20, 10));
    }

    [Fact]
    public void FlatGroundPassesInFullUnderALargestSlope()
    {
        Assert.Equal(1, Slope(0, null, 15, 5));
        Assert.Equal(0.5f, Slope(12.5f, null, 15, 5), 5);
        Assert.Equal(0, Slope(15, null, 15, 5));
        // An edge wider than the slopes there are, a smallest slope of 0 and a largest of 90 (no slope is past them).
        Assert.Equal(1, Slope(0, null, 15, 40));
        Assert.Equal(1, Slope(0, 0, 15, 5));
        Assert.Equal(1, Slope(0, 0, 90, 5));
        Assert.Equal(1, Slope(89, 30, 90, 5));
        Assert.Equal(1, Slope(0, null, 0, 5));
        Assert.Equal(0, Slope(1, null, 0, 5));
    }

    [Fact]
    public void HeightAndSlopeEdgesMultiplyAndPaintStaysYesOrNo()
    {
        // A ramp of 45° west to east: 30 m at x = 0, a metre more each metre.
        var g = new Ground(N, N, 0, 0, 1);
        for (int p = 0; p < N * N; p++)
        {
            g.Base[p] = 30 + p % N;
        }
        int at = 10 * N + 5;
        var mask = new Mask { On = true, HeightMin = 30, HeightSoft = 10, SlopeMax = 50, SlopeSoft = 10 };
        // 35 m is half way into the height's edge, 45° half way into the slope's.
        Assert.Equal(0.25f, mask.For(g, new int[N * N])!(at), 3);
        mask.Paint = Mask.PaintRule.Painted;
        Assert.Equal(0, mask.For(g, new int[N * N])!(at));
        g.PMod[at] = 1;
        g.Paint[at * 4] = 1;
        Assert.Equal(0.25f, mask.For(g, new int[N * N])!(at), 3);
        mask.Biomes.Add(8);
        Assert.Equal(0, mask.For(g, new int[N * N])!(at));
    }

    [Fact]
    public void AMaskFadesOnlyWithALimitToFadeAt()
    {
        Assert.False(new Mask().Fades);
        Assert.False(new Mask { HeightSoft = 2, SlopeSoft = 5 }.Fades);
        Assert.False(new Mask { HeightMin = 30, SlopeMax = 20 }.Fades);
        Assert.False(new Mask { HeightMin = 30, SlopeSoft = 5 }.Fades);
        Assert.True(new Mask { HeightMin = 30, HeightSoft = 2 }.Fades);
        Assert.True(new Mask { HeightMax = 30, HeightSoft = 2 }.Fades);
        Assert.True(new Mask { SlopeMin = 30, SlopeSoft = 2 }.Fades);
        Assert.True(new Mask { SlopeMax = 30, SlopeSoft = 2 }.Fades);
    }

    [Fact]
    public void WithoutASoftEdgeAPointPassesOrNotAsBefore()
    {
        var g = Hills();
        var mask = new Mask { On = true, HeightMin = 33, HeightMax = 41, SlopeMin = 4, SlopeMax = 30 };
        var judge = new MaskJudge(mask, g, new int[N * N]);
        var share = mask.For(g, new int[N * N])!;
        int passed = 0;
        for (int p = 0; p < N * N; p++)
        {
            float h = g.HeightOf(p), s = judge.Slope(p);
            bool pass = h >= 33 && h <= 41 && s >= 4 && s <= 30;
            passed += pass ? 1 : 0;
            Assert.Equal(BitConverter.SingleToInt32Bits(pass ? 1 : 0), BitConverter.SingleToInt32Bits(share(p)));
        }
        Assert.InRange(passed, 100, N * N - 100);
    }

    // The yes or no the Mask gave before it had soft edges, written out here, against the Mask with its edges at 0.
    [Theory]
    [InlineData(BrushTool.Raise)]
    [InlineData(BrushTool.Lower)]
    [InlineData(BrushTool.Flatten)]
    [InlineData(BrushTool.Smooth)]
    [InlineData(BrushTool.Natural)]
    [InlineData(BrushTool.Restore)]
    [InlineData(BrushTool.Erode)]
    [InlineData(BrushTool.PaintPaved)]
    [InlineData(BrushTool.PaintClear)]
    public void WithoutASoftEdgeAStrokeIsTheSameToTheLastBit(BrushTool tool)
    {
        var mask = new Mask { On = true, HeightMin = 33, HeightMax = 41, SlopeMin = 4, SlopeMax = 30 };
        var asked = Hills();
        var judge = new MaskJudge(mask, asked, new int[N * N]);
        float[] heights = Enumerable.Range(0, N * N).Select(asked.HeightOf).ToArray();
        Ground before = Run(tool, p => heights[p] >= 33 && heights[p] <= 41 && judge.Slope(p) >= 4 && judge.Slope(p) <= 30 ? 1 : 0);
        Ground now = Run(tool, mask.For(asked, new int[N * N], frozen: true)!);
        Ground.State a = before.Snapshot(), b = now.Snapshot();
        Assert.Equal(Bits(a.Level), Bits(b.Level));
        Assert.Equal(Bits(a.Smooth), Bits(b.Smooth));
        Assert.Equal(Bits(a.Lift), Bits(b.Lift));
        Assert.Equal(Bits(a.Paint), Bits(b.Paint));
        Assert.Equal(a.Mod, b.Mod);
        Assert.Equal(a.PMod, b.PMod);
        Ground.State start = Hills().Snapshot();
        Assert.False(Bits(start.Level).SequenceEqual(Bits(b.Level)) && Bits(start.Paint).SequenceEqual(Bits(b.Paint)) && start.PMod.SequenceEqual(b.PMod));
    }

    /// <summary>The hills after a stroke of a tool across their middle under a mask.</summary>
    private static Ground Run(BrushTool tool, Func<int, float> mask)
    {
        var g = Hills();
        var brush = new Brush { Radius = 12, Strength = 0.7f, Target = 36, Random = new Random(5), Noise = new Noise(7) };
        var s = new Stroke { Tool = tool, Start = g.Snapshot() };
        for (int i = 0; i < 20; i++)
        {
            Sculpt.Apply(g, brush, s, 20 + i, 32, 0.05f, mask);
        }
        return g;
    }

    /// <summary>The numbers' bits, so that two grounds are compared exactly.</summary>
    private static int[] Bits(float[] values) => [.. values.Select(BitConverter.SingleToInt32Bits)];
}
