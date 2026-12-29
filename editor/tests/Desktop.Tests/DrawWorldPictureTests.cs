using Avalonia.Headless.XUnit;
using TerrainEditor.App;
using TerrainEditor.Save;
using Xunit;
using static TerrainEditor.Desktop.Tests.NewWorldPageTests;
using K = TerrainEditor.App.MasterMap.Kind;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// A drawing saved as a picture and opened again, one started from a heightmap, and what the page says when a file
/// cannot be read or written, or when the drawing changed meanwhile.
/// </summary>
public class DrawWorldPictureTests
{
    /// <summary>A square heightmap of one gray (0 black to 1 white).</summary>
    private static byte[] Flat(float gray) => Png.WriteGray16(256, 256, [.. Enumerable.Repeat((ushort)(gray * 65535), 256 * 256)]);

    [AvaloniaFact]
    public async Task ADrawingSavedAsAPictureOpensTheSame()
    {
        using var r = new DrawWorldRun();
        r.ClickMap(0, 0);
        r.Press("Start point");
        r.ClickMap(100, 100);
        string file = r.PathOf("isle.png"), stamp = r.Map.Stamp();
        await r.P.SavePicture(file);
        Assert.Equal("Saved isle.png.", r.P.NoteText.Text);
        Assert.False(r.P.Unsaved);
        // Drawn without a heightmap: no heights beside it.
        Assert.Equal(r.PathOf("isle-heights.png"), DrawWorldPage.HeightsPath(file));
        Assert.False(File.Exists(DrawWorldPage.HeightsPath(file)));
        r.Press("New");
        Assert.False(r.P.NoteText.IsVisible);
        Assert.True(await r.P.OpenPicture(file));
        Assert.Equal(stamp, r.Map.Stamp());
        Assert.Equal("Opened isle.png.", r.P.NoteText.Text);
        Assert.False(r.P.Unsaved);
        // Undo brings back the drawing before it: the blank sea.
        r.P.Undo();
        Assert.Equal(K.DeepSea, r.KindAt(0, 0));
    }

    [AvaloniaFact]
    public async Task AColourNotInTheLegendIsTakenAsTheNearestAndSaid()
    {
        using var r = new DrawWorldRun();
        var meadows = MasterMap.Legend[(int)K.Meadows];
        byte[] rgba = new byte[256 * 256 * 4];
        for (int i = 0; i < rgba.Length; i += 4)
        {
            (rgba[i], rgba[i + 1], rgba[i + 2], rgba[i + 3]) = (meadows.R, meadows.G, meadows.B, 255);
        }
        // One pixel (3, 2) of a green-blue far from every colour of the legend.
        int odd = (2 * 256 + 3) * 4;
        (rgba[odd], rgba[odd + 1], rgba[odd + 2]) = (0x60, 0xC0, 0xA0);
        string file = r.PathOf("odd.png");
        await File.WriteAllBytesAsync(file, Png.WriteRgba8(256, 256, rgba), TestContext.Current.CancellationToken);
        Assert.True(await r.P.OpenPicture(file));
        Assert.Equal(K.Meadows, r.KindAt(0, 0));
        Assert.Equal("Opened odd.png. 1 pixels have a colour that is not in the legend (the first at 3, 2): each was taken as the nearest colour of the legend.",
            r.P.NoteText.Text);
    }

    [AvaloniaFact]
    public async Task AHeightmapsLandKeepsItsHeightsBesideThePicture()
    {
        using var r = new DrawWorldRun();
        // As high as the highest mountains, everywhere.
        string source = r.PathOf("white.png"), file = r.PathOf("high.png");
        await File.WriteAllBytesAsync(source, Flat(1), TestContext.Current.CancellationToken);
        await r.P.OpenHeightmap(source);
        Assert.StartsWith("Made from the heightmap white.png:", r.P.NoteText.Text);
        Assert.Equal(K.Mountain, r.KindAt(0, 0));
        Assert.True(r.P.Unsaved);
        Assert.False(r.P.Loading.IsVisible);
        // Painted Meadows, it is still as high as a mountain: the checks say so (and the drawing shows it).
        r.Press("Fill");
        r.Press("Meadows");
        r.ClickMap(0, 0);
        await r.ChecksSay("km² of land outside the Mountain is as high as mountains (most of it Meadows)");
        Settle();
        await r.P.SavePicture(file);
        Assert.True(File.Exists(DrawWorldPage.HeightsPath(file)));
        ushort[] heights = r.Map.Heights!;
        r.Press("New");
        Assert.Null(r.Map.Heights);
        Assert.True(await r.P.OpenPicture(file));
        Assert.Equal(heights, r.Map.Heights);
        // Another drawing without heights saved over it takes the old ones away.
        r.Press("New");
        await r.P.SavePicture(file);
        Assert.False(File.Exists(DrawWorldPage.HeightsPath(file)));
    }

    [AvaloniaFact]
    public async Task TheSeaLevelSaysWhichGrayIsTheSea()
    {
        using var r = new DrawWorldRun();
        string file = r.PathOf("gray.png");
        await File.WriteAllBytesAsync(file, Flat(0.3f), TestContext.Current.CancellationToken);
        await r.P.OpenHeightmap(file);
        Assert.False(MasterMap.IsWater(r.KindAt(0, 0)));
        r.P.SeaLevel.Value = 60;
        await r.P.OpenHeightmap(file);
        Assert.True(MasterMap.IsWater(r.KindAt(0, 0)));
        // Emptied: ten percent, as at first.
        r.P.SeaLevel.Value = null;
        await r.P.OpenHeightmap(file);
        Assert.False(MasterMap.IsWater(r.KindAt(0, 0)));
    }

    [AvaloniaFact]
    public async Task AFileThatCannotBeReadOrWrittenIsSaidAndTheDrawingStays()
    {
        using var r = new DrawWorldRun();
        r.ClickMap(0, 0);
        string bad = r.PathOf("notes.png");
        await File.WriteAllTextAsync(bad, "not a picture", TestContext.Current.CancellationToken);
        Assert.False(await r.P.OpenPicture(bad));
        Assert.StartsWith("Could not open notes.png: ", r.P.NoteText.Text);
        await r.P.OpenHeightmap(r.PathOf("missing.png"));
        Assert.StartsWith("Could not open missing.png: ", r.P.NoteText.Text);
        Assert.False(r.P.Loading.IsVisible);
        // A folder cannot be made where a file is.
        await r.P.SavePicture(Path.Combine(bad, "isle.png"));
        Assert.StartsWith("Could not save isle.png: ", r.P.NoteText.Text);
        Assert.Equal(K.Meadows, r.KindAt(0, 0));
        Assert.True(r.P.Unsaved);
    }

    [AvaloniaFact]
    public async Task ASaveWaitsForTheOneBeforeAndKnowsWhatChangedMeanwhile()
    {
        using var r = new DrawWorldRun();
        r.ClickMap(0, 0);
        var first = r.P.SavePicture(r.PathOf("one.png"));
        await r.P.SavePicture(r.PathOf("two.png"));
        Assert.Equal("A save is still being written: try again in a moment.", r.P.NoteText.Text);
        // Painted while the file is written: that is not in it.
        r.ClickMap(4000, 0);
        await first;
        Assert.True(File.Exists(r.PathOf("one.png")));
        Assert.False(File.Exists(r.PathOf("two.png")));
        Assert.True(r.P.Unsaved);
        // Another drawing started meanwhile: the save says nothing of it.
        var second = r.P.SavePicture(r.PathOf("three.png"));
        r.Press("New");
        await second;
        Assert.True(File.Exists(r.PathOf("three.png")));
        Assert.False(r.P.NoteText.IsVisible);
        Assert.False(r.P.Unsaved);
    }

    [AvaloniaFact]
    public async Task AFileReadAfterThePageWasLeftTouchesNothing()
    {
        using var r = new DrawWorldRun();
        string file = r.PathOf("isle.png"), gray = r.PathOf("gray.png"), bad = r.PathOf("notes.png");
        await r.P.SavePicture(file);
        await File.WriteAllBytesAsync(gray, Flat(0.5f), TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(bad, "not a picture", TestContext.Current.CancellationToken);
        var map = r.Map;
        var picture = r.P.OpenPicture(file);
        var notes = r.P.OpenPicture(bad);
        var heightmap = r.P.OpenHeightmap(gray);
        r.Leave();
        Assert.False(await picture);
        Assert.False(await notes);
        await heightmap;
        Assert.Same(map, r.Map);
        Assert.Equal("Saved isle.png.", r.P.NoteText.Text);
    }
}
