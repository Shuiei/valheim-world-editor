using System.Numerics;
using SkiaSharp;
using TerrainEditor.App;
using ValheimWorldEditor.Sdk;
using Xunit;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// The materials the mods' extensions' shapes are drawn with (ShapeLooks): plain until read, then the game's or the
/// mod's own picture, tinted by the shape's colour; each read once; plain, and said once, when they cannot be.
/// </summary>
public sealed class ShapeLooksTests
{
    /// <summary>A game with a few materials, counting what is read of it.</summary>
    private sealed class Game : ModelStore.ISource
    {
        public List<string> Asked { get; } = [];

        public string? ObjectName(int prefab) => null;

        public ModelStore.Model? Model(string name) => null;

        public ModelStore.MeshData? Mesh(string id) => null;

        public string? MaterialNamed(string name)
        {
            lock (Asked)
            {
                Asked.Add(name);
            }
            return name switch
            {
                "gone" => null,
                "broken" => throw new IOException("a damaged bundle"),
                _ => name,
            };
        }

        public ModelStore.MaterialData Material(string id) => id switch
        {
            "glass" => new(new Vector4(1, 1, 1, 0.4f), null, 0, false, new Vector4(1, 1, 0, 0), Transparent: true),
            "leaf" => new(Vector4.One, "leaf.png", 0.5f, true, new Vector4(1, 1, 0, 0), Foliage: true),
            "torn" => new(Vector4.One, "torn.png", 0, false, new Vector4(1, 1, 0, 0)),
            _ => new(new Vector4(0.5f, 0.5f, 0.5f, 1), "wood.png", 0, false, new Vector4(-0.5f, 0.1f, 0, 0.01f)),
        };

        public string? TextureNamed(string name, bool cut)
        {
            lock (Asked)
            {
                Asked.Add("texture " + name);
            }
            return name switch
            {
                "none" => null,
                "torn" => "torn.png",
                _ => name + (cut ? ".png|cut" : ".png"),
            };
        }

        public ModelStore.ImageData? Texture(string id) => id == "torn.png" ? null : new ModelStore.ImageData(1, 1, [1, 2, 3, 255]);
    }

    private readonly Game _game = new();
    private readonly HashSet<string> _claimed = [];
    private readonly List<string> _notes = [];
    private int _read;
    private readonly ShapeLooks _looks;

    public ShapeLooksTests()
    {
        _looks = new ShapeLooks(_claimed.Add, id => _claimed.Remove(id), () => _read++, _notes.Add);
        _looks.Use(new ModelStore(_game));
    }

    /// <summary>A triangle asking for these.</summary>
    private static Shape Of(string? material = null, Vector4? color = null, byte[]? picture = null, Vector4? plain = null, bool both = false, string? texture = null) =>
        new([Vector3.Zero, Vector3.UnitY, Vector3.UnitX], [0, 1, 2], color ?? Vector4.One)
        {
            Material = material,
            Texture = texture,
            Picture = picture == null ? null : new ShapePicture(picture),
            PlainColor = plain,
            BothSides = both,
        };

    /// <summary>How a shape is drawn once what it asks for is read.</summary>
    private async Task<ModelStore.MaterialData> Read(Shape shape)
    {
        _looks.Of(shape);
        await _looks.ReadAsked();
        return _looks.Of(shape);
    }

    /// <summary>A PNG of this size, its top row red and the rest blue.</summary>
    private static byte[] Png(int width, int height)
    {
        using var bitmap = new SKBitmap(new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Unpremul));
        bitmap.Erase(new SKColor(0, 0, 255, 255));
        for (int x = 0; x < width; x++)
        {
            bitmap.SetPixel(x, 0, new SKColor(255, 0, 0, 255));
        }
        using var data = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        return data.ToArray();
    }

    [Fact]
    public void AShapeOfOneColourIsDrawnInItAsGiven()
    {
        var colour = new Vector4(0.2f, 1.4f, 0.6f, 1);
        var plain = new ModelStore.MaterialData(colour, null, 0, false, new Vector4(1, 1, 0, 0));

        // (The plain colour is for a tint: without a material there is none.)
        Assert.Equal(plain, _looks.Of(Of(color: colour, plain: Vector4.Zero)));
        Assert.Equal(plain with { DoubleSided = true }, _looks.Of(Of(color: colour, both: true)));
        Assert.Equal(plain with { Color = colour with { W = 0.5f }, Transparent = true }, _looks.Of(Of(color: colour with { W = 0.5f })));
        Assert.True(_looks.ReadAsked().IsCompleted);
        Assert.Empty(_game.Asked);
    }

    [Fact]
    public async Task AMaterialIsPlainUntilReadThenTintedByTheColour()
    {
        var plain = new Vector4(0.3f, 0.2f, 0.1f, 1);
        var shape = Of("wood", new Vector4(1, 0.5f, -1, 1), plain: plain);
        int version = _looks.Version;

        Assert.Equal((plain, null), (_looks.Of(shape).Color, _looks.Of(shape).Map));
        await _looks.ReadAsked();

        Assert.Equal(1, _read);
        Assert.NotEqual(version, _looks.Version);
        var drawn = _looks.Of(shape);
        // Multiplied in linear light, the tint in sRGB as Unity's colours; below 0 is 0.
        Assert.Equal(0.5f, drawn.Color.X, 1e-5f);
        Assert.Equal(0.5f * MathF.Pow(0.5f, 2.2f), drawn.Color.Y, 1e-5f);
        Assert.Equal((0f, 1f), (drawn.Color.Z, drawn.Color.W));
        Assert.Equal(("wood.png", new Vector4(-0.5f, 0.1f, 0, 0.01f), false, false), (drawn.Map, drawn.UvTransform, drawn.DoubleSided, drawn.Transparent));
        Assert.Equal("wood.png", Assert.Single(_looks.Images).Id);
        // With the game's look off, the plain colour.
        Assert.Equal(plain, _looks.Of(shape, textured: false).Color);
    }

    [Fact]
    public async Task EachMaterialAndTextureIsReadOnce()
    {
        _looks.Of(Of("wood"));
        _looks.Of(Of("wood", new Vector4(1, 0, 0, 1)));
        _looks.Of(Of("oak"));
        await _looks.ReadAsked();
        Assert.True(_looks.ReadAsked().IsCompleted);

        Assert.Equal(["oak", "wood"], _game.Asked.Order());
        // Both have the same texture: claimed by the first.
        Assert.Single(_looks.Images);
        Assert.Equal("wood.png", _looks.Of(Of("oak")).Map);

        // The textures left the graphics card: read again.
        _claimed.Clear();
        _looks.Forget();
        Assert.Equal("wood.png", (await Read(Of("wood"))).Map);
        Assert.Equal(3, _game.Asked.Count);
        Assert.Equal(2, _looks.Images.Count);
        // The same models keep what was read, others do not.
        int version = _looks.Version;
        _looks.Use(new ModelStore(_game));
        Assert.NotEqual(version, _looks.Version);
    }

    [Fact]
    public async Task WhatWasReadForLooksForgottenMeanwhileIsLeftOut()
    {
        _looks.Of(Of("wood"));
        var reading = _looks.ReadAsked();
        _looks.Forget();
        await reading;

        Assert.Null(_looks.Of(Of("wood")).Map);
    }

    [Fact]
    public async Task SeeThroughAndCutOutAreKept()
    {
        var glass = await Read(Of("glass", new Vector4(1, 1, 1, 0.5f)));
        Assert.True(glass.Transparent);
        Assert.Equal(0.2f, glass.Color.W, 1e-5f);

        var leaf = await Read(Of("leaf"));
        Assert.Equal((0.5f, true, false, true), (leaf.Cutoff, leaf.DoubleSided, leaf.Transparent, leaf.Foliage));
        // Half see-through, it cuts out where it did.
        leaf = await Read(Of("leaf", new Vector4(1, 1, 1, 0.5f)));
        Assert.Equal((0.25f, true), (leaf.Cutoff, leaf.Transparent));
        Assert.True((await Read(Of("wood", both: true))).DoubleSided);
    }

    [Fact]
    public async Task AMaterialThatIsNotThereIsPlainAndSaidOnce()
    {
        var red = new Vector4(1, 0, 0, 1);
        Assert.Equal((red, null), ((await Read(Of("gone", red))).Color, _looks.Of(Of("gone", red)).Map));
        await Read(Of("go\nne\u0007", red));
        Assert.Equal(2, _game.Asked.Count);
        _looks.Forget();
        await Read(Of("gone", red));

        Assert.Single(_notes, n => n.Contains("\"gone\"", StringComparison.Ordinal));
        // (That one is a name the game has: any it does not know but "gone" and "broken".)
        Assert.Single(_notes);

        _looks.Use(null);
        Assert.Equal(red, (await Read(Of("go\nne\u0007", red))).Color);
        Assert.Contains("\"go?ne?\"", _notes[^1]);
        Assert.Contains("No Valheim files", _notes[^1]);
    }

    [Fact]
    public async Task AMaterialOrTextureThatCannotBeReadIsPlain()
    {
        using var log = Log.Listen();

        Assert.Null((await Read(Of("broken"))).Map);
        Assert.Contains(log.Lines, l => l.Contains("a damaged bundle", StringComparison.Ordinal));
        // Its texture cannot be read: let go, for another loader.
        var plain = new Vector4(0, 1, 0, 1);
        Assert.Equal(plain, (await Read(Of("torn", plain: plain))).Color);
        Assert.Empty(_claimed);
        Assert.Empty(_looks.Images);
    }

    [Fact]
    public async Task AMaterialThatFailsUnforeseenIsPlainAndLogged()
    {
        using var log = Log.Listen();
        var looks = new ShapeLooks(_ => throw new InvalidOperationException("no graphics card"), _ => { }, () => _read++, _notes.Add);
        looks.Use(new ModelStore(_game));

        looks.Of(Of("wood"));
        await looks.ReadAsked();

        Assert.Null(looks.Of(Of("wood")).Map);
        Assert.Contains(log.Lines, l => l.Contains("no graphics card", StringComparison.Ordinal));
        Assert.Equal(1, _read);
    }

    [Fact]
    public async Task AModsPictureIsDrawnAloneOrInPlaceOfTheMaterials()
    {
        byte[] png = Png(2, 2);

        var alone = await Read(Of(picture: png));
        Assert.Equal((Vector4.One, 0.5f, new Vector4(1, 1, 0, 0), false), (alone.Color, alone.Cutoff, alone.UvTransform, alone.DoubleSided));
        // Its rows as the game's textures are kept: the bottom one first.
        var (id, image) = Assert.Single(_looks.Images);
        Assert.Equal(alone.Map, id);
        Assert.Equal((2, 2), (image.Width, image.Height));
        Assert.Equal([0, 0, 255, 255, 0, 0, 255, 255, 255, 0, 0, 255, 255, 0, 0, 255], image.Rgba);

        // Another object with the same file: the same texture, with the material's colour but not its texture's scale.
        var both = await Read(Of("wood", picture: png));
        Assert.Equal((id, new Vector4(1, 1, 0, 0), 0f), (both.Map, both.UvTransform, both.Cutoff));
        Assert.Equal(0.5f, both.Color.X, 1e-5f);
        Assert.Single(_looks.Images);
        // Without the material, the picture still.
        Assert.Equal(id, (await Read(Of("gone", picture: png))).Map);
    }

    [Fact]
    public async Task ATextureIsDrawnByItsNameAloneOrInPlaceOfTheMaterials()
    {
        // Alone it is cut out at half, as a picture is.
        var alone = await Read(Of(texture: "stag"));
        Assert.Equal((Vector4.One, "stag.png|cut", 0.5f, new Vector4(1, 1, 0, 0)), (alone.Color, alone.Map, alone.Cutoff, alone.UvTransform));

        // In a material that cuts nothing out: whole, without the scale of the material's own texture.
        var both = await Read(Of("wood", texture: "stag"));
        Assert.Equal(("stag.png", 0f, new Vector4(1, 1, 0, 0)), (both.Map, both.Cutoff, both.UvTransform));
        Assert.Equal(0.5f, both.Color.X, 1e-5f);
        Assert.Equal(["stag.png", "stag.png|cut"], _looks.Images.Select(i => i.Id).Order());

        // A picture comes before it: the texture is not asked for.
        int asked = _game.Asked.Count;
        Assert.NotEqual("bear.png|cut", (await Read(Of(picture: Png(1, 1), texture: "bear"))).Map);
        Assert.DoesNotContain("texture bear", _game.Asked.Skip(asked));
    }

    [Fact]
    public async Task ATextureThatIsNotThereIsSaidOnceAndTheRestIsDrawn()
    {
        var plain = new Vector4(0, 0, 0, 0);

        Assert.Equal((plain, null), ((await Read(Of(texture: "none", plain: plain))).Color, _looks.Of(Of(texture: "none", plain: plain)).Map));
        Assert.Contains("No texture is named \"none\"", Assert.Single(_notes));
        // The material's own texture then.
        Assert.Equal("wood.png", (await Read(Of("wood", texture: "none"))).Map);
        Assert.Single(_notes);
        // One that cannot be read is said as well.
        Assert.Equal(plain, (await Read(Of(texture: "torn", plain: plain))).Color);
        Assert.Contains("\"torn\"", _notes[^1]);
    }

    [Fact]
    public async Task APictureThatIsNoneIsNotDrawn()
    {
        using var log = Log.Listen();
        var plain = new Vector4(0, 0, 1, 1);

        Assert.Equal(plain, (await Read(Of(picture: [1, 2, 3], plain: plain))).Color);
        Assert.Contains(log.Lines, l => l.Contains("not a PNG", StringComparison.Ordinal));
        // The material's own texture then.
        Assert.Equal("wood.png", (await Read(Of("wood", picture: [1, 2, 3]))).Map);
        Assert.DoesNotContain(_claimed, id => id.Contains("picture", StringComparison.Ordinal));
    }

    [Fact]
    public void ALargePictureIsMadeSmaller()
    {
        var image = ShapeLooks.Decode(new ShapePicture(Png(2048, 3)));
        Assert.Equal((1024, 1, 1024 * 4), (image.Width, image.Height, image.Rgba.Length));

        var e = Assert.Throws<InvalidDataException>(() => ShapeLooks.Decode(new ShapePicture(Png(ShapeLooks.LargestSide + 1, 1))));
        Assert.Contains("more than 8192", e.Message);
    }

    [Fact]
    public void PastTheMostKeptTheRestIsPlain()
    {
        for (int i = 0; i < ShapeLooks.Most + 2; i++)
        {
            Assert.Null(_looks.Of(Of("wood" + i)).Map);
        }

        Assert.Contains("more than 512", Assert.Single(_notes));
    }
}
