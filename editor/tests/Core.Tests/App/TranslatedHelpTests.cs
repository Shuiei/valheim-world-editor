using System.IO.Compression;
using System.Text;
using TerrainEditor.App;
using Xunit;

namespace WorldEditor.Tests;

/// <summary>
/// The translated Help's folders next to the program: a language's zip unpacked into its own, in place of the one there or
/// not at all, a folder put there by hand taken the same, and removed.
/// </summary>
[Collection("DataDir")]
public sealed class TranslatedHelpTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("vwe-help-").FullName;
    private readonly string? _before = TranslatedHelp.FolderOverride;

    public TranslatedHelpTests() => TranslatedHelp.FolderOverride = Lang;

    /// <summary>The folder of the languages' folders.</summary>
    private string Lang => Path.Combine(_dir, "lang");

    /// <inheritdoc/>
    public void Dispose()
    {
        TranslatedHelp.FolderOverride = _before;
        Directory.Delete(_dir, true);
    }

    /// <summary>A zip of these files, each with its text.</summary>
    private static byte[] Zip(params (string Path, string Text)[] files)
    {
        using var bytes = new MemoryStream();
        using (var zip = new ZipArchive(bytes, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var (path, text) in files)
            {
                using var to = zip.CreateEntry(path).Open();
                to.Write(Encoding.UTF8.GetBytes(text));
            }
        }
        return bytes.ToArray();
    }

    /// <summary>The French Help of a version.</summary>
    private static byte[] French(string version) => Zip(("fr/", ""), ("fr/README.md", "# Aide " + version), ("fr/images/map.webp", "picture"), ("fr/version.txt", version + "\n"));

    /// <summary>Installs a language's Help from this zip.</summary>
    private static Task Install(byte[] zip, string code = "fr", CancellationToken cancel = default) => TranslatedHelp.Install(
        new TranslatedHelpFile(code, ReleaseAnswers.File("help.zip", zip)),
        async (_, to, progress, stop) =>
        {
            await File.WriteAllBytesAsync(to, zip, stop);
            progress?.Report(zip.Length);
        },
        null,
        cancel);

    [Fact]
    public async Task ADownloadedHelpTakesTheWholePlaceOfTheOneBefore()
    {
        Assert.Empty(TranslatedHelp.Installed());
        await Install(French("1.0.0"), cancel: TestContext.Current.CancellationToken);
        Assert.Equal(["fr"], TranslatedHelp.Installed());
        Assert.Equal("1.0.0", TranslatedHelp.VersionOf("fr"));
        await File.WriteAllTextAsync(Path.Combine(Lang, "fr", "old.md"), "gone", TestContext.Current.CancellationToken);

        await Install(French("1.1.0"), cancel: TestContext.Current.CancellationToken);
        Assert.Equal("1.1.0", TranslatedHelp.VersionOf("fr"));
        Assert.Equal("picture", await File.ReadAllTextAsync(Path.Combine(Lang, "fr", "images", "map.webp"), TestContext.Current.CancellationToken));
        Assert.False(File.Exists(Path.Combine(Lang, "fr", "old.md")));
        // Neither the zip nor what it was prepared in is left.
        Assert.Equal([Path.Combine(Lang, "fr")], Directory.GetFileSystemEntries(Lang));
    }

    [Fact]
    public async Task AFailedOrCancelledDownloadLeavesTheHelpAsItWas()
    {
        await Install(French("1.0.0"), cancel: TestContext.Current.CancellationToken);
        var file = new TranslatedHelpFile("fr", ReleaseAnswers.File("help.zip", []));
        await Assert.ThrowsAsync<ReleaseFileException>(() => TranslatedHelp.Install(file, (_, _, _, _) => throw new ReleaseFileException(ReleaseFileTrouble.Offline, "gone"), null, TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<ReleaseFileException>(() => Install([1, 2, 3], cancel: TestContext.Current.CancellationToken));
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Install(French("1.1.0"), cancel: cancelled.Token));
        Assert.Equal("1.0.0", TranslatedHelp.VersionOf("fr"));
        Assert.Equal([Path.Combine(Lang, "fr")], Directory.GetFileSystemEntries(Lang));
    }

    [Theory]
    [InlineData("fr/../../out.md")]
    [InlineData("../out.md")]
    [InlineData("/out.md")]
    [InlineData("out.md")]
    [InlineData("de/map.md")]
    [InlineData("fr/..\\out.md")]
    [InlineData("fr/C:out.md")]
    [InlineData("fr/images//map.webp")]
    [InlineData("fr/nul.md")]
    [InlineData("fr/map.")]
    public async Task AFileOutOfTheLanguagesFolderIsRefused(string path)
    {
        byte[] zip = Zip(("fr/README.md", "# Aide"), (path, "out"));
        var ex = await Assert.ThrowsAsync<ReleaseFileException>(() => Install(zip, cancel: TestContext.Current.CancellationToken));
        Assert.Equal(ReleaseFileTrouble.Damaged, ex.Trouble);
        // Nothing of it stays, not even the folder made for it.
        Assert.Empty(Directory.GetFileSystemEntries(_dir));
    }

    [Fact]
    public async Task AZipThatIsNoHelpOrTooBigIsRefused()
    {
        await Assert.ThrowsAsync<ReleaseFileException>(() => Install(Zip(("fr/map.md", "# Carte")), cancel: TestContext.Current.CancellationToken));
        var many = Enumerable.Range(0, TranslatedHelp.MostFiles + 1).Select(i => ($"fr/{i}.md", "")).ToArray();
        await Assert.ThrowsAsync<ReleaseFileException>(() => Install(Zip(many), cancel: TestContext.Current.CancellationToken));
        string zip = Path.Combine(_dir, "big.zip");
        await File.WriteAllBytesAsync(zip, Zip(("fr/README.md", new string('a', 1000)), ("fr/map.md", new string('b', 1000))), TestContext.Current.CancellationToken);
        TranslatedHelp.Unpack(zip, "fr", Path.Combine(_dir, "fits"), CancellationToken.None, most: 2000);
        Assert.Throws<ReleaseFileException>(() => TranslatedHelp.Unpack(zip, "fr", Path.Combine(_dir, "not"), CancellationToken.None, most: 1999));
    }

    [Fact]
    public async Task AFolderThatCannotBeWrittenInIsNamed()
    {
        // A file in the folder's place: nobody can write in it, whatever their rights.
        await File.WriteAllTextAsync(Lang, "", TestContext.Current.CancellationToken);
        var ex = await Assert.ThrowsAsync<IOException>(() => Install(French("1.0.0"), cancel: TestContext.Current.CancellationToken));
        Assert.Contains(Lang, ex.Message);
        Assert.Equal([Lang], Directory.GetFileSystemEntries(_dir));
        Assert.Empty(TranslatedHelp.Installed());
    }

    [Fact]
    public async Task AFolderPutThereByHandIsTheSame()
    {
        Directory.CreateDirectory(Path.Combine(Lang, "pt-BR"));
        await File.WriteAllTextAsync(Path.Combine(Lang, "pt-BR", "README.md"), "# Ajuda", TestContext.Current.CancellationToken);
        // Its first page deleted, the version file tells it; a folder with neither, or with no language's name, is none.
        Directory.CreateDirectory(Path.Combine(Lang, "de"));
        await File.WriteAllTextAsync(Path.Combine(Lang, "de", "version.txt"), " 1.0.0 \r\n", TestContext.Current.CancellationToken);
        Directory.CreateDirectory(Path.Combine(Lang, "es"));
        Directory.CreateDirectory(Path.Combine(Lang, "my notes"));
        await File.WriteAllTextAsync(Path.Combine(Lang, "my notes", "README.md"), "", TestContext.Current.CancellationToken);
        Assert.Equal(["de", "pt-BR"], TranslatedHelp.Installed());
        Assert.Null(TranslatedHelp.VersionOf("pt-BR"));
        Assert.Equal("1.0.0", TranslatedHelp.VersionOf("de"));
        Assert.False(TranslatedHelp.IsInstalled("../lang/de"));
        Assert.Null(TranslatedHelp.VersionOf("../lang/de"));
    }

    [Fact]
    public async Task RemovingTheLastLanguageRemovesTheFolder()
    {
        await Install(French("1.0.0"), cancel: TestContext.Current.CancellationToken);
        Directory.CreateDirectory(Path.Combine(Lang, "de"));
        TranslatedHelp.Remove("fr");
        Assert.Equal([Path.Combine(Lang, "de")], Directory.GetFileSystemEntries(Lang));
        // Not there any more: nothing to do, and nothing out of the folder is touched.
        TranslatedHelp.Remove("fr");
        TranslatedHelp.Remove("..");
        TranslatedHelp.Remove("de");
        Assert.False(Directory.Exists(Lang));
        Assert.True(Directory.Exists(_dir));
    }

    [Fact]
    public void ALanguageThatCannotBeRemovedOrReadIsSaid()
    {
        if (OperatingSystem.IsWindows())
        {
            Assert.Skip("Unix permissions");
            return;
        }
        Assert.SkipWhen(Environment.IsPrivilegedProcess, "root may delete anything");
        Directory.CreateDirectory(Lang);
        string locked = LockedFolders.Make(Lang);
        string french = Path.Combine(Lang, "fr");
        Directory.Move(locked, french);
        try
        {
            var ex = Assert.Throws<IOException>(() => TranslatedHelp.Remove("fr"));
            Assert.Contains(french, ex.Message);
        }
        finally
        {
            LockedFolders.Unlock(french);
        }
    }

    [Fact]
    public void WhatAClosedEditorLeftBehindIsDeletedAfterADay()
    {
        TranslatedHelp.Tidy();
        string left = Path.Combine(Lang, ".new-1234"), now = Path.Combine(Lang, ".new-5678");
        Directory.CreateDirectory(left);
        Directory.CreateDirectory(now);
        Directory.SetLastWriteTimeUtc(left, DateTime.UtcNow.AddDays(-2));
        Assert.Empty(TranslatedHelp.Installed());
        TranslatedHelp.Tidy();
        Assert.Equal([now], Directory.GetFileSystemEntries(Lang));
        Directory.SetLastWriteTimeUtc(now, DateTime.UtcNow.AddDays(-2));
        TranslatedHelp.Tidy();
        Assert.False(Directory.Exists(Lang));
    }

    [Fact]
    public void TheReleasesListNamesEachLanguagesFile()
    {
        string sha = new('a', 64);
        Assert.Empty(TranslatedHelp.Listed("", "1.2.3"));
        Assert.Equal(
            [
                new TranslatedHelpFile("fr", new ReleaseFile("1.2.3", "ValheimWorldEditor-v1.2.3-help-fr.zip", 12, sha)),
                new TranslatedHelpFile("pt-BR", new ReleaseFile("1.2.3", "ValheimWorldEditor-v1.2.3-help-pt-BR.zip", 34, sha)),
            ],
            TranslatedHelp.Listed($"fr 12 {sha}\npt-BR 34 {sha}\n", "1.2.3"));
        foreach (string line in new[] { "fr 12", $"fr -1 {sha}", $"../x 12 {sha}", $"fr 12 {sha}a" })
        {
            Assert.Throws<InvalidDataException>(() => TranslatedHelp.Listed(line, "1.2.3"));
        }
    }

    [Fact]
    public void TheFolderIsNextToTheProgram()
    {
        TranslatedHelp.FolderOverride = null;
        Assert.Equal(BesideProgram.Folders(AppContext.BaseDirectory, "lang")[^1], TranslatedHelp.Folder);
    }
}
