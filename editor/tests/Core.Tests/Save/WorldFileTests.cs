using TerrainEditor.Save;
using Xunit;

namespace WorldEditor.Tests;

/// <summary>
/// The world file written again with other keys: everything else in it stays byte for byte, a world generation mod's
/// header and what follows the package included; a damaged file and an older game's are refused.
/// </summary>
public sealed class WorldFileTests : IDisposable
{
    /// <summary>The file under test, in a folder of its own.</summary>
    private readonly string _path = Path.Combine(Directory.CreateTempSubdirectory("vwe-worldfile-").FullName, "_main.1.fwl2");

    /// <summary>Deletes the folder.</summary>
    public void Dispose() => Directory.Delete(Path.GetDirectoryName(_path)!, recursive: true);

    /// <summary>The bytes of the file.</summary>
    private byte[] Bytes => File.ReadAllBytes(_path);

    [Fact]
    public void TheSameKeysGiveTheSameFile()
    {
        WorldFileHead.Write(_path, WorldVersion.Latest, ["playerdamage 85", "Mod_World 12.5", "nomap"]);

        Assert.Equal(Bytes, WorldFile.WithKeys(Bytes, ["playerdamage 85", "Mod_World 12.5", "nomap"]));
    }

    [Fact]
    public void OtherKeysGiveTheFileTheGameWouldWrite()
    {
        WorldFileHead.Write(_path, WorldVersion.Latest, ["playerdamage 85", "nomap"]);
        byte[] before = Bytes;
        WorldFileHead.Write(_path, WorldVersion.Latest, ["eventrate 0", "é_mod", "nomap"]);

        Assert.Equal(Bytes, WorldFile.WithKeys(before, ["eventrate 0", "é_mod", "nomap"]));
    }

    [Fact]
    public void AModsHeaderAndWhatFollowsThePackageStay()
    {
        WorldFileHead.WriteWorldhalla(_path, "made.up", [1, 2, 3], own: [9, 8]);
        byte[] file = [.. Bytes, 7, 7, 7];

        byte[] with = WorldFile.WithKeys(file, ["nomap"]);

        var (was, now) = (WorldFile.Split(file), WorldFile.Split(with));
        Assert.Equal(["nomap"], now.Keys);
        Assert.Equal(was.Before, now.Before);
        Assert.Equal(was.After, now.After);
        Assert.Equal([7, 7, 7], now.Rest);
        // Taken away again: the very file.
        Assert.Equal(file, WorldFile.WithKeys(with, []));
    }

    [Fact]
    public void AnOlderGamesFileWithoutKeysIsRefused()
    {
        WorldFileHead.Write(_path, 31, []);

        Assert.Throws<InvalidDataException>(() => WorldFile.WithKeys(Bytes, ["nomap"]));
    }

    [Fact]
    public void ADamagedFileIsRefused()
    {
        WorldFileHead.Write(_path, WorldVersion.Latest, ["nomap"]);

        // Cut in the middle of its package.
        Assert.ThrowsAny<Exception>(() => WorldFile.Split(Bytes[..20]));
        Assert.ThrowsAny<Exception>(() => WorldFile.Split([]));
    }
}
