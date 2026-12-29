using TerrainEditor.App;
using Xunit;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// The Place tool's memory in the data folder: read back from there, and never written over when it is there and cannot be
/// read. Alone (DataDir): it points the data folder at one of its own.
/// </summary>
[Collection("DataDir")]
public sealed class PlaceMemoryUnreadTests : IDisposable
{
    private readonly string? _was = PlaceMemory.PathOverride, _data = AppSettings.DataDirOverride;
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "vwe-placemem-" + Guid.NewGuid().ToString("N")[..8]);

    public PlaceMemoryUnreadTests()
    {
        Directory.CreateDirectory(_dir);
        AppSettings.DataDirOverride = _dir;
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        PlaceMemory.PathOverride = _was;
        AppSettings.DataDirOverride = _data;
        Directory.Delete(_dir, recursive: true);
    }

    [Fact]
    public void ItIsKeptInTheDataFolderUnlessToldElsewhere()
    {
        string file = Path.Combine(_dir, "place.json"), other = Path.Combine(_dir, "other.json");
        PlaceMemory.PathOverride = null;
        PlaceMemory.Load().NoteRecent(["Oak1"]);
        Assert.True(File.Exists(file));
        Assert.Equal(["Oak1"], PlaceMemory.Load().Recent);
        PlaceMemory.PathOverride = other;
        Assert.Empty(PlaceMemory.Load().Recent);
        PlaceMemory.Load().ToggleFavourite("Beech1");
        Assert.Equal(["Beech1"], PlaceMemory.Load().Favourites);
        PlaceMemory.PathOverride = null;
        Assert.Empty(PlaceMemory.Load().Favourites);
    }

    [Fact]
    public void OneThatCannotBeReadIsNotWrittenOver()
    {
        // A folder in its place: there, and not readable as a file.
        string file = Path.Combine(_dir, "place.json");
        PlaceMemory.PathOverride = file;
        Directory.CreateDirectory(file);
        var m = PlaceMemory.Load();
        Assert.Empty(m.Recent);
        // Readable again by the time it would save: what is there stays.
        Directory.Delete(file);
        File.WriteAllText(file, """{"Recent": ["Oak1"]}""");
        m.NoteRecent(["Beech1"]);
        Assert.Equal(["Beech1"], m.Recent);
        Assert.Equal(["Oak1"], PlaceMemory.Load().Recent);
    }
}
