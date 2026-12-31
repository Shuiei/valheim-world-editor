using System.Numerics;
using Xunit;

namespace ValheimRAFT.WorldEditor.Tests;

public sealed class SailClothTests
{
    private static FakeObject Sail(int? count, params Vector3[] corners)
    {
        var sail = new FakeObject(Keys.Sail);
        if (count is int c)
        {
            sail.Ints[Keys.SailCorners] = c;
        }
        for (int i = 0; i < corners.Length; i++)
        {
            sail.Vectors[Keys.SailCornerKey(i + 1)] = corners[i];
        }
        return sail;
    }

    private static readonly Vector3[] Four = [Vector3.Zero, new(0, -3, 0), new(-4, -3, 0.5f), new(-4, 0, 0.5f)];

    [Fact]
    public void AFourCorneredSailIsDrawnAsItsClothBetweenItsCorners()
    {
        var shape = Assert.Single(new SailCloth().ShapesOf(Sail(4, Four), new FakeWorld()));

        Assert.Equal(Four, shape.Vertices);
        Assert.Equal([0, 1, 2, 0, 2, 3], shape.Triangles);
        Assert.True(shape.BothSides);
        Assert.False(shape.WorldSpace);
        Assert.Equal(1, shape.Color.W);
    }

    [Fact]
    public void AThreeCorneredSailIsOneTriangle()
    {
        var shape = Assert.Single(new SailCloth().ShapesOf(Sail(3, Four[..3]), new FakeWorld()));

        Assert.Equal([0, 1, 2], shape.Triangles);
    }

    [Fact]
    public void ASailOfAnOlderVersionKeepsFourCornersWithoutTheirCount()
    {
        Assert.Equal(Four, SailCloth.Corners(Sail(null, Four)));
        // Three corners without a count were never a sail the mod weaves.
        Assert.Null(SailCloth.Corners(Sail(null, Four[..3])));
    }

    [Fact]
    public void ADamagedSailDrawsNothing()
    {
        Assert.Empty(new SailCloth().ShapesOf(Sail(0), new FakeWorld()));
        Assert.Empty(new SailCloth().ShapesOf(Sail(null, Four[..1]), new FakeWorld()));
        Assert.Empty(new SailCloth().ShapesOf(Sail(4, Four[..2]), new FakeWorld()));
        Assert.Empty(new SailCloth().ShapesOf(Sail(5, [.. Four, Vector3.One]), new FakeWorld()));
        Assert.Empty(new SailCloth().ShapesOf(Sail(3, Vector3.Zero, new Vector3(float.NaN, 0, 0), Vector3.One), new FakeWorld()));
    }

    [Fact]
    public void ASailThatKeepsNothingIsAPlainClothAboutItsPlace()
    {
        // What the editor asks to know the kind's size: with a shape it draws no stand-in box, and picks by its box.
        var cloth = Assert.Single(new SailCloth().ShapesOf(Sail(null), new FakeWorld()));

        Assert.False(cloth.WorldSpace);
        Assert.True(cloth.BothSides);
        Assert.Equal(new Vector3(-1), cloth.Vertices.Aggregate(Vector3.Min));
        Assert.Equal(new Vector3(1), cloth.Vertices.Aggregate(Vector3.Max));
    }

    [Theory]
    [InlineData(Keys.SailPicture)]
    [InlineData(Keys.SailMaterial)]
    public void ASailThatKeepsSomethingButNoCornersDrawsNothing(string key)
    {
        var sail = Sail(null);
        sail.Ints[key] = 1;
        Assert.Empty(new SailCloth().ShapesOf(sail, new FakeWorld()));
    }

    [Fact]
    public void ADyedSailWithoutCornersDrawsNothing()
    {
        var sail = Sail(null);
        sail.Bytes[Keys.SailColour] = [255, 0, 0, 255];
        Assert.Empty(new SailCloth().ShapesOf(sail, new FakeWorld()));
    }

    [Fact]
    public void ASailIsTintedByItsColour()
    {
        var red = Sail(4, Four);
        red.Bytes[Keys.SailColour] = [255, 0, 0, 255];
        var plain = Sail(4, Four);

        var tinted = Assert.Single(new SailCloth().ShapesOf(red, new FakeWorld())).Color;
        var cloth = Assert.Single(new SailCloth().ShapesOf(plain, new FakeWorld())).Color;

        Assert.Equal(cloth.X, tinted.X);
        Assert.Equal(0, tinted.Y);
        Assert.Equal(0, tinted.Z);
        Assert.Equal(1, tinted.W);
    }

    [Fact]
    public void AColourIsShownInWords()
    {
        var sail = new SailCloth();
        Assert.Equal("#FF8000, 100% opaque", sail.Describe(new FakeObject(Keys.Sail), [255, 128, 0, 255]));
        Assert.Equal("#000000, 50% opaque", sail.Describe(new FakeObject(Keys.Sail), [0, 0, 0, 128]));
        Assert.Null(sail.Describe(new FakeObject(Keys.Sail), [1, 2, 3]));
        Assert.Null(SailCloth.Colour([1, 2, 3, 4, 5]));
    }

    [Fact]
    public void AColourOfValheimRaft6IsFourNumbers()
    {
        // ValheimRAFT 6 keeps a colour's channels as numbers from 0 to 1; what is no number is no colour.
        Assert.Equal("#FF8000, 50% opaque", new SailCloth().Describe(new FakeObject(Keys.Sail), Numbers(1, 0.5f, 0, 0.5f)));
        Assert.Equal(new Vector4(1, 0, 0.25f, 1), SailCloth.Colour(Numbers(7, -1, 0.25f, 1)));
        Assert.Null(SailCloth.Colour(Numbers(1, float.NaN, 0, 1)));
        Assert.Null(SailCloth.Colour(Numbers(1, float.PositiveInfinity, 0, 1)));

        var red = Sail(4, Four);
        red.Bytes[Keys.SailColour] = Numbers(1, 0, 0, 1);
        Assert.Equal(0, Assert.Single(new SailCloth().ShapesOf(red, new FakeWorld())).Color.Y);
    }

    private static byte[] Numbers(params float[] channels) => [.. channels.SelectMany(BitConverter.GetBytes)];
}
