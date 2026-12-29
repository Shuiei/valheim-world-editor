using System.Numerics;
using TerrainEditor.Save;
using Xunit;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// The Paste tool on made-up copies: the ground and paint a copy carries and leaves out, with and without the Mask;
/// where objects that follow the ground are shown; copies laid along, across and stacked; and no copy at all.
/// </summary>
public class PasteToolEdgesTests
{
    private static readonly int Beech = StableHash.Of("Beech1");
    private const int Middle = 32 * 65 + 32;

    /// <summary>An object of a copy, this far from its middle and this high.</summary>
    private static CopyData.Obj Tree(float dx, float dy, bool follow) => new(Beech, "Beech1", dx, 0, dy, Vector3.Zero, 1, null, follow);

    /// <summary>
    /// A copy of 3 × 3 m with ground 2 m over its middle, all of it but its first corner; its middle point painted, the
    /// last channel (a blueprint's vegetation) left as it is.
    /// </summary>
    private static CopyData Clip(params CopyData.Obj[] objects)
    {
        float[] paint = [.. Enumerable.Repeat(-1f, 9 * 4)];
        (paint[16], paint[17], paint[18]) = (0, 1, 0.5f);
        return new CopyData
        {
            W = 3,
            H = 3,
            Rel = [.. Enumerable.Repeat(2f, 9)],
            Wt = [0, 1, 1, 1, 1, 1, 1, 1, 1],
            Pnt = paint,
            Objects = [.. objects],
            Poly = [new(-1, -1), new(1, -1), new(1, 1), new(-1, 1)],
        };
    }

    /// <summary>One zone of flat ground at 30 m, with a little vegetation in its middle.</summary>
    private static Ground Flat()
    {
        var g = new Ground(65, 65, 0, 0, 1);
        Array.Fill(g.Base, 30f);
        g.BaseMask[Middle * 4 + 3] = 0.25f;
        return g;
    }

    [Fact]
    public void TheGroundAndPaintGoWhereTheCopyHasThem()
    {
        var g = Flat();
        var paste = new PasteTool { Clip = Clip() };
        var (touched, _, add) = paste.Apply(g, new Vector2(32, 32));
        Assert.Empty(add);
        // Not the corner of no weight.
        Assert.Equal(8, touched.Count);
        Assert.Equal(30, g.HeightOf(31 * 65 + 31), 3);
        Assert.Equal(32, g.HeightOf(33 * 65 + 33), 3);
        Assert.Equal(32, g.HeightOf(Middle), 3);
        Assert.Equal([0f, 1, 0.5f, 0.25f], g.Paint.AsSpan(Middle * 4, 4).ToArray());
        Assert.Equal((1, 0), (g.PMod[Middle], g.PMod[Middle + 1]));

        // The Mask: half as much, and nothing in the middle.
        g = Flat();
        (touched, _, _) = paste.Apply(g, new Vector2(32, 32), p => p == Middle ? 0 : 0.5f);
        Assert.Equal(7, touched.Count);
        Assert.Equal(30, g.HeightOf(Middle), 3);
        Assert.Equal(31, g.HeightOf(Middle + 1), 3);
        Assert.Equal(0, g.PMod[Middle]);
    }

    [Fact]
    public void ObjectsAreShownOnTheGroundAsThePasteLeavesIt()
    {
        // One following the ground in the copy, one far beside its ground, and one that keeps its height.
        var paste = new PasteTool { Clip = Clip(Tree(0, 0, true), Tree(10, 0, true), Tree(0, 1, false)) };
        float[] Heights() => [.. paste.Preview(new Vector2(32, 32), _ => 30).Objects.Select(o => MathF.Round(o.Y, 3))];
        Assert.Equal([32f, 30, 31], Heights());
        paste.MaskAt = (_, _) => 0.5f;
        Assert.Equal([31f, 30, 31], Heights());
        paste.Ground = false;
        Assert.Equal([30f, 30, 31], Heights());

        var ghosts = paste.Ghosts(new Vector2(32, 32), _ => 30, -32, -32);
        Assert.Equal([new Vector3(0, 30, 0), new Vector3(10, 30, 0), new Vector3(0, 31, 0)], ghosts.Select(o => o.Position));
        paste.Objects = false;
        Assert.Empty(paste.Ghosts(new Vector2(32, 32), _ => 30, -32, -32));
    }

    [Fact]
    public void WithNoCopyThereIsNothingToShowOrToFit()
    {
        var paste = new PasteTool();
        var (objects, outlines) = paste.Preview(new Vector2(32, 32), _ => 30);
        Assert.Empty(objects);
        Assert.Empty(outlines);
        Assert.Empty(paste.Ghosts(new Vector2(32, 32), _ => 30, 0, 0));
        Assert.False(paste.Fits(new Vector2(32, 32), 65, 65));

        paste.Clip = Clip(Tree(0, 0, true));
        Assert.Equal([new Vector2(31, 31), new Vector2(33, 31), new Vector2(33, 33), new Vector2(31, 33)], Assert.Single(paste.Preview(new Vector2(32, 32), _ => 30).Outlines));
        Assert.Single(paste.Ghosts(new Vector2(32, 32), _ => 30, 0, 0));
        Assert.True(paste.Fits(new Vector2(32, 32), 65, 65));
        Assert.False(paste.Fits(new Vector2(1, 32), 65, 65));
    }

    [Fact]
    public void CopiesGoAlongAcrossAndUpByTheCopysSizeAndTheGap()
    {
        var at = new Vector2(32, 32);
        // 2 m wide and deep, a metre apart.
        var paste = new PasteTool { Clip = Clip(Tree(0, 0, true), Tree(0, 3, true)), Gap = 1, Direction = PasteTool.Along.Width };
        Assert.Equal((new Vector2(35, 32), 0f), paste.CopyAt(at, 1));
        paste.Direction = PasteTool.Along.Depth;
        Assert.Equal((new Vector2(32, 35), 0f), paste.CopyAt(at, 1));
        // Upwards: past the highest object, or 2 m for bare ground.
        paste.Direction = PasteTool.Along.Up;
        Assert.Equal((at, 5f), paste.CopyAt(at, 1));
        paste.Clip = Clip();
        Assert.Equal((at, 3f), paste.CopyAt(at, 1));
    }

    [Fact]
    public void OnlyTheLowestOfStackedCopiesShapesTheGround()
    {
        var at = new Vector2(32, 32);
        var g = Flat();
        var paste = new PasteTool { Clip = Clip(Tree(0, 0, false)), ClearSite = false, Copies = 2, Gap = 1, Direction = PasteTool.Along.Up };
        var (touched, _, add) = paste.Apply(g, at);
        Assert.Equal(8, touched.Count);
        Assert.Equal(32, g.HeightOf(Middle), 3);
        Assert.Equal([30f, 32], add.Select(a => a.Item1.Position.Y));

        // Side by side, each shapes its own; without its ground, none does.
        g = Flat();
        paste.Direction = PasteTool.Along.Width;
        (touched, _, add) = paste.Apply(g, at);
        Assert.Equal(16, touched.Count);
        Assert.Equal((32f, 32f), (MathF.Round(g.HeightOf(Middle), 3), MathF.Round(g.HeightOf(Middle + 3), 3)));
        Assert.Equal([0f, 3], add.Select(a => a.Item1.Position.X));
        g = Flat();
        paste.Ground = false;
        (touched, _, add) = paste.Apply(g, at);
        Assert.Empty(touched);
        Assert.Equal(30, g.HeightOf(Middle), 3);
        Assert.Equal(2, add.Count);
    }
}
