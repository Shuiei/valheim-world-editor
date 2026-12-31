using System.Numerics;
using ValheimWorldEditor.Sdk;
using Xunit;

namespace ValheimRAFT.WorldEditor.Tests;

/// <summary>The ropes, rope ladders and sails as an editor that draws materials gets them, on a computer with Valheim.</summary>
public sealed class MaterialShapesTests : IDisposable
{
    private readonly PluginFolder _mod = new();

    public void Dispose() => _mod.Dispose();

    /// <summary>A sail of four corners as ValheimRAFT 6 saves one, its pictures once on it; its pattern and logo clear.</summary>
    private static FakeObject Sail(string picture = "sail", int cloth = 0)
    {
        var sail = new FakeObject(Keys.Sail);
        Vector3[] corners = [Vector3.Zero, new(0, -4, 0), new(-4, -4, 0), new(-4, 0, 0)];
        sail.Ints[Keys.SailCorners] = 4;
        for (int i = 0; i < 4; i++)
        {
            sail.Vectors[Keys.SailCornerKey(i + 1)] = corners[i];
        }
        sail.Ints[Keys.SailMaterial] = cloth;
        sail.Ints[Keys.SailPicture] = GameHash.Of(picture);
        foreach (string key in new[] { Keys.SailScale, Keys.PatternScale, Keys.LogoScale })
        {
            sail.Vectors[key] = Vector3.One;
        }
        Paint(sail, Keys.PatternColour, new Vector4(1, 1, 1, 0));
        Paint(sail, Keys.LogoColour, new Vector4(1, 1, 1, 0));
        return sail;
    }

    private static void Paint(FakeObject sail, string key, Vector4 c) =>
        sail.Bytes[key] = [.. new[] { c.X, c.Y, c.Z, c.W }.SelectMany(BitConverter.GetBytes)];

    private List<Shape> Drawn(FakeObject sail, string editor = "1.151.0") => [.. new SailCloth(_mod.Looks(editor: editor)).ShapesOf(sail, new FakeWorld())];

    [Fact]
    public void ARopeIsRoundInTheMaterialOfTheRaftsRope()
    {
        var from = new FakeObject(Keys.RopeAnchor, new Vector3(0, 30, 0));
        from.Ints[Keys.Id] = 1;
        from.Bytes[Keys.Ropes] = RopeList.Write([new Rope(2, 0)]);
        var to = new FakeObject(Keys.RopeAnchor, new Vector3(0, 30, 6));
        to.Ints[Keys.Id] = 2;

        var rope = Assert.Single(new RopeLines(_mod.Looks()).ShapesOf(from, new FakeWorld(from, to)));

        Assert.Equal("cart_rope", rope.Material);
        Assert.True(rope.WorldSpace);
        Assert.False(rope.BothSides);
        Assert.Equal(6, rope.Uvs!.Max(u => u.X), 1);
        Assert.Null(RopeLines.Hemp(Vector3.One, Vector3.One));
    }

    [Fact]
    public void ALadderIsOneRopeAndItsPlanks()
    {
        var shapes = new RopeLadders(_mod.Looks()).ShapesOf(new FakeObject(Keys.RopeLadder, new Vector3(10, 33, 10)), new FakeGround(10)).ToList();

        Assert.Equal(["cart_rope", "woodwall"], shapes.Select(s => s.Material));
        // 5 m down, 0.8 m across under the last rung and up again.
        Assert.Equal(10.8f, shapes[0].Uvs!.Max(u => u.X), 3);
        Assert.Equal(10 * 36, shapes[1].Triangles.Length);
        Assert.Equal(-5.02f, shapes[1].Vertices.Min(v => v.Y), 3);
        Assert.Equal(-0.48f, shapes[1].Vertices.Max(v => v.Y), 3);
    }

    [Fact]
    public void ASailHasTheModsClothInItsColour()
    {
        var sail = Sail();
        Paint(sail, Keys.SailColour, new Vector4(0.5f, 0.25f, 1, 0.2f));

        var cloth = Assert.Single(Drawn(sail));

        Assert.Equal("SailMat", cloth.Material);
        // Its alpha changes nothing in the game.
        Assert.Equal(new Vector4(0.5f, 0.25f, 1, 1), cloth.Color);
        Assert.True(cloth.BothSides);
        Assert.Equal(1, cloth.PlainColor!.Value.W);
    }

    [Fact]
    public void ASailThatKeepsNothingHasTheModsClothOnce()
    {
        var cloth = Assert.Single(Drawn(new FakeObject(Keys.Sail)));

        Assert.Equal("SailMat", cloth.Material);
        Assert.Equal(4, cloth.Uvs!.Distinct().Count());
    }

    [Theory]
    [InlineData("sail_diffuse", 0, "sail")]
    [InlineData("sail_hide", 0, "sail_brown")]
    [InlineData("ashlandsshipsail_d", 0, "ashlandshipsail_mat")]
    [InlineData("no such picture", 0, "SailMat")]
    [InlineData("sail", 1, "sail")]
    [InlineData("sail", 2, "ashlandshipsail_mat")]
    [InlineData("sail", 3, "sail_brown")]
    [InlineData("sail", 9, "SailMat")]
    public void ASailHasTheClothItNames(string picture, int cloth, string material) =>
        Assert.Equal(material, Drawn(Sail(picture, cloth))[0].Material);

    [Fact]
    public void TheDrakkarsClothIsLaidByTheSailNotByItsOwnMaterial()
    {
        var cloth = Drawn(Sail(cloth: 2))[0];

        // The material multiplies by (-1, 1.27) and adds (0, -0.13): what comes out is the sail's own place.
        var laid = cloth.Uvs!.Select(u => (u * new Vector2(-1, 1.27f)) + new Vector2(0, -0.13f)).ToList();
        Assert.Equal(0, laid.Min(u => u.X), 4);
        Assert.Equal(1, laid.Max(u => u.X), 4);
        Assert.Equal(0, laid.Min(u => u.Y), 4);
        Assert.Equal(1, laid.Max(u => u.Y), 4);
    }

    [Fact]
    public void AGamesSailIsNeitherDyedNorPainted()
    {
        var sail = Sail(cloth: 1);
        Paint(sail, Keys.SailColour, new Vector4(1, 0, 0, 1));
        Paint(sail, Keys.PatternColour, Vector4.One);

        Assert.Equal(Vector4.One, Assert.Single(Drawn(sail)).Color);
    }

    [Fact]
    public void APatternIsPaintedOverTheCloth()
    {
        var sail = Sail();
        Paint(sail, Keys.PatternColour, new Vector4(1, 0, 0, 0.5f));
        sail.Ints[Keys.Pattern] = GameHash.Of("checker");
        sail.Vectors[Keys.PatternScale] = new Vector3(2, 3, 0);
        sail.Vectors[Keys.PatternOffset] = new Vector3(0.5f, 0, 0);
        sail.Floats[Keys.PatternTurn] = 0.25f;

        var shapes = Drawn(sail);

        Assert.Equal(2, shapes.Count);
        Assert.Equal(new Vector4(1, 0, 0, 0.5f), shapes[1].Color);
        Assert.NotNull(shapes[1].Picture);
        // Without its picture, the cloth shows.
        Assert.Equal(0, shapes[1].PlainColor!.Value.W);
        // Scaled and moved to 0.5..2.5 by 0..3, then a quarter turn about the corner: (x, y) to (y, -x).
        Assert.Equal(0, shapes[1].Uvs!.Min(u => u.X), 4);
        Assert.Equal(3, shapes[1].Uvs!.Max(u => u.X), 4);
        Assert.Equal(-2.5f, shapes[1].Uvs!.Min(u => u.Y), 4);
        Assert.Equal(-0.5f, shapes[1].Uvs!.Max(u => u.Y), 4);
    }

    [Fact]
    public void EachPatternHasItsPicture()
    {
        List<string> names = ["checker", "dot", "dot2", "stripe"];
        var pictures = names.ConvertAll(n => SailPictures.Pattern(GameHash.Of(n)));

        Assert.Equal(4, pictures.Distinct().Count());
        Assert.All(pictures, p => Assert.True(p.AsSpan(1).StartsWith("PNG"u8)));
        // One the add-on does not know: the mod's material has the stripe.
        Assert.Same(pictures[3], SailPictures.Pattern(1));
    }

    // ValheimRAFT 6 keeps its two logos in its bundle, no more as files; one the add-on does not know is the skull.
    [Theory]
    [InlineData("pirate_skull", "pirate_skull_uncompressed")]
    [InlineData("stag", "stag")]
    [InlineData("bear", "pirate_skull_uncompressed")]
    public void ALogoIsTheModsOwnTextureInAnEditorThatReadsTexturesByName(string logo, string texture)
    {
        var sail = Sail();
        Paint(sail, Keys.LogoColour, new Vector4(0, 0, 0, 1));
        sail.Ints[Keys.Logo] = GameHash.Of(logo);

        var painted = Drawn(sail, "1.156.0")[1];

        Assert.Equal((texture, null), (painted.Texture, painted.Picture));
        Assert.Equal(new Vector4(0, 0, 0, 1), painted.Color);
        // Without the texture, the cloth shows.
        Assert.Equal(0, painted.PlainColor!.Value.W);
        Assert.Single(Drawn(sail, "1.155.0"));
        // The player's own file of that name comes first.
        _mod.Put(Looks.Logos, logo + ".png", [3]);
        Assert.Equal([3], Drawn(sail, "1.156.0")[1].Picture!.File);
    }

    [Fact]
    public void ALogoIsPaintedFromItsFileOnlyInAnOlderEditor()
    {
        var sail = Sail();
        Paint(sail, Keys.LogoColour, new Vector4(0, 0, 0, 1));
        sail.Ints[Keys.Logo] = GameHash.Of("bear");
        Assert.Single(Drawn(sail));

        // One that is unknown: the skull, as in the mod.
        _mod.Put(Looks.Logos, "pirate_skull.png", [1]);
        Assert.Equal([1], Drawn(sail)[1].Picture!.File);
        _mod.Put(Looks.Logos, "bear.png", [2]);
        Assert.Equal([2], Drawn(sail)[1].Picture!.File);
    }

    [Fact]
    public void ASailsOwnPictureIsReadFromItsFile()
    {
        _mod.Put(Looks.Sails, "waves.png", [1, 2]);

        var cloth = Assert.Single(Drawn(Sail("waves")));

        Assert.Null(cloth.Material);
        Assert.Equal([1, 2], cloth.Picture!.File);
        Assert.True(cloth.BothSides);
    }

    [Fact]
    public void ValuesThatAreNoNumbersLayThePictureAtItsCorner()
    {
        var sail = Sail();
        sail.Vectors[Keys.SailScale] = new Vector3(float.NaN, 1e30f, 0);
        sail.Vectors.Remove(Keys.SailOffset);

        Assert.Single(Assert.Single(Drawn(sail)).Uvs!.Distinct());
    }
}
