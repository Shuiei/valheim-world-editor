using System.Numerics;
using Xunit;

namespace Railroads.WorldEditor.Tests;

/// <summary>
/// How the train workshop made a vehicle look: plain wood, dark wood or iron, a paint over it, or a mixed colour in the
/// paint's place, unpacked from its hue, strength and brightness.
/// </summary>
public class VehicleLookTests
{
    /// <summary>The mod's picture of iron plates.</summary>
    private static readonly byte[] Plates = [1];

    private static Finish Look(int wood = 0, int paint = 0, int mixed = 0, byte[]? plates = null)
    {
        var vehicle = new FakeObject("bf_wagon");
        vehicle.Ints[RailroadsMod.Keys.WoodLook] = wood;
        vehicle.Ints[RailroadsMod.Keys.Paint] = paint;
        vehicle.Ints[RailroadsMod.Keys.MixedPaint] = mixed;
        return VehicleLook.WoodOf(vehicle, () => plates);
    }

    /// <summary>A mixed colour as the mod packs it.</summary>
    private static int Pack(int hue, int strength, int brightness) => 1 + hue + (360 * (strength + (101 * brightness)));

    [Fact]
    public void AVehicleIsPlainWoodUntilItIsMadeOtherwise()
    {
        Assert.Equal(Finish.Wood, VehicleLook.WoodOf(new FakeObject("bf_wagon"), () => throw new InvalidOperationException("no plates on wood")));
        Assert.Equal(Finish.Wood, Look());
        // Dark wood keeps the wood's grain, darker.
        Assert.Equal(Finish.Wood with { Tint = VehicleLook.DarkTint, Plain = VehicleLook.DarkWood }, Look(wood: 1));
        Assert.Equal(new Finish(Finish.Wood.Material, VehicleLook.PlatesTint, VehicleLook.IronPlates, Plates), Look(wood: 2, plates: Plates));
        // A copy of the mod without its picture: the game's own iron.
        Assert.Equal(Finish.Iron with { Plain = VehicleLook.IronPlates }, Look(wood: 2));
    }

    [Fact]
    public void EachPaintTintsTheWood()
    {
        var looks = Enumerable.Range(0, 7).Select(p => Look(paint: p)).ToList();

        Assert.Equal(7, looks.Select(l => l.Tint).Distinct().Count());
        Assert.Equal(7, looks.Select(l => l.Plain).Distinct().Count());
        Assert.All(looks, l => Assert.Equal((Finish.Wood.Material, 1f, 1f), (l.Material, l.Tint.W, l.Plain.W)), throwIfEmpty: true);
        // Red: the red kept, the green and blue taken down. White: brighter than the bare wood.
        Assert.True(looks[1].Tint.X > looks[1].Tint.Y && looks[1].Tint.X > looks[1].Tint.Z);
        Assert.True(looks[6].Tint.X > 1 && looks[6].Plain.X <= 1);
        // Over what the workshop covered the wood with: both.
        var red = looks[1].Tint;
        Assert.Equal(VehicleLook.DarkTint * red, Look(wood: 1, paint: 1).Tint);
        Assert.Equal(VehicleLook.PlatesTint * red, Look(wood: 2, paint: 1, plates: Plates).Tint);
        Assert.Equal(red, Look(wood: 2, paint: 1).Tint);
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
        Assert.True(Look(mixed: blue).Tint.Z > 1 && Look(mixed: blue).Tint.X == 0);
        Assert.Equal(VehicleLook.Mixed(VehicleLook.MostMixed), VehicleLook.Mixed(int.MaxValue));
        Assert.Equal(VehicleLook.MostMixed, Pack(359, 100, 100));
    }
}
