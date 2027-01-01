using System.Numerics;
using SkiaSharp;
using TerrainEditor.App;
using TerrainEditor.Export;
using Xunit;

namespace TerrainEditor.Desktop.Tests;

/// <summary>A building written as each kind of file, whole or not at all.</summary>
public sealed class BuildingExportTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("vwe-export-").FullName;
    private readonly ExportScene _scene = BuildingReader.Read(BoxModels.Shown(("box", Vector3.Zero)), "Hut", CancellationToken.None).Scene;

    /// <inheritdoc/>
    public void Dispose() => Directory.Delete(_dir, true);

    [Theory]
    [InlineData(ModelFormat.Glb, "glTF")]
    [InlineData(ModelFormat.ThreeMf, "PK")]
    [InlineData(ModelFormat.Stl, "Valheim World Editor")]
    internal void EachKindOfFileIsWritten(ModelFormat format, string starts)
    {
        string path = Path.Combine(_dir, "hut." + BuildingExport.Extension(format));
        var made = BuildingExport.Write(_scene, format, new PrintSettings(100), path, null, TestContext.Current.CancellationToken);
        Assert.Equal(format == ModelFormat.Glb, made == null);
        Assert.StartsWith(starts, System.Text.Encoding.Latin1.GetString(File.ReadAllBytes(path)), StringComparison.Ordinal);
        Assert.Single(Directory.GetFiles(_dir));
    }

    [Fact]
    public void AStoppedOneLeavesTheOldFile()
    {
        string path = Path.Combine(_dir, "hut.glb");
        File.WriteAllText(path, "old");
        Assert.ThrowsAny<OperationCanceledException>(() => BuildingExport.Write(_scene, ModelFormat.Glb, new PrintSettings(100), path, null, new CancellationToken(true)));
        Assert.Equal("old", File.ReadAllText(path));
        Assert.Single(Directory.GetFiles(_dir));
    }

    [Fact]
    public void NothingToPrintIsSaid()
    {
        var ex = Assert.Throws<InvalidDataException>(() => BuildingExport.Write(new ExportScene("Empty", [], [], [], []), ModelFormat.Stl, new PrintSettings(100),
            Path.Combine(_dir, "empty.stl"), null, TestContext.Current.CancellationToken));
        Assert.Equal(Lang.T("export.error.nothing"), ex.Message);
        Assert.Empty(Directory.GetFiles(_dir));
    }

    [Fact]
    public void ATextureIsWrittenTheRightWayUpWithItsAlphaOnlyWhenAsked()
    {
        // The bottom row first: red, then blue above it, see-through.
        var image = new ExportImage("two", 1, 2, [255, 0, 0, 255, 0, 0, 255, 128]);
        using var clear = SKBitmap.Decode(BuildingExport.Png(image, alpha: true));
        using var full = SKBitmap.Decode(BuildingExport.Png(image, alpha: false));
        Assert.Equal(new SKColor(255, 0, 0), clear.GetPixel(0, 1));
        Assert.Equal(128, clear.GetPixel(0, 0).Alpha);
        Assert.Equal(new SKColor(0, 0, 255), full.GetPixel(0, 0));
    }
}
