using System.Diagnostics;
using System.IO.Compression;
using System.Security.Cryptography;
using TerrainEditor.App;
using Xunit;

namespace WorldEditor.Tests;

/// <summary>
/// The editor's update: the package's files take the place of the editor's, and only theirs; whatever fails before or
/// during it leaves the editor as it was. The packages are made here, with small files for programs.
/// </summary>
public sealed class EditorUpdateTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("vwe-update-").FullName;

    /// <summary>The folder the editor updated is in.</summary>
    private readonly string _editor;

    /// <summary>An editor of version 1.0.0, with an add-on and a file of the user's.</summary>
    public EditorUpdateTests()
    {
        _editor = Path.Combine(_dir, "editor");
        Put(_editor, (EditorUpdate.ProgramName, "old program"), ("README.txt", "old readme"), ("addons/README.txt", "old addons"), ("addons/Mine/worldeditor.json", "mine"), ("lang/fr/README.md", "aide"), ("notes.txt", "notes"));
    }

    /// <inheritdoc/>
    public void Dispose() => Directory.Delete(_dir, true);

    /// <summary>Writes files in a folder.</summary>
    private static void Put(string folder, params (string Name, string Text)[] files)
    {
        foreach (var (name, text) in files)
        {
            string file = Path.Combine(folder, name);
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllText(file, text);
        }
    }

    /// <summary>The files in a folder, with their text, by their path.</summary>
    private static Dictionary<string, string> Files(string folder) => Directory.GetFiles(folder, "*", SearchOption.AllDirectories)
        .ToDictionary(f => Path.GetRelativePath(folder, f).Replace('\\', '/'), File.ReadAllText);

    /// <summary>This system's package of version 1.1.0, holding these files.</summary>
    private async Task<string> Package(params (string Name, string Text)[] files)
    {
        string made = Path.Combine(_dir, "made"), package = Path.Combine(_dir, EditorUpdate.PackageName("1.1.0")!);
        Put(Path.Combine(made, "ValheimWorldEditor"), files);
        if (OperatingSystem.IsWindows())
        {
            await ZipFile.CreateFromDirectoryAsync(made, package, TestContext.Current.CancellationToken);
        }
        else
        {
            await EditorUpdate.Output("/usr/bin/tar", ["-cJf", package, "-C", made, "ValheimWorldEditor"], TimeSpan.FromMinutes(1), TestContext.Current.CancellationToken);
        }
        return package;
    }

    /// <summary>The usual package.</summary>
    private Task<string> Package() => Package((EditorUpdate.ProgramName, "new program"), ("README.txt", "new readme"), ("addons/README.txt", "new addons"), ("Mod/plugins/mod.dll", "mod"));

    /// <summary>An update of the editor from a package on this disk.</summary>
    /// <param name="package">The package.</param>
    /// <param name="says">The version its program says.</param>
    private EditorUpdate From(string package, string says = "1.1.0") => new(_editor,
        async (version, name, cancel) =>
        {
            Assert.Equal(Path.GetFileName(package), name);
            byte[] bytes = await File.ReadAllBytesAsync(package, cancel);
            return new ReleaseFile(version, name, bytes.Length, Convert.ToHexStringLower(SHA256.HashData(bytes)));
        },
        (file, to, progress, _) =>
        {
            progress!.Report(file.Size / 2);
            File.Copy(package, to);
            progress.Report(file.Size);
            return Task.CompletedTask;
        })
    { SaysVersion = (program, _) => Task.FromResult(File.ReadAllText(program) == "new program" ? says : "none") };

    /// <summary>What an update tells, as it tells it.</summary>
    private sealed class Told : List<UpdateProgress>, IProgress<UpdateProgress>
    {
        /// <inheritdoc/>
        public void Report(UpdateProgress value) => Add(value);
    }

    [Fact]
    public async Task ThePackagesFilesTakeTheirPlacesAndTheUsersStay()
    {
        var told = new Told();
        await From(await Package()).Install("1.1.0", told, TestContext.Current.CancellationToken);
        long size = told[0].Size;
        Assert.Equal([new UpdateProgress(0, size), new UpdateProgress(size / 2, size), new UpdateProgress(size, size)], told);
        var files = Files(_editor);
        Assert.Equal(["new program", "new readme", "new addons", "mod", "mine", "aide", "notes"],
            new[] { EditorUpdate.ProgramName, "README.txt", "addons/README.txt", "Mod/plugins/mod.dll", "addons/Mine/worldeditor.json", "lang/fr/README.md", "notes.txt" }.Select(f => files[f]));

        // The old files wait beside it, until the new version starts.
        string left = Assert.Single(Directory.GetDirectories(_editor, ".update-*"));
        Assert.Equal("old program", File.ReadAllText(Path.Combine(left, EditorUpdate.Before, EditorUpdate.ProgramName)));
        EditorUpdate.Tidy(_editor);
        Assert.Empty(Directory.GetDirectories(_editor, ".update-*"));
        Assert.Equal(7, Files(_editor).Count);
    }

    [Theory]
    [InlineData("1.0.9")]
    [InlineData("")]
    public async Task AProgramThatSaysAnotherVersionIsNotPutInPlace(string says)
    {
        var before = Files(_editor);
        var update = From(await Package(), says);
        var ex = await Assert.ThrowsAsync<EditorUpdateException>(() => update.Install("1.1.0", null, TestContext.Current.CancellationToken));
        Assert.False(ex.Halfway);
        Assert.Contains($"\"{says}\"", ex.Message);
        Assert.Equal(before, Files(_editor));
    }

    [Fact]
    public async Task ADownloadThatFailsChangesNothing()
    {
        var before = Files(_editor);
        var update = new EditorUpdate(_editor, (v, n, _) => Task.FromResult(new ReleaseFile(v, n, 5, "")), (_, _, _, _) => throw new ReleaseFileException(ReleaseFileTrouble.Offline, "no route"));
        Assert.Contains("no route", (await Assert.ThrowsAsync<EditorUpdateException>(() => update.Install("1.1.0", null, TestContext.Current.CancellationToken))).Message);
        Assert.Equal(before, Files(_editor));
        Assert.Empty(Directory.GetDirectories(_editor, ".update-*"));
    }

    [Fact]
    public async Task APackageThatCannotBeUnpackedChangesNothing()
    {
        var before = Files(_editor);
        string package = Path.Combine(_dir, EditorUpdate.PackageName("1.1.0")!);
        await File.WriteAllTextAsync(package, "not a package", TestContext.Current.CancellationToken);
        await Assert.ThrowsAsync<EditorUpdateException>(() => From(package).Install("1.1.0", null, TestContext.Current.CancellationToken));
        Assert.Equal(before, Files(_editor));
        Assert.Empty(Directory.GetDirectories(_editor, ".update-*"));
    }

    [Fact]
    public async Task AFolderThatCannotBeWrittenInIsKnownBeforeTheDownload()
    {
        // A file where the editor's folder should be: nothing can be made in it.
        string file = Path.Combine(_dir, "file");
        await File.WriteAllTextAsync(file, "", TestContext.Current.CancellationToken);
        var update = new EditorUpdate(file, (_, _, _) => throw new InvalidOperationException("asked"), (_, _, _, _) => throw new InvalidOperationException("fetched"));
        await Assert.ThrowsAsync<EditorUpdateException>(() => update.Install("1.1.0", null, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task StoppedItChangesNothing()
    {
        var before = Files(_editor);
        using var stop = new CancellationTokenSource();
        string package = await Package();
        var update = new EditorUpdate(_editor, (v, n, _) => Task.FromResult(new ReleaseFile(v, n, 5, "")), async (_, to, _, _) =>
        {
            File.Copy(package, to);
            await stop.CancelAsync();
        });
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => update.Install("1.1.0", null, stop.Token));
        Assert.Equal(before, Files(_editor));
        Assert.Empty(Directory.GetDirectories(_editor, ".update-*"));
    }

    [Fact]
    public async Task WhenAFileCannotTakeItsPlaceAllArePutBack()
    {
        // A folder of the user's where a file of the package goes.
        Put(_editor, ("Mod/plugins/mod.dll/mine.txt", "mine"));
        var before = Files(_editor);
        var update = From(await Package());
        var ex = await Assert.ThrowsAsync<EditorUpdateException>(() => update.Install("1.1.0", null, TestContext.Current.CancellationToken));
        Assert.False(ex.Halfway);
        Assert.Equal(before, Files(_editor));
        Assert.Empty(Directory.GetDirectories(_editor, ".update-*"));
    }

    [Fact]
    public void AnUpdateThatStoppedHalfwayKeepsTheOldFiles()
    {
        string left = Path.Combine(_editor, ".update-half"), cut = Path.Combine(_editor, ".update-cut"), now = Path.Combine(_editor, ".update-now");
        Put(left, (EditorUpdate.Before + "/" + EditorUpdate.ProgramName, "old program"));
        Put(cut, ("package", "half a download"));
        Put(now, ("package", "another editor's download"));
        Directory.SetLastWriteTimeUtc(left, DateTime.UtcNow.AddDays(-3));
        Directory.SetLastWriteTimeUtc(cut, DateTime.UtcNow.AddDays(-3));
        EditorUpdate.Tidy(_editor);
        Assert.Equal([left, now], Directory.GetDirectories(_editor, ".update-*").Order());
        // No folder: nothing to delete, and no error.
        EditorUpdate.Tidy(Path.Combine(_dir, "none"));
    }

    // On Windows a file in use cannot be written over or deleted, but it can be moved: what the whole update rests on.
    [Fact]
    public async Task AProgramThatRunsIsReplaced()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows locks the file of a program that runs");
        string program = Path.Combine(_editor, EditorUpdate.ProgramName);
        File.Copy(Path.Combine(Environment.SystemDirectory, "cmd.exe"), program, overwrite: true);
        // Runs until its input is closed.
        using var running = Process.Start(new ProcessStartInfo(program) { UseShellExecute = false, RedirectStandardInput = true, RedirectStandardOutput = true })!; // nosemgrep
        try
        {
            Assert.ThrowsAny<Exception>(() => File.Delete(program));
            await From(await Package()).Install("1.1.0", null, TestContext.Current.CancellationToken);
            Assert.False(running.HasExited);
            Assert.Equal("new program", await File.ReadAllTextAsync(program, TestContext.Current.CancellationToken));
        }
        finally
        {
            running.Kill();
            await running.WaitForExitAsync(CancellationToken.None);
        }
        EditorUpdate.Tidy(_editor);
        Assert.Empty(Directory.GetDirectories(_editor, ".update-*"));
    }

    // What Windows does while the editor before still ends, or a virus scanner reads its file.
    [Fact]
    public async Task OldFilesStillInUseAreDeletedAtTheNextStart()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Only Windows keeps a file that is open from being deleted");
        await From(await Package()).Install("1.1.0", null, TestContext.Current.CancellationToken);
        string left = Assert.Single(Directory.GetDirectories(_editor, ".update-*"));
        await using (File.Open(Path.Combine(left, EditorUpdate.Before, EditorUpdate.ProgramName), FileMode.Open, FileAccess.Read, FileShare.None))
        {
            EditorUpdate.Tidy(_editor);
            Assert.True(File.Exists(Path.Combine(left, EditorUpdate.Done)));
        }
        EditorUpdate.Tidy(_editor);
        Assert.Empty(Directory.GetDirectories(_editor, ".update-*"));
    }

    [Fact]
    public void OnlyAReleasesProgramUpdatesItself()
    {
        string program = Path.Combine(_editor, EditorUpdate.ProgramName);
        Assert.True(EditorUpdate.IsPackaged(program));
        Assert.False(EditorUpdate.IsPackaged(null));
        Assert.False(EditorUpdate.IsPackaged(Path.Combine(_editor, "renamed")));
        // A build's own: its library is beside it.
        Put(_editor, ("ValheimWorldEditor.dll", ""));
        Assert.False(EditorUpdate.IsPackaged(program));
        // The tests' program is none, and a build that downloads nothing has nothing to do it with.
        Assert.Null(EditorUpdate.OfThisEditor(ReleaseFiles.Named(), ReleaseFiles.Fetch()));
        Assert.Null(EditorUpdate.OfThisEditor(null, null));
    }

    [Fact]
    public void ItStartsAgainAsItWasStarted()
    {
        Assert.Equal(["--data", "/a", "world"], EditorUpdate.Without(["--data", "/a", "--after", "12", "world"]));
        Assert.Equal(["world"], EditorUpdate.Without(["world", "--after", "12"]));
        var gone = new EditorUpdate(Path.Combine(_dir, "none"), (_, _, _) => throw new InvalidOperationException(), (_, _, _, _) => throw new InvalidOperationException());
        Assert.Throws<IOException>(() => gone.StartAgain([]));
    }

    [Fact]
    public void AnEditorThatHasEndedIsNotWaitedFor()
    {
        EditorUpdate.WaitFor(int.MaxValue);
        // One that does not end is waited for only so long: this process.
        var watch = Stopwatch.StartNew();
        EditorUpdate.WaitFor(Environment.ProcessId, TimeSpan.FromMilliseconds(50));
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(30));
    }

    [Fact]
    public async Task AProgramThatFailsOrHangsIsAnError()
    {
        string dotnet = Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ?? "dotnet";
        var cancel = TestContext.Current.CancellationToken;
        Assert.NotEmpty(await EditorUpdate.Output(dotnet, ["--version"], TimeSpan.FromMinutes(1), cancel));
        await Assert.ThrowsAsync<IOException>(() => EditorUpdate.Output(dotnet, ["no-such-program.dll"], TimeSpan.FromMinutes(1), cancel));
        await Assert.ThrowsAsync<IOException>(() => EditorUpdate.Output(Path.Combine(_dir, "none"), [], TimeSpan.FromMinutes(1), cancel));
        await Assert.ThrowsAsync<IOException>(() => EditorUpdate.Output(dotnet, ["--version"], TimeSpan.Zero, cancel));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => EditorUpdate.Output(dotnet, ["--version"], TimeSpan.FromMinutes(1), new CancellationToken(true)));
    }
}
