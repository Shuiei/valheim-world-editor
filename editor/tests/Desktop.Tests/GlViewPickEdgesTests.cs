using System.Numerics;
using Avalonia;
using Avalonia.Headless.XUnit;
using TerrainEditor.Save;
using Xunit;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// The edges of picking in the 3D view: an object under the ground or reaching behind the camera, a model of several
/// parts, one hidden, past the area's edge, a model flattened to nothing, and a line that runs through the eye.
/// </summary>
public class GlViewPickEdgesTests
{
    /// <summary>An opaque material.</summary>
    private static readonly ModelStore.MaterialData Stone = new(Vector4.One, null, 0, false, new Vector4(1, 1, 0, 0));
    /// <summary>A tree's leaves: cut out and foliage.</summary>
    private static readonly ModelStore.MaterialData Leaves = new(Vector4.One, null, 0.5f, true, new Vector4(1, 1, 0, 0), Foliage: true);

    /// <summary>A bare view on a flat area at 30 m with one wall, its box as given in view space.</summary>
    private static BareGlView WithBox(Vector3 min, Vector3 max)
    {
        var b = new BareGlView(TestScenes.Flat(2, new WorldScene.Thing(1, StableHash.Of("wood_wall_half"), new Vector3(37, 30, 37), Vector3.Zero, 0, true)));
        b.V.SetBoxes([(0, min, max)]);
        return b;
    }

    /// <summary>A flat square at this height, 2 m wide: two triangles, 8 floats a vertex as the models' meshes.</summary>
    private static ModelStore.MeshData Quad(float y)
    {
        float[] v = [-1, y, -1, 0, 1, 0, 0, 0, 1, y, -1, 0, 1, 0, 1, 0, 1, y, 1, 0, 1, 0, 1, 1, -1, y, 1, 0, 1, 0, 0, 1];
        return new ModelStore.MeshData(v, [[0, 1, 2, 0, 2, 3]]);
    }

    [AvaloniaFact]
    public void AnObjectUnderTheGroundIsNeitherPickedNorSeen()
    {
        var b = WithBox(new Vector3(4, 10, -6), new Vector3(6, 14, -4));
        var over = b.At(5, 14, -5);
        Assert.Null(b.V.ObjectAt(over, BareGlView.ViewSize));
        Assert.Empty(b.V.SeenIn(new Rect(over.X - 20, over.Y - 20, 40, 40), BareGlView.ViewSize));
        // The same box over the ground is both.
        b.V.SetBoxes([(0, new Vector3(4, 30, -6), new Vector3(6, 34, -4))]);
        over = b.At(5, 34, -5);
        Assert.Equal(0, b.V.ObjectAt(over, BareGlView.ViewSize));
        Assert.Equal([0], b.V.SeenIn(new Rect(over.X - 20, over.Y - 20, 40, 40), BareGlView.ViewSize));
    }

    // The camera is at 100 m, looking down: a tower from the ground to 200 m has corners behind it.
    [AvaloniaFact]
    public void AnObjectReachingBehindTheCameraIsSeen()
    {
        var b = WithBox(new Vector3(20, 30, -1), new Vector3(22, 200, 1));
        Assert.Null(b.V.ScreenOf(new Vector3(20, 200, 1), BareGlView.ViewSize));
        Assert.Equal([0], b.V.SeenIn(new Rect(BareGlView.ViewSize), BareGlView.ViewSize));
    }

    // Several parts of a model in the ray's way: the nearest counts, whatever their order, for the solid ones and for
    // the leaves.
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheNearestPartOfAModelIsTheOneMet(bool leaves)
    {
        var s = TestScenes.Flat(2, new WorldScene.Thing(1, StableHash.Of("Parts_Test"), Vector3.Zero, Vector3.Zero, 0, true));
        var v = new GlView();
        v.Show(s.Scene, null);
        var material = leaves ? Leaves : Stone;
        v.SetModel(0, (Quad(1), material), (Quad(2), material), (Quad(0), material));
        var at = new Vector3(-s.Scene.Cx, 0, s.Scene.Cz);
        v.SetBoxes([(0, at + new Vector3(-1, 0, -1), at + new Vector3(1, 2, 1))]);
        var above = at + new Vector3(0.2f, 5, 0.3f);
        var down = new Vector3(0, -1, 0);
        var (hit, best) = v.NearestMeshHit(s.Scene, above, down, v.BoxesHitBy(above, down));
        Assert.Equal(0, hit);
        Assert.Equal(3f, best, 3);
    }

    [AvaloniaFact]
    public void AHiddenObjectWithItsModelIsNotPickedUntilShown()
    {
        var b = WithBox(new Vector3(4, 30, -6), new Vector3(6, 31, -4));
        b.V.SetModel(0, (Quad(1), Stone));
        Assert.True(b.V.IsPickable(0));
        b.V.Hide([0]);
        Assert.Equal(1, b.V.HiddenCount);
        Assert.False(b.V.IsPickable(0));
        Assert.Equal(1, b.V.ShowHidden());
        Assert.True(b.V.IsPickable(0));
    }

    [AvaloniaFact]
    public void PastTheAreasEdgeThereIsNoGroundAndNoCut()
    {
        var s = TestScenes.Flat(2).Scene;
        s.Cut = [.. Enumerable.Repeat(1f, s.W * s.H)];
        Assert.Equal(30, Picking.HeightAt(s, 0, 0), 3);
        Assert.True(Picking.CutAt(s, 0, 0));
        foreach (var (x, z) in new[] { (65f, 0f), (-65f, 0f), (0f, 65f), (0f, -65f) })
        {
            Assert.Equal(-1000, Picking.HeightAt(s, x, z));
            Assert.False(Picking.CutAt(s, x, z));
        }
    }

    [Fact]
    public void AModelFlattenedToNothingIsNotHit()
    {
        var quad = Quad(0);
        float[] corners = [-1, 0, -1, 1, 0, -1, 1, 0, 1, -1, 0, 1];
        Vector3 o = new(0.2f, 5, 0.3f), d = new(0, -1, 0);
        Assert.Equal(5f, Picking.HitMesh(o, d, corners, quad.Submeshes[0], quad.Bounds, Matrix4x4.Identity)!.Value, 3);
        Assert.Null(Picking.HitMesh(o, d, corners, quad.Submeshes[0], quad.Bounds, Matrix4x4.CreateScale(0)));
    }

    // A line running through the eye has no side facing it: the strip is widened flat, and a vertical one sideways, so
    // it still has a width. The eye is at 0, 100, 1.
    [AvaloniaTheory]
    [InlineData(0, 100, 5, 0, 100, 9)]
    [InlineData(0, 110, 1, 0, 120, 1)]
    public void ALineThroughTheEyeStillHasAWidth(float ax, float ay, float az, float bx, float by, float bz)
    {
        var b = new BareGlView(TestScenes.Flat(2));
        float[] strip = b.V.Thicken([ax, ay, az, bx, by, bz], 1f);
        Assert.Equal(18, strip.Length);
        // The first two points are the line's start, moved to each side along x.
        Assert.Equal((ay, az), (strip[1], strip[2]));
        Assert.Equal((ay, az), (strip[4], strip[5]));
        Assert.True(MathF.Abs(strip[0] - strip[3]) > 0.001f);
        Assert.Equal(ax, (strip[0] + strip[3]) / 2, 4);
    }
}
