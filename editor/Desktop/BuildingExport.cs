using SkiaSharp;
using TerrainEditor.App;
using TerrainEditor.Export;

namespace TerrainEditor.Desktop;

/// <summary>What a building is written as.</summary>
internal enum ModelFormat
{
    /// <summary>glTF in one file, for Blender.</summary>
    Glb,
    /// <summary>3MF, for 3D printers.</summary>
    ThreeMf,
    /// <summary>STL, for 3D printers.</summary>
    Stl,
}

/// <summary>Writes a building of the Workshop as a 3D model (<see cref="BuildingReader"/> reads it).</summary>
internal static class BuildingExport
{
    /// <summary>The name a file of a format ends with.</summary>
    public static string Extension(ModelFormat format) => format switch
    {
        ModelFormat.Glb => "glb",
        ModelFormat.ThreeMf => "3mf",
        _ => "stl",
    };

    /// <summary>Writes it. Not on the UI thread.</summary>
    /// <param name="scene">The building.</param>
    /// <param name="format">What it is written as.</param>
    /// <param name="settings">How it is printed (not for Blender).</param>
    /// <param name="path">The file, replaced when it is there, and only once the new one is whole.</param>
    /// <param name="progress">Told how far it is (0..1).</param>
    /// <param name="cancel">Stops it.</param>
    /// <returns>What was made for a printer; null for Blender.</returns>
    /// <exception cref="InvalidDataException">There is nothing to print.</exception>
    public static PrintResult? Write(ExportScene scene, ModelFormat format, PrintSettings settings, string path, IProgress<float>? progress, CancellationToken cancel)
    {
        if (format == ModelFormat.Glb)
        {
            SafeFile.Write(path, to => GlbFile.Write(scene, to, Png, $"Valheim World Editor {BuildInfo.Version}", progress, cancel));
            return null;
        }
        var made = PrintModel.Make(scene, settings, progress, cancel) ?? throw new InvalidDataException(Lang.T("export.error.nothing"));
        SafeFile.Write(path, to =>
        {
            if (format == ModelFormat.Stl)
            {
                PrintFiles.WriteStl(made.Mesh, to);
            }
            else
            {
                PrintFiles.Write3mf(made.Mesh, scene.Name, to);
            }
            cancel.ThrowIfCancellationRequested();
        });
        return made;
    }

    /// <summary>A texture as a PNG file, the right way up.</summary>
    /// <param name="image">The texture.</param>
    /// <param name="alpha">Whether its alpha is kept (the game keeps other things there in textures that are not see-through).</param>
    internal static byte[] Png(ExportImage image, bool alpha)
    {
        using var bitmap = new SKBitmap(new SKImageInfo(image.Width, image.Height, SKColorType.Rgba8888, alpha ? SKAlphaType.Unpremul : SKAlphaType.Opaque));
        var pixels = bitmap.GetPixelSpan();
        int row = image.Width * 4;
        for (int y = 0; y < image.Height; y++)
        {
            image.Rgba.AsSpan((image.Height - 1 - y) * row, row).CopyTo(pixels[(y * bitmap.RowBytes)..]);
        }
        using var data = bitmap.Encode(SKEncodedImageFormat.Png, 100) ?? throw new InvalidDataException("the picture library could not write a texture");
        return data.ToArray();
    }
}
