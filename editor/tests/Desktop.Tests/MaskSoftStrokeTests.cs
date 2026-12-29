using Xunit;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// Brush strokes under a Mask with a soft edge: each point goes its share of the way the stroke would take it, however
/// long the brush is held, and ground past the limit stays as it was.
/// </summary>
public class MaskSoftStrokeTests
{
    /// <summary>The middle row of the area, where the strokes are.</summary>
    private const int Row = 64;

    /// <summary>An area of 2 × 2 zones climbing east by 0.1 m a metre from 30 m, the Mask up to 38 m with a soft edge of 4 m.</summary>
    /// <remarks>So the edge runs from x = 40 (34 m, in full) to x = 80 (38 m, nothing), its half at x = 60.</remarks>
    private static EditSession Ramp()
    {
        var s = TestScenes.Flat(2);
        for (int p = 0; p < s.Ground.Base.Length; p++)
        {
            s.Ground.Base[p] = 30 + p % s.Ground.W * 0.1f;
            s.Ground.BaseMask[p * 4 + 3] = 0.5f;
        }
        s.Mask.On = true;
        s.Mask.HeightMax = 38;
        s.Mask.HeightSoft = 4;
        s.Brush.Radius = 60;
        s.Brush.Strength = 1;
        s.Brush.Falloff = Falloff.Flat;
        s.Brush.TargetFromClick = false;
        return s;
    }

    /// <summary>Holds the brush in the middle of the edge for some frames of 0.1 s.</summary>
    private static void Hold(EditSession s, BrushTool tool, int frames)
    {
        s.BeginStroke(tool, 60, Row);
        for (int i = 0; i < frames; i++)
        {
            s.StrokeStep(60, Row, 0.1f);
        }
        s.EndStroke();
    }

    /// <summary>The ground's height on the row, as it is.</summary>
    private static float At(EditSession s, int x) => s.Ground.HeightOf(Row * s.Ground.W + x);

    /// <summary>The ground's height on the row, as it was generated.</summary>
    private static float Was(int x) => 30 + x * 0.1f;

    [Theory]
    [InlineData(20)]
    [InlineData(400)]
    public void FlattenKeepsItsFadeHoweverLongItIsHeld(int frames)
    {
        var s = Ramp();
        s.Brush.Target = 32;
        Hold(s, BrushTool.Flatten, frames);
        Assert.Equal(32, At(s, 40), 2);
        // Half way into the edge: half way to the target.
        Assert.Equal((Was(60) + 32) / 2, At(s, 60), 2);
        for (int x = 80; x < 100; x++)
        {
            Assert.Equal(Was(x), At(s, x));
        }
        // No step anywhere: a hard edge would leave one of 6 m at x = 80.
        for (int x = 40; x < 100; x++)
        {
            Assert.InRange(At(s, x + 1) - At(s, x), -0.01f, 0.4f);
        }
    }

    [Fact]
    public void RaiseStoppedByTheGamesLimitKeepsItsFade()
    {
        var s = Ramp();
        Hold(s, BrushTool.Raise, 400);
        Assert.Equal(Was(40) + 8, At(s, 40), 2);
        Assert.Equal(Was(60) + 4, At(s, 60), 2);
        Assert.Equal(Was(80), At(s, 80));
        s.Undo();
        Assert.Equal(Was(40), At(s, 40), 3);
        Assert.Equal(Was(60), At(s, 60), 3);
    }

    [Fact]
    public void PastTheLimitTheFadeIsOfTheWholeRise()
    {
        var s = Ramp();
        s.Ground.NoLimit = true;
        Hold(s, BrushTool.Raise, 40);
        // 6 m a second for 4 s.
        Assert.Equal(Was(40) + 24, At(s, 40), 1);
        Assert.Equal(Was(60) + 12, At(s, 60), 1);
        Assert.Equal(Was(80), At(s, 80));
    }

    [Fact]
    public void PaintKeepsItsFadeHoweverLongItIsHeld()
    {
        var s = Ramp();
        Hold(s, BrushTool.PaintPaved, 400);
        float Paved(int x) => s.Ground.MaskOf(Row * s.Ground.W + x, 2);
        Assert.Equal(1, Paved(40), 2);
        Assert.Equal(0.5f, Paved(60), 2);
        Assert.InRange(Paved(75), 0.01f, 0.2f);
        Assert.Equal(0, s.Ground.PMod[Row * s.Ground.W + 80]);
        // The heights are no part of it, and the grass under the paint is kept.
        Assert.Equal(0, s.Ground.Mod[Row * s.Ground.W + 60]);
        Assert.Equal(0.5f, s.Ground.MaskOf(Row * s.Ground.W + 60, 3), 3);
    }

    [Fact]
    public void RestoreGoesItsShareOfTheWayBack()
    {
        var s = Ramp();
        for (int x = 1; x < 128; x++)
        {
            int p = Row * s.Ground.W + x;
            // Dug by 2 m, so the Mask still finds these heights below its limit.
            s.Ground.SetHeight(p, Was(x) - 2);
            s.Ground.StartPaint(p);
            s.Ground.Paint[p * 4] = 1;
        }
        s.Mask.HeightMax = 36;
        Hold(s, BrushTool.Restore, 100);
        int full = Row * s.Ground.W + 30, half = Row * s.Ground.W + 60;
        Assert.Equal((0, 0), (s.Ground.Mod[full], s.Ground.PMod[full]));
        Assert.Equal(Was(30), At(s, 30), 3);
        Assert.Equal(Was(60) - 1, At(s, 60), 2);
        Assert.Equal(0.5f, s.Ground.MaskOf(half, 0), 2);
        Assert.Equal(Was(90) - 2, At(s, 90), 3);
        Assert.Equal(1, s.Ground.MaskOf(Row * s.Ground.W + 90, 0));
    }

    [Theory]
    [InlineData(BrushTool.Smooth, false)]
    [InlineData(BrushTool.Natural, false)]
    [InlineData(BrushTool.Erode, false)]
    [InlineData(BrushTool.Erode, true)]
    public void ToolsThatReadTheGroundRoundAPointFadeToo(BrushTool tool, bool water)
    {
        // The stroke with the edge is the way from the ground before to the same stroke without the edge's share.
        EditSession Rough(float soft)
        {
            var s = Ramp();
            for (int p = 0; p < s.Ground.Base.Length; p++)
            {
                s.Ground.Base[p] += (p % 3 + p / s.Ground.W % 4) * 0.5f - 1;
            }
            // Not a height any point has: at the limit itself a hard edge passes and a soft one does not.
            s.Mask.HeightMax = 38.03f;
            s.Mask.HeightSoft = soft;
            s.Brush.ErodeWater = water;
            s.Brush.Random = new Random(3);
            s.Brush.Noise = new Noise(3);
            return s;
        }
        var before = Rough(4);
        var share = before.MaskNow()!;
        var faded = Rough(4);
        Hold(faded, tool, 10);
        var hard = Rough(0);
        Hold(hard, tool, 10);
        int partial = 0;
        for (int p = 0; p < before.Ground.Base.Length; p++)
        {
            float was = before.Ground.HeightOf(p), w = share(p);
            Assert.Equal(was + (hard.Ground.HeightOf(p) - was) * w, faded.Ground.HeightOf(p), 3);
            partial += w is > 0 and < 1 && MathF.Abs(faded.Ground.HeightOf(p) - was) > 0.01f ? 1 : 0;
        }
        Assert.True(partial > 50, $"{partial} points in the edge moved");
    }

    [Fact]
    public void AStrokeHasAGroundOfItsOwnOnlyWithASoftEdge()
    {
        var s = Ramp();
        var copy = s.Ground.Copy();
        copy.SetHeight(500, 33);
        Assert.Equal(0, s.Ground.Mod[500]);
        Assert.Equal(33, copy.HeightOf(500), 3);
        Assert.Equal(s.Ground.HeightOf(501), copy.HeightOf(501));
        // A frame off the ground changes nothing.
        var stroke = new Stroke { Tool = BrushTool.Raise, Start = s.Ground.Snapshot(), Full = copy };
        s.Brush.Radius = 4;
        Assert.Null(Sculpt.Apply(s.Ground, s.Brush, stroke, -500, -500, 0.1f, s.MaskNow()));
        Assert.Empty(stroke.Touched);
    }

    [Fact]
    public void AStrokeOutsideTheMaskSaysSo()
    {
        var s = Ramp();
        s.Brush.Radius = 5;
        s.BeginStroke(BrushTool.Raise, 110, Row);
        Assert.False(s.StrokeStep(110, Row, 0.1f));
        Assert.StartsWith("Nothing changed: the Mask", s.EndStroke().Shown);
    }

    [Fact]
    public void OneShotToolsFadeByTheMask()
    {
        var s = Ramp();
        s.Shape(60, Row, Formula.Compile("2", []), 40, 0, "x");
        Assert.Equal(Was(30) + 2, At(s, 30), 3);
        Assert.Equal(Was(60) + 1, At(s, 60), 2);
        Assert.Equal(Was(80), At(s, 80));

        s = Ramp();
        var path = new PathTool { Act = PathTool.Action.Raise, Amount = 2, Width = 4, Soft = 0 };
        path.Points.Add(new(20, Row));
        path.Points.Add(new(100, Row));
        s.EditGround("p", g => { var (t, r, _) = path.Apply(g, s.Brush, 30, s.MaskNow()); return (t, r); });
        Assert.Equal(Was(30) + 2, At(s, 30), 3);
        Assert.Equal(Was(60) + 1, At(s, 60), 2);
        Assert.Equal(Was(80), At(s, 80));

        s = Ramp();
        var area = new AreaTool { Soft = 0 };
        area.Points.Add(new(20, 40));
        area.Points.Add(new(100, 90));
        s.EditGround("a", g => { var (t, r, _) = area.Apply(g, s.Brush, AreaTool.GroundAction.Raise, 0, 2, new float[4], s.MaskNow()); return (t, r); });
        Assert.Equal(Was(30) + 2, At(s, 30), 3);
        Assert.Equal(Was(60) + 1, At(s, 60), 2);
        Assert.Equal(Was(80), At(s, 80));
    }
}
