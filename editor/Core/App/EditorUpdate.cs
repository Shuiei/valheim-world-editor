using System.ComponentModel;
using System.Diagnostics;
using System.IO.Compression;
using System.Runtime.InteropServices;

namespace TerrainEditor.App;

/// <summary>How far an update is.</summary>
/// <param name="Had">The bytes downloaded so far.</param>
/// <param name="Size">The bytes there are: once all are there, the new version is being put in place.</param>
public readonly record struct UpdateProgress(long Had, long Size);

/// <summary>An update that failed: why, in the language in use, as its message.</summary>
/// <param name="message">Why, to show.</param>
/// <param name="inner">What failed underneath, if anything.</param>
/// <param name="halfway">Whether the editor's files could not be put back as they were.</param>
public sealed class EditorUpdateException(string message, Exception? inner = null, bool halfway = false) : Exception(message, inner)
{
    /// <summary>Whether the editor's files could not be put back as they were: the message says where they are.</summary>
    public bool Halfway { get; } = halfway;
}

/// <summary>
/// Puts another version of the editor in place of this one: its package downloaded from its release and checked, unpacked
/// in a folder of its own beside the program, and started once to say its version; only then do its files take the place
/// of the old ones, moved aside (a program that runs can be moved, not written over), and put back if anything fails.
/// Only the package's files are touched: the add-ons, the translated Help and whatever else is in the folder stay. The old
/// files are deleted when the new version starts (<see cref="Tidy"/>).
/// </summary>
/// <param name="folder">The folder the program is in.</param>
/// <param name="ask">Asks for the package's size and SHA-256.</param>
/// <param name="fetch">Downloads it.</param>
public sealed class EditorUpdate(string folder, AskReleaseFile ask, FetchReleaseFile fetch)
{
    /// <summary>How the folder an update is prepared in starts.</summary>
    internal const string Prepared = ".update-";

    /// <summary>In that folder: the old version's files, and the file that says the new one is in place.</summary>
    internal const string Before = "before", Done = "done";

    /// <summary>The folder everything is in, in a package.</summary>
    private const string Root = "ValheimWorldEditor";

    /// <summary>How long the new program may take to say its version: the first start is slow where it is scanned.</summary>
    private static readonly TimeSpan Patience = TimeSpan.FromMinutes(1);

    /// <summary>The program's file name in a package.</summary>
    internal static string ProgramName => OperatingSystem.IsWindows() ? Root + ".exe" : Root;

    /// <summary>Asks a program for its version (the tests' own: their programs are no editors).</summary>
    internal Func<string, CancellationToken, Task<string>> SaysVersion { get; init; } =
        async (program, cancel) => (await Output(program, ["--version"], Patience, cancel).ConfigureAwait(false)).Trim();

    /// <summary>The program, once updated.</summary>
    public string Program => Path.Combine(folder, ProgramName);

    /// <summary>
    /// The update of the editor running now; null when it cannot update itself: a build that downloads nothing, a program
    /// that is not a release's (a developer's build, or renamed), or macOS, whose app is a signed bundle.
    /// </summary>
    /// <param name="ask">Asks for a file's size and SHA-256.</param>
    /// <param name="fetch">Downloads it.</param>
    public static EditorUpdate? OfThisEditor(AskReleaseFile? ask, FetchReleaseFile? fetch) =>
        ask != null && fetch != null && PackageName("0") != null && IsPackaged(Environment.ProcessPath) ? new EditorUpdate(AppContext.BaseDirectory, ask, fetch) : null;

    /// <summary>Whether a program is a release's: under its own name, and in one file (a build's own has its library beside it).</summary>
    /// <param name="program">The program's file.</param>
    internal static bool IsPackaged(string? program) =>
        program != null && Path.GetFileName(program) == ProgramName && !File.Exists(Path.Combine(Path.GetDirectoryName(program)!, Root + ".dll"));

    /// <summary>The name of this system's package on a version's release; null for a system without one, or macOS.</summary>
    /// <param name="version">The version.</param>
    internal static string? PackageName(string version) => RuntimeInformation.OSArchitecture != Architecture.X64 ? null
        : OperatingSystem.IsWindows() ? $"ValheimWorldEditor-v{version}-win-x64.zip"
        : OperatingSystem.IsLinux() ? $"ValheimWorldEditor-v{version}-linux-x64.tar.xz" : null;

    /// <summary>Puts a version in place of this one; it runs from the next start on.</summary>
    /// <param name="version">The version.</param>
    /// <param name="progress">Told how far it is.</param>
    /// <param name="cancel">Stops it, until the files take their places; nothing is changed then.</param>
    /// <exception cref="EditorUpdateException">It failed; the editor is as it was, unless it says otherwise.</exception>
    public async Task Install(string version, IProgress<UpdateProgress>? progress, CancellationToken cancel)
    {
        string prepared = Path.Combine(folder, Prepared + Guid.NewGuid().ToString("N")[..8]);
        bool keep = false;
        try
        {
            string name = PackageName(version) ?? throw new IOException("No package for this system");
            string package = Path.Combine(prepared, name), unpacked = Path.Combine(prepared, "unpacked");
            // First of all: a folder that cannot be written in is known before anything is downloaded.
            Directory.CreateDirectory(unpacked);
            var file = await ask(version, name, cancel).ConfigureAwait(false);
            progress?.Report(new UpdateProgress(0, file.Size));
            await fetch(file, package, new Bytes(had => progress?.Report(new UpdateProgress(had, file.Size))), cancel).ConfigureAwait(false);
            await Unpack(package, unpacked, cancel).ConfigureAwait(false);
            string made = Path.Combine(unpacked, Root);
            string says = await SaysVersion(Path.Combine(made, ProgramName), cancel).ConfigureAwait(false);
            if (says != version)
            {
                throw new IOException($"The new program says it is version \"{says}\"");
            }
            cancel.ThrowIfCancellationRequested();
            Swap(made, folder, Path.Combine(prepared, Before));
            keep = true;
            MarkDone(prepared);
        }
        catch (EditorUpdateException ex)
        {
            keep = ex.Halfway;
            throw;
        }
        catch (Exception ex) when (ex is ReleaseFileException or IOException or UnauthorizedAccessException or InvalidDataException)
        {
            throw new EditorUpdateException(Lang.T("newVersion.error.failed", ex.Message), ex);
        }
        finally
        {
            if (!keep)
            {
                Clear(prepared);
            }
        }
    }

    /// <summary>
    /// Starts the program put in place, with the arguments this one was started with; it waits for this one to end
    /// (<see cref="WaitFor"/>).
    /// </summary>
    /// <param name="arguments">This program's arguments.</param>
    /// <exception cref="IOException">It did not start.</exception>
    public void StartAgain(IEnumerable<string> arguments)
    {
        using var p = Start(new ProcessStartInfo(Program, [.. Without(arguments), AfterOption, Environment.ProcessId.ToString(System.Globalization.CultureInfo.InvariantCulture)]) { UseShellExecute = false });
        Console.WriteLine($"update: started again (process {p.Id})");
    }

    /// <summary>The option that names the process to wait for.</summary>
    public const string AfterOption = "--after";

    /// <summary>The arguments, without the process an earlier update had this program wait for.</summary>
    /// <param name="arguments">The arguments.</param>
    internal static IEnumerable<string> Without(IEnumerable<string> arguments)
    {
        bool value = false;
        foreach (string a in arguments)
        {
            if (value || a == AfterOption)
            {
                value = !value;
                continue;
            }
            yield return a;
        }
    }

    /// <summary>Waits for the editor that was updated to end: its files can be deleted then, and its settings are saved.</summary>
    /// <param name="process">Its process.</param>
    /// <param name="most">How long at most; 20 seconds when null.</param>
    public static void WaitFor(int process, TimeSpan? most = null)
    {
        try
        {
            using var p = Process.GetProcessById(process);
            if (!p.WaitForExit(most ?? TimeSpan.FromSeconds(20)))
            {
                Console.WriteLine("update: the editor before this one has not ended");
            }
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or Win32Exception)
        {
            // Ended already, or not one to be waited for.
            Log.CaughtBrief(ex, "waiting for the editor before this one");
        }
    }

    /// <summary>
    /// Deletes what updates left beside the program: the old version's files once the new one is in place, and what one
    /// that was cut short had prepared, a day ago or more. Files moved aside by an update that stopped halfway stay.
    /// </summary>
    /// <param name="folder">The folder the program is in.</param>
    public static void Tidy(string folder)
    {
        try
        {
            foreach (string left in Directory.GetDirectories(folder, Prepared + "*"))
            {
                bool cutShort = !Directory.Exists(Path.Combine(left, Before)) && Directory.GetLastWriteTimeUtc(left) < DateTime.UtcNow.AddDays(-1);
                if (cutShort || File.Exists(Path.Combine(left, Done)))
                {
                    Clear(left);
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Caught(ex, "deleting the files of the version before");
        }
    }

    /// <summary>Says that the new version is in place: its start deletes the old files. Not said, they only stay.</summary>
    /// <param name="prepared">The folder the update was prepared in.</param>
    private static void MarkDone(string prepared)
    {
        try
        {
            File.WriteAllText(Path.Combine(prepared, Done), "");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Caught(ex, "saying that the update is done (the old version's files stay in " + Prepared + "*)");
        }
    }

    /// <summary>
    /// Moves the new files to their places, those there before moved aside first; the program last, so it is away the
    /// shortest. When one cannot be moved, everything is put back.
    /// </summary>
    /// <param name="made">The new files' folder.</param>
    /// <param name="place">Where they go.</param>
    /// <param name="before">Where the old ones go.</param>
    /// <exception cref="EditorUpdateException">They could not all be put back.</exception>
    internal static void Swap(string made, string place, string before)
    {
        var undo = new Stack<(string From, string To)>();
        void Move(string from, string to)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(to)!);
            File.Move(from, to);
            undo.Push((to, from));
        }
        try
        {
            foreach (string file in Directory.GetFiles(made, "*", SearchOption.AllDirectories).Select(f => Path.GetRelativePath(made, f)).OrderBy(f => f == ProgramName))
            {
                string to = Path.Combine(place, file);
                if (File.Exists(to))
                {
                    Move(to, Path.Combine(before, file));
                }
                Move(Path.Combine(made, file), to);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            PutBack(undo, before, ex);
            throw;
        }
    }

    /// <summary>Undoes the moves, the last first.</summary>
    /// <param name="undo">The moves that undo them.</param>
    /// <param name="before">Where the old files are, to say.</param>
    /// <param name="why">What stopped the update.</param>
    /// <exception cref="EditorUpdateException">One could not be undone.</exception>
    private static void PutBack(Stack<(string From, string To)> undo, string before, Exception why)
    {
        try
        {
            while (undo.TryPop(out var move))
            {
                File.Move(move.From, move.To);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Caught(ex, "putting the editor's files back");
            throw new EditorUpdateException(Lang.T("newVersion.error.halfway", why.Message, before), ex, halfway: true);
        }
    }

    /// <summary>Unpacks a package: a zip, or on Linux a .tar.xz with the system's tar (.NET has no xz).</summary>
    /// <param name="package">The package, checked.</param>
    /// <param name="to">Where to.</param>
    /// <param name="cancel">Stops it.</param>
    private static async Task Unpack(string package, string to, CancellationToken cancel)
    {
        if (package.EndsWith(".zip", StringComparison.Ordinal))
        {
            await ZipFile.ExtractToDirectoryAsync(package, to, cancel).ConfigureAwait(false);
            return;
        }
        // Where Linux systems have it (the last: NixOS), not whatever is first on the PATH.
        string tar = Array.Find(["/usr/bin/tar", "/bin/tar", "/run/current-system/sw/bin/tar"], File.Exists) ?? throw new IOException("There is no tar on this computer to unpack it with");
        await Output(tar, ["-xJf", package, "-C", to], TimeSpan.FromMinutes(5), cancel).ConfigureAwait(false);
    }

    /// <summary>What a program says on its standard output, once it has ended well.</summary>
    /// <param name="program">The program.</param>
    /// <param name="arguments">Its arguments.</param>
    /// <param name="most">How long it may take.</param>
    /// <param name="cancel">Stops it.</param>
    /// <exception cref="IOException">It did not start, end well or end in time.</exception>
    internal static async Task<string> Output(string program, string[] arguments, TimeSpan most, CancellationToken cancel)
    {
        string name = Path.GetFileName(program);
        using var p = Start(new ProcessStartInfo(program, arguments) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true });
        p.StandardInput.Close();
        using var time = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        time.CancelAfter(most);
        try
        {
            var said = p.StandardOutput.ReadToEndAsync(time.Token);
            var errors = p.StandardError.ReadToEndAsync(time.Token);
            await p.WaitForExitAsync(time.Token).ConfigureAwait(false);
            string wrong = (await errors.ConfigureAwait(false)).Trim();
            return p.ExitCode == 0 ? await said.ConfigureAwait(false) : throw new IOException($"{name}: {(wrong.Length > 0 ? wrong : $"error {p.ExitCode}")}");
        }
        catch (OperationCanceledException ex)
        {
            p.Kill(entireProcessTree: true);
            cancel.ThrowIfCancellationRequested();
            throw new IOException($"{name} did not answer in time", ex);
        }
    }

    /// <summary>Starts a program.</summary>
    /// <param name="how">The program and its arguments, passed one by one with no shell.</param>
    /// <exception cref="IOException">It did not start.</exception>
    private static Process Start(ProcessStartInfo how)
    {
        try
        {
            // The editor's own program or the system's tar: nothing typed by anyone is on the command line.
            return Process.Start(how) ?? throw new IOException($"{Path.GetFileName(how.FileName)} did not start"); // nosemgrep
        }
        catch (Win32Exception ex)
        {
            throw new IOException($"{Path.GetFileName(how.FileName)} did not start: {ex.Message}", ex);
        }
    }

    /// <summary>
    /// Deletes a folder an update was prepared in, the old version's files first: the file that says the update is done
    /// goes only after them, so that <see cref="Tidy"/> tries again at the next start when they cannot be deleted (said
    /// in the log). Windows keeps a program's file a moment after it ended: tried for a few seconds.
    /// </summary>
    /// <param name="folder">The folder.</param>
    private static void Clear(string folder)
    {
        for (int tries = 1; ; tries++)
        {
            try
            {
                foreach (string each in new[] { Path.Combine(folder, Before), folder }.Where(Directory.Exists))
                {
                    Directory.Delete(each, recursive: true);
                }
                return;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                if (tries == 10)
                {
                    Log.Caught(ex, "deleting what an update was prepared in");
                    return;
                }
                Thread.Sleep(300);
            }
        }
    }

    /// <summary>The bytes had so far, passed on at once (a <c>Progress</c> would post each to a thread of its own).</summary>
    /// <param name="told">Told them.</param>
    private sealed class Bytes(Action<long> told) : IProgress<long>
    {
        /// <inheritdoc/>
        public void Report(long value) => told(value);
    }
}
