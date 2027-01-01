using TerrainEditor.App;
using Xunit;

namespace WorldEditor.Tests;

/// <summary>
/// SafeFile: a file written through a temporary file of its own and moved over the old one; not over a file there
/// already when asked not to, with nothing left behind; writers of the same file at once each write it whole.
/// </summary>
public class SafeFileTests
{
    [Fact]
    public void AFileThereAlreadyIsLeftWhenNotOverwriting()
    {
        string dir = Path.Combine(Path.GetTempPath(), "vwe-safefile-" + Guid.NewGuid().ToString("N")[..8]);
        string path = Path.Combine(dir, "kept.txt");
        try
        {
            SafeFile.WriteAllText(path, "first", overwrite: false);
            Assert.Equal("first", File.ReadAllText(path));
            Assert.Throws<IOException>(() => SafeFile.WriteAllText(path, "second", overwrite: false));
            Assert.Equal("first", File.ReadAllText(path));
            Assert.Empty(Directory.GetFiles(Path.GetDirectoryName(path)!, "*.tmp"));
            SafeFile.WriteAllText(path, "third");
            Assert.Equal("third", File.ReadAllText(path));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void APairWithoutACompanionRemovesTheOldOne()
    {
        string dir = Path.Combine(Path.GetTempPath(), "vwe-safefile-" + Guid.NewGuid().ToString("N")[..8]);
        string path = Path.Combine(dir, "map.png");
        string companion = Path.Combine(dir, "map-heights.png");
        try
        {
            SafeFile.WritePair(path, [1], companion, [2]);
            SafeFile.WritePair(path, [3], companion, null);

            Assert.Equal([3], File.ReadAllBytes(path));
            Assert.False(File.Exists(companion));
            Assert.Equal([path], Directory.GetFiles(dir));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void APairThatCannotBeWrittenWholeLeavesTheOldPair()
    {
        string dir = Path.Combine(Path.GetTempPath(), "vwe-safefile-" + Guid.NewGuid().ToString("N")[..8]);
        string path = Path.Combine(dir, "map.png");
        string companion = Path.Combine(dir, "map-heights.png");
        try
        {
            Directory.CreateDirectory(dir);
            File.WriteAllBytes(path, [1]);
            // A folder where the companion goes: the picture is replaced first, then the companion's move fails.
            Directory.CreateDirectory(companion);

            // Linux says IOException; Windows refuses a move onto a folder as access denied.
            var ex = Assert.ThrowsAny<Exception>(() => SafeFile.WritePair(path, [3], companion, [4]));
            Assert.True(ex is IOException or UnauthorizedAccessException, ex.ToString());

            Assert.Equal([1], File.ReadAllBytes(path));
            Assert.Equal([path], Directory.GetFiles(dir));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void WritersOfTheSameFileAtOnceEachWriteItWhole()
    {
        string dir = Path.Combine(Path.GetTempPath(), "vwe-safefile-" + Guid.NewGuid().ToString("N")[..8]);
        string path = Path.Combine(dir, "shared.txt");
        string[] texts = [.. Enumerable.Range(0, 32).Select(i => new string((char)('a' + (i % 26)), 4096 + i))];
        try
        {
            // With one fixed temporary name, a writer deleted or moved another's half-written file.
            Parallel.ForEach(texts, text => SafeFile.WriteAllText(path, text));

            Assert.Contains(File.ReadAllText(path), texts);
            Assert.Empty(Directory.GetFiles(dir, "*.tmp"));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void APairThatWasNotThereIsNotLeftHalfWritten()
    {
        string dir = Path.Combine(Path.GetTempPath(), "vwe-safefile-" + Guid.NewGuid().ToString("N")[..8]);
        string path = Path.Combine(dir, "map.png");
        string companion = Path.Combine(dir, "map-heights.png");
        try
        {
            // The picture is new; a folder where its companion goes stops the second move.
            Directory.CreateDirectory(companion);

            var ex = Assert.ThrowsAny<Exception>(() => SafeFile.WritePair(path, [3], companion, [4]));
            Assert.True(ex is IOException or UnauthorizedAccessException, ex.ToString());

            Assert.Empty(Directory.GetFiles(dir));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void AFileThatCannotBePutBackIsSaidInTheLog()
    {
        string dir = Path.Combine(Path.GetTempPath(), "vwe-safefile-" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            string backup = Path.Combine(dir, "map.png.bak"), path = Path.Combine(dir, "map.png");
            Directory.CreateDirectory(path);
            File.WriteAllBytes(backup, [1]);
            using var log = Log.Listen();

            Assert.False(PrivateMember.Call<bool>(typeof(SafeFile), "PutBack", null, path, backup));

            Assert.Contains(log.Lines, l => l.Contains("putting map.png back after a failed save", StringComparison.Ordinal));
            Assert.Equal([1], File.ReadAllBytes(backup));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void AFileWrittenAsItIsMadeReplacesTheOldOneOnlyOnceWhole()
    {
        string dir = Directory.CreateTempSubdirectory("vwe-safefile-").FullName;
        try
        {
            string path = Path.Combine(dir, "model.glb");
            SafeFile.Write(path, to => to.Write([1, 2, 3]));
            Assert.Throws<InvalidDataException>(() => SafeFile.Write(path, to =>
            {
                to.WriteByte(9);
                throw new InvalidDataException("half way");
            }));
            Assert.Equal([1, 2, 3], File.ReadAllBytes(path));
            Assert.Single(Directory.GetFiles(dir));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }
}
