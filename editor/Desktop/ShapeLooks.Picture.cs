using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using SkiaSharp;
using ValheimWorldEditor.Sdk;

namespace TerrainEditor.Desktop;

/// <summary>The mods' own pictures (Shape.Picture): what tells one from another, and their pixels.</summary>
internal sealed partial class ShapeLooks
{
    /// <summary>The widest and highest a picture may be, in pixels, before it is made smaller to draw.</summary>
    internal const int LargestSide = 8192;

    /// <summary>The pictures' ids, worked out once each.</summary>
    private static readonly ConditionalWeakTable<ShapePicture, string> Ids = [];

    /// <summary>A picture's id among the textures: by what its file holds, so the same picture twice is one texture.</summary>
    internal static string IdOf(ShapePicture picture) =>
        Ids.GetValue(picture, p => "\0picture:" + Convert.ToHexStringLower(SHA256.HashData(p.File)));

    /// <summary>The pixels of a picture among those asked for; null when none of them has that id, or it is no picture.</summary>
    /// <param name="id">Its id.</param>
    public ModelStore.ImageData? PictureOf(string id)
    {
        ShapePicture? picture;
        lock (_sync)
        {
            _pictures.TryGetValue(id, out picture);
        }
        try
        {
            return picture == null ? null : Decode(picture);
        }
        catch (InvalidDataException)
        {
            // Said in the log when it was read to be drawn: it is not drawn either.
            return null;
        }
    }

    /// <summary>
    /// A picture's pixels as the textures are kept: the bottom row first, no larger than the game's
    /// (<see cref="BundleModels.TextureMax"/>).
    /// </summary>
    /// <exception cref="InvalidDataException">It is no picture, a damaged one, or too large.</exception>
    internal static ModelStore.ImageData Decode(ShapePicture picture)
    {
        using var data = SKData.CreateCopy(picture.File);
        using var codec = SKCodec.Create(data) ?? throw new InvalidDataException("not a PNG, JPEG or WebP file");
        if (codec.Info.Width > LargestSide || codec.Info.Height > LargestSide)
        {
            throw new InvalidDataException($"{codec.Info.Width} x {codec.Info.Height} pixels, more than {LargestSide} a side");
        }
        using var whole = SKBitmap.Decode(codec, new SKImageInfo(codec.Info.Width, codec.Info.Height, SKColorType.Rgba8888, SKAlphaType.Unpremul))
            ?? throw new InvalidDataException("a damaged picture");
        float k = Math.Min(1, BundleModels.TextureMax / (float)Math.Max(whole.Width, whole.Height));
        using var small = k >= 1 ? null : whole.Resize(
            new SKImageInfo(Math.Max(1, (int)(whole.Width * k)), Math.Max(1, (int)(whole.Height * k)), SKColorType.Rgba8888, SKAlphaType.Unpremul),
            new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
        var drawn = small ?? whole;
        int row = drawn.Width * 4;
        byte[] rgba = new byte[row * drawn.Height];
        var pixels = drawn.GetPixelSpan();
        for (int y = 0; y < drawn.Height; y++)
        {
            pixels.Slice(y * drawn.RowBytes, row).CopyTo(rgba.AsSpan((drawn.Height - 1 - y) * row));
        }
        return new ModelStore.ImageData(drawn.Width, drawn.Height, rgba);
    }
}
