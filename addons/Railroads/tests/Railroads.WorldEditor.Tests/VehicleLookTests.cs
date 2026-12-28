using System.Numerics;
using Xunit;

namespace Railroads.WorldEditor.Tests;

/// <summary>
/// How the train workshop made a vehicle look: plain wood, dark wood or iron, a paint over it, or a mixed colour in the
/// paint's place, unpacked from its hue, strength and brightness.
/// </summary>
public class VehicleLookTests
{
    private static Vector4 Look(int wood = 0, int paint = 0, int mixed = 0)
    {
        var vehicle = new FakeObject("bf_wagon");
        vehicle.Ints[RailroadsMod.Keys.WoodLook] = wood;
        vehicle.Ints[RailroadsMod.Keys.Paint] = paint;
        vehicle.Ints[RailroadsMod.Keys.MixedPaint] = mixed;
        return VehicleLook.WoodOf(vehicle);
    }

    /// <summary>A mixed colour as the mod packs it.</summary>
    private static int Pack(int hue, int strength, int brightness) => 1 + hue + (360 * (strength + (101 * brightness)));

    [Fact]
    public void AVehicleIsPlainWoodUntilItIsMadeOtherwise()
    {
        Assert.Equal(PieceShapes.Wood, VehicleLook.WoodOf(new FakeObject("bf_wagon")));
        Assert.Equal(PieceShapes.Wood, Look());
        Assert.Equal(VehicleLook.DarkWood, Look(wood: 1));
        Assert.Equal(VehicleLook.IronPlates, Look(wood: 2));
    }

    [Fact]
    public void EachPaintIsAColourOfItsOwn()
    {
        var looks = Enumerable.Range(0, 7).Select(p => Look(paint: p)).ToList();

        Assert.Equal(7, looks.Distinct().Count());
        Assert.All(looks, c => Assert.Equal(1, c.W), throwIfEmpty: true);
        // Red: the red kept, the green and blue taken down.
        Assert.True(looks[1].X > looks[1].Y && looks[1].X > looks[1].Z);
    }

    [Theory]
    [InlineData(0, 100, 100, 1, 0, 0)]
    [InlineData(120, 100, 100, 0, 1, 0)]
    [InlineData(240, 100, 50, 0, 0, 0.5)]
    [InlineData(60, 50, 100, 1, 1, 0.5)]
    [InlineData(200, 0, 100, 1, 1, 1)]
    [InlineData(359, 100, 0, 0, 0, 0)]
    public void AMixedColourIsUnpacked(int hue, int strength, int brightness, float r, float g, float b)
    {
        var c = VehicleLook.Mixed(Pack(hue, strength, brightness));

        Assert.True(Vector4.Distance(new Vector4(r, g, b, 1), c) < 1e-4f, c.ToString());
    }

    [Fact]
    public void AMixedColourTakesThePaintsPlace()
    {
        int blue = Pack(240, 100, 100);

        Assert.Equal(Look(mixed: blue), Look(paint: 1, mixed: blue));
        Assert.True(Look(mixed: blue).Z > Look(mixed: blue).X);
        Assert.Equal(VehicleLook.Mixed(VehicleLook.MostMixed), VehicleLook.Mixed(int.MaxValue));
        Assert.Equal(VehicleLook.MostMixed, Pack(359, 100, 100));
    }
}
