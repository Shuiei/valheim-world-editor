using System.Numerics;
using TerrainEditor.Terrain;
using Xunit;

namespace WorldEditor.Tests;

/// <summary>
/// Painting a modifier's cleared ground into a zone's mask: the point takes the paint, the channels the paint sets, and a
/// paint the editor does not know is refused.
/// </summary>
public class TerrainModifiersPaintTests
{
    private const int N = 65;

    /// <summary>The offset of the point's vertex (zone 0, 0 at the origin) in the RGBA mask.</summary>
    private const int Centre = (32 * N + 32) * 4;

    [Fact]
    public void ANoPaintRadiusPaintsNothing()
    {
        float[] mask = new float[N * N * 4];

        TerrainModifiers.PaintCleared(0, 0, new float[N * N], mask, TerrainModifierSupport.Make(Vector3.Zero, paintCleared: true, paintRadius: 0));

        Assert.All(mask, v => Assert.Equal(0f, v), throwIfEmpty: true);
    }

    [Fact]
    public void DirtPaintsRedAndGreenAndBlueButKeepsTheVegetation()
    {
        float[] mask = [.. Enumerable.Repeat(1f, N * N * 4)];
        TerrainModifiers.Modifier m = TerrainModifierSupport.Make(Vector3.Zero, paintCleared: true, paintRadius: 1, paint: TerrainModifiers.Paint.Dirt);

        TerrainModifiers.PaintCleared(0, 0, new float[N * N], mask, m);

        Assert.Equal(1f, mask[Centre]);
        Assert.Equal(0f, mask[Centre + 1]);
        Assert.Equal(1f, mask[Centre + 3]);
    }

    [Fact]
    public void ClearVegetationBlendsAllFourChannelsToNothing()
    {
        float[] mask = [.. Enumerable.Repeat(1f, N * N * 4)];
        TerrainModifiers.Modifier m = TerrainModifierSupport.Make(Vector3.Zero, paintCleared: true, paintRadius: 1, paint: TerrainModifiers.Paint.ClearVegetation);

        TerrainModifiers.PaintCleared(0, 0, new float[N * N], mask, m);

        Assert.Equal(0f, mask[Centre]);
        Assert.Equal(0f, mask[Centre + 3]);
    }

    [Fact]
    public void ThePaintCentresOnTheVertexAtOrBeforeTheModifierAsTheGameDoes()
    {
        float[] mask = new float[N * N * 4];
        // 0.7 m east and 0.6 m north of vertex (32, 32): the game paints around (32, 32), not the nearest vertex (33, 33).
        TerrainModifiers.Modifier m = TerrainModifierSupport.Make(new Vector3(0.7f, 0, 0.6f), paintCleared: true, paintRadius: 0.5f, paint: TerrainModifiers.Paint.Dirt);

        TerrainModifiers.PaintCleared(0, 0, new float[N * N], mask, m);

        Assert.Equal(1f, mask[Centre]);
        Assert.Equal(0f, mask[(33 * N + 33) * 4]);
    }

    [Fact]
    public void AnUnknownPaintIsRefused()
    {
        float[] mask = new float[N * N * 4];
        TerrainModifiers.Modifier m = TerrainModifierSupport.Make(Vector3.Zero, paintCleared: true, paintRadius: 1, paint: (TerrainModifiers.Paint)99);

        Assert.Throws<InvalidDataException>(() => TerrainModifiers.PaintCleared(0, 0, new float[N * N], mask, m));
    }

    [Theory]
    [InlineData(TerrainModifiers.Paint.Cultivate, 0f, 1f, 0f)]
    [InlineData(TerrainModifiers.Paint.Paved, 0f, 0f, 1f)]
    [InlineData(TerrainModifiers.Paint.Reset, 0f, 0f, 0f)]
    [InlineData(TerrainModifiers.Paint.DeepSnow, 1f, 1f, 1f)]
    public void APaintSetsItsChannelsAndKeepsTheVegetation(TerrainModifiers.Paint paint, float r, float g, float b)
    {
        float[] mask = [.. Enumerable.Repeat(0.5f, N * N * 4)];

        TerrainModifiers.PaintCleared(0, 0, new float[N * N], mask, TerrainModifierSupport.Make(Vector3.Zero, paintCleared: true, paintRadius: 1, paint: paint));

        Assert.Equal([r, g, b, 0.5f], mask[Centre..(Centre + 4)]);
    }
}
