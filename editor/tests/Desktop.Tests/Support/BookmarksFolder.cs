using Xunit;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// Points the bookmarks' file at a test's own, not there yet, and puts the old path back when the test is done.
/// </summary>
public abstract class BookmarksFolder : IDisposable
{
    private readonly string? _old = Bookmarks.PathOverride;

    /// <summary>The test's folder.</summary>
    protected string Folder { get; } = Directory.CreateTempSubdirectory("vwe-bookmarks-").FullName;

    /// <summary>The bookmarks' file in it.</summary>
    protected string FilePath { get; }

    /// <summary>Makes the test's folder and points the bookmarks at their file there.</summary>
    protected BookmarksFolder()
    {
        FilePath = Path.Combine(Folder, "bookmarks.json");
        Bookmarks.PathOverride = FilePath;
    }

    /// <summary>The file replaced by a folder: it cannot be read, nor written over.</summary>
    protected void MakeUnreadable()
    {
        File.Delete(FilePath);
        Directory.CreateDirectory(FilePath);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        GC.SuppressFinalize(this);
        Bookmarks.PathOverride = _old;
        Directory.Delete(Folder, true);
    }
}

/// <summary>
/// Runs the bookmarks' tests one at a time: they share the file's path.
/// </summary>
[CollectionDefinition("Bookmarks", DisableParallelization = true)]
public sealed class BookmarksGroup
{
}
