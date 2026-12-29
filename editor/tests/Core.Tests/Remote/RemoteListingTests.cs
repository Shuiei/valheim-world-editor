using TerrainEditor.Save;
using Xunit;

namespace WorldEditor.Tests;

/// <summary>What is taken from a server's folder (RemoteListing) and where its worlds are looked for (RemoteFolders): its names are not to be trusted.</summary>
public sealed class RemoteListingTests
{
    private static RemoteEntry Entry(string name, RemoteKind kind = RemoteKind.File) => new(name, kind, 1, default);

    [Theory]
    [InlineData("_main.3.ok", true)]
    [InlineData("_main.0.chunks", true)]
    [InlineData("20_1f__1_2.chunk", true)]
    [InlineData("_main.03.ok", false)]
    [InlineData("_main.3.ok\n", false)]
    [InlineData("_main.99999999999.ok", false)]
    [InlineData("_main.3.exe", false)]
    [InlineData("../_main.3.ok", false)]
    [InlineData("a/20_1f__1_2.chunk", false)]
    [InlineData("..\\20_1f__1_2.chunk", false)]
    [InlineData("20_1F__1_2.chunk", false)]
    [InlineData("server-copy.json", false)]
    [InlineData("..", false)]
    [InlineData("", false)]
    public void OnlyASavesFileNamesAreTaken(string name, bool taken)
    {
        Assert.Equal(taken, RemoteListing.IsSaveFile(name));
        Assert.Equal(taken ? 1 : 0, new RemoteListing([Entry(name)]).Files.Count);
    }

    [Theory]
    [InlineData(RemoteKind.Other)]
    [InlineData(RemoteKind.Folder)]
    public void ASaveFileThatIsALinkOrAFolderIsRefused(RemoteKind kind) =>
        Assert.Throws<RemoteException>(() => new RemoteListing([Entry("20_1f__1_2.chunk", kind)]));

    [Fact]
    public void TheNewestSaveWithItsIndexAndItsMarkerIsTheServers()
    {
        var list = new RemoteListing([Entry("_main.3.chunks"), Entry("_main.3.ok"), Entry("_main.4.ok"), Entry("_main.5.chunks"), Entry("vwe-upload._main.9.ok"), Entry("vwe-upload.../x")]);
        Assert.Equal(3, list.Committed);
        Assert.Equal("vwe-upload._main.9.ok", Assert.Single(list.Unfinished).Key);
        Assert.Equal(-1, new RemoteListing([]).Committed);
    }

    [Fact]
    public void AnIndexThatIsNoIndexIsRefused()
    {
        Assert.ThrowsAny<IOException>(() => RemoteListing.Needed(3, [1, 2, 3]));
        // More entries than the file holds.
        Assert.ThrowsAny<Exception>(() => RemoteListing.Needed(3, [1, 0, 0, 0, 0, 0, 255, 255, 255, 127]));
    }

    [Fact]
    public void TheNextVersionOfAChunkFile()
    {
        Assert.Equal("20_1f__1_3.chunk", RemoteListing.NextVersion("20_1f__1_2.chunk"));
        Assert.Null(RemoteListing.NextVersion("20_1f__1_4294967295.chunk"));
        Assert.Null(RemoteListing.NextVersion("_main.3.ok"));
    }

    [Fact]
    public void TheWorldsAreFoundHoweverDeepWithoutTheGamesBackups()
    {
        using var server = new StandInServer();
        string saves = Path.GetDirectoryName(server.World)!;
        TempWorld.CopyDir(server.World, Path.Combine(saves, "CITest_backup_auto-20260101"));
        TempWorld.CopyDir(server.World, Path.Combine(server.Root, "BepInEx", "Hidden"));
        Directory.CreateDirectory(Path.Combine(saves, "Empty"));
        using var files = server.Connect();
        var found = Assert.Single(RemoteFolders.Find(files, null));
        Assert.Equal((StandInServer.Folder, "CITest"), (found.Path, found.Name));
        Assert.Equal(StandInServer.Folder, Assert.Single(RemoteFolders.Find(files, StandInServer.Folder + "/")).Path);
        Assert.Equal(StandInServer.Folder, Assert.Single(RemoteFolders.Find(files, " /data/worlds_local ")).Path);
        Assert.Empty(RemoteFolders.Find(files, StandInServer.Folder[..^7] + "/Empty"));
        Assert.Throws<RemoteException>(() => RemoteFolders.Find(files, "/nowhere"));
    }
}
