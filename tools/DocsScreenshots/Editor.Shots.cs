using System.Text.Json;
using SkiaSharp;

namespace TerrainEditor.DocsScreenshots;

/// <summary>
/// The pictures: the window saved as a WebP file, and the locations note closed before it is taken.
/// </summary>
public sealed partial class Editor
{
    /// <summary>
    /// The pictures' WebP quality, 0 to 100: $DOCS_QUALITY, else 82 (what the English ones are at, their small texts as
    /// sharp as in the window). The translations' pictures are taken lower (each language's Help is a download).
    /// </summary>
    /// <exception cref="InvalidOperationException">$DOCS_QUALITY is not a number from 0 to 100.</exception>
    public static int Quality { get; } = Environment.GetEnvironmentVariable("DOCS_QUALITY") is { Length: > 0 } q
        ? int.TryParse(q, System.Globalization.CultureInfo.InvariantCulture, out int n) && n is >= 0 and <= 100 ? n : throw new InvalidOperationException($"DOCS_QUALITY={q}: a WebP quality from 0 to 100")
        : 82;

    /// <summary>A picture encoded for the docs: WebP, at <see cref="Quality"/>.</summary>
    /// <param name="picture">The picture.</param>
    /// <param name="path">The file it goes to.</param>
    public static SKData Encode(SKBitmap picture, string path) =>
        picture.Encode(SKEncodedImageFormat.Webp, Quality) ?? throw new InvalidOperationException($"{path}: the picture could not be encoded");

    /// <summary>
    /// The whole window, saved for the docs as WebP at <see cref="Quality"/> (the status bar's message cleared unless kept: it would
    /// tell how the scene was set up).
    /// </summary>
    /// <param name="path">The WebP file to write.</param>
    /// <param name="keepMessage">Keep the status bar's message in the picture.</param>
    /// <returns>The app's state when the picture was taken.</returns>
    public JsonElement Shot(string path, bool keepMessage = false)
    {
        if (!keepMessage)
        {
            Send("message");
        }
        string png = Path.Combine(_home, "shot.png");
        var state = Send($"shot {png}");
        LogClipped(path);
        using var shot = SKBitmap.Decode(png) ?? throw new InvalidOperationException($"{png}: not a picture");
        var img = shot;
        // At the window's own size (the screen's scaling makes the snapshot bigger).
        if (img.Width > _width)
        {
            var size = new SKImageInfo(_width, (int)Math.Round(img.Height * (double)_width / img.Width), SKColorType.Rgba8888, SKAlphaType.Opaque);
            img = shot.Resize(size, new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear))
                ?? throw new InvalidOperationException($"{png}: could not be resized");
        }
        try
        {
            using var webp = Encode(img, path);
            using var file = File.Create(path);
            webp.SaveTo(file);
        }
        finally
        {
            if (img != shot)
            {
                img.Dispose();
            }
        }
        return state;
    }

    /// <summary>
    /// Closes the 3D editor's locations note (shown when locations lie near the area), wherever the window puts it,
    /// with the driver's note command (as its × does).
    /// </summary>
    public void CloseLocationNote()
    {
        Send("wait 300");
        Send("note close");
    }
}
