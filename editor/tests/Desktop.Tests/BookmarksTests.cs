using Xunit;
using Bookmark = TerrainEditor.Desktop.Bookmarks.Bookmark;
using Trouble = TerrainEditor.Desktop.PerWorldFile<TerrainEditor.Desktop.Bookmarks.Bookmark>.Trouble;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// The bookmarks' file: each world's own list, read back as it was kept; a damaged file put aside and said, one that
/// cannot be read left as it is.
/// </summary>
[Collection("Bookmarks")]
public sealed class BookmarksTests : BookmarksFolder
{
    private static readonly Bookmark Camp = new("Camp", 812, null, -260);
    private static readonly Bookmark Tower = new("Tower", -40.5f, 36.25f, 12.75f, new(0.8f, 0.9f, 60));

    private static List<Bookmark> Read(string world, Trouble expected = Trouble.None)
    {
        var list = Bookmarks.For(world, out var trouble);
        Assert.Equal(expected, trouble);
        return list;
    }

    [Fact]
    public void EachWorldHasItsOwnReadBackAsKept()
    {
        Assert.Empty(Read("Midgard"));
        Assert.True(Bookmarks.Add("Midgard", Camp));
        Assert.True(Bookmarks.Add("Midgard", Tower));
        Assert.True(Bookmarks.Add("Asgard", Camp));

        Assert.Equal([Camp, Tower], Read("Midgard"));
        Assert.Equal([Camp], Read("Asgard"));
        // Written through a temporary file, which is gone.
        Assert.Equal([FilePath], Directory.GetFiles(Folder));
    }

    [Fact]
    public void NamesMayRepeatAndOneIsRenamedAndDeletedAlone()
    {
        var other = Camp with { X = 5 };
        Assert.True(Bookmarks.Add("Midgard", Camp) && Bookmarks.Add("Midgard", other) && Bookmarks.Add("Midgard", Tower));

        Assert.True(Bookmarks.Rename("Midgard", other, "Old camp"));
        Assert.Equal([Camp, other with { Name = "Old camp" }, Tower], Read("Midgard"));

        Assert.True(Bookmarks.Delete("Midgard", Camp));
        Assert.Equal(["Old camp", "Tower"], Read("Midgard").Select(b => b.Name));
        // Gone already, as when another editor deleted it: nothing changes.
        Assert.True(Bookmarks.Delete("Midgard", Camp));
        Assert.True(Bookmarks.Rename("Midgard", Camp, "Back"));
        Assert.Equal(["Old camp", "Tower"], Read("Midgard").Select(b => b.Name));
    }

    [Fact]
    public void AWorldsLastBookmarkDeletedLeavesNoEmptyList()
    {
        Assert.True(Bookmarks.Add("Midgard", Camp) && Bookmarks.Delete("Midgard", Camp));
        Assert.Equal("{}", File.ReadAllText(FilePath));
    }

    [Fact]
    public void ADamagedFileIsPutAsideAndSaidUntilTheNextWrite()
    {
        File.WriteAllText(FilePath, "{ \"Midgard\": [ {");

        Assert.Empty(Read("Midgard", Trouble.PutAside));
        Assert.Equal("{ \"Midgard\": [ {", File.ReadAllText(FilePath + ".bad"));

        Assert.True(Bookmarks.Add("Midgard", Camp));
        Assert.Equal([Camp], Read("Midgard"));
        Assert.Equal("{ \"Midgard\": [ {", File.ReadAllText(FilePath + ".bad"));
    }

    [Fact]
    public void ADamagedFileThatCannotBePutAsideIsNotWrittenOver()
    {
        File.WriteAllText(FilePath, "[1, 2]");
        Directory.CreateDirectory(FilePath + ".bad");

        Assert.Empty(Read("Midgard", Trouble.Unread));
        Assert.False(Bookmarks.Add("Midgard", Camp));
        Assert.Equal("[1, 2]", File.ReadAllText(FilePath));
    }

    [Fact]
    public void AFileThatCannotBeReadIsSaidAndNothingIsKept()
    {
        MakeUnreadable();

        Assert.Empty(Read("Midgard", Trouble.Unread));
        Assert.False(Bookmarks.Add("Midgard", Camp));
        Assert.False(Bookmarks.Rename("Midgard", Camp, "x"));
        Assert.False(Bookmarks.Delete("Midgard", Camp));
    }

    [Fact]
    public void AFileThatCannotBeWrittenKeepsNothing()
    {
        // A file where the folder goes.
        File.WriteAllText(FilePath, "");
        Bookmarks.PathOverride = Path.Combine(FilePath, "bookmarks.json");
        Assert.False(Bookmarks.Add("Midgard", Camp));
        Assert.Equal("", File.ReadAllText(FilePath));
    }

    [Theory]
    [InlineData("null")]
    [InlineData("""{"Midgard":null}""")]
    [InlineData("""{"Midgard":[null,{"Name":null,"X":1,"Z":2}]}""")]
    public void AHandEditedFilesNullsAreLeftOut(string json)
    {
        File.WriteAllText(FilePath, json);
        Assert.Empty(Read("Midgard"));
    }
}
