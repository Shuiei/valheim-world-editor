using System.Globalization;
using System.IO.Compression;
using System.Text.RegularExpressions;

namespace TerrainEditor.App;

/// <summary>A translated Help that can be downloaded: its language and its file on the release.</summary>
/// <param name="Code">The language's code ("fr", "pt-BR"), also its folder's name.</param>
/// <param name="File">The file: a zip holding that folder.</param>
public sealed record TranslatedHelpFile(string Code, ReleaseFile File);

/// <summary>
/// The Help's translations on this computer: a folder per language ("fr") in the folder lang next to the program (on
/// macOS next to the app), downloaded from the release or unpacked there by hand, which is the same. Each holds the
/// Help's pages and pictures as docs/ does, and a small file with the editor's version it is of. The program itself
/// carries the English Help only. (The user's own menu texts are another folder, in the data folder: Lang.Folder.)
/// </summary>
public static partial class TranslatedHelp
{
    /// <summary>The folder's name, next to the program.</summary>
    public const string FolderName = "lang";

    /// <summary>The file in a language's folder with the editor's version its Help is of.</summary>
    public const string VersionFile = "version.txt";

    /// <summary>The page every language's folder starts from.</summary>
    private const string FirstPage = "README.md";

    /// <summary>How the folder a download is prepared in starts: a dot, so it is no language.</summary>
    private const string Prepared = ".new-";

    /// <summary>The most a language's files may take once unpacked, in bytes, and how many they may be.</summary>
    internal const long MostBytes = 200_000_000;

    /// <summary>The most files a language's zip may hold.</summary>
    internal const int MostFiles = 5000;

    /// <summary>Stands in for the folder next to the program (the tests).</summary>
    internal static string? FolderOverride { get; set; }

    /// <summary>The folder the languages' folders are in (made by the first download).</summary>
    public static string Folder => FolderOverride ?? BesideProgram.Folders(AppContext.BaseDirectory, FolderName)[^1];

    /// <summary>The name a language's file has on a version's release.</summary>
    /// <param name="version">The editor's version.</param>
    /// <param name="code">The language's code.</param>
    public static string FileName(string version, string code) => $"ValheimWorldEditor-v{version}-help-{code}.zip";

    /// <summary>
    /// The files a version of the editor can download, from the list its release put in the program: a line per language,
    /// "fr 12345678 &lt;SHA-256&gt;".
    /// </summary>
    /// <param name="list">The list; empty when the editor was not built by the release script.</param>
    /// <param name="version">The editor's version.</param>
    /// <exception cref="InvalidDataException">A line is not one.</exception>
    public static IReadOnlyList<TranslatedHelpFile> Listed(string list, string version)
    {
        var files = new List<TranslatedHelpFile>();
        foreach (string line in list.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            if (line.Split(' ') is not [var code, var bytes, { Length: 64 } sha] || !IsCode(code) || !long.TryParse(bytes, NumberStyles.None, CultureInfo.InvariantCulture, out long size))
            {
                throw new InvalidDataException("Not a line of the translated Help's files: " + line);
            }
            files.Add(new TranslatedHelpFile(code, new ReleaseFile(version, FileName(version, code), size, sha)));
        }
        return files;
    }

    /// <summary>
    /// The languages whose Help is there, in alphabetical order: the folders named after a language that hold the first
    /// page or the version file. None, and said in the log, when the folder cannot be read.
    /// </summary>
    public static IReadOnlyList<string> Installed()
    {
        try
        {
            return !Directory.Exists(Folder) ? [] : [.. Directory.EnumerateDirectories(Folder)
                .Select(d => Path.GetFileName(d))
                .Where(IsInstalled)
                .Order(StringComparer.Ordinal)];
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Caught(ex, "looking for the translated Help (it is shown in English)");
            return [];
        }
    }

    /// <summary>Whether a language's Help is there.</summary>
    /// <param name="code">The language's code.</param>
    public static bool IsInstalled(string code) =>
        FolderOf(code) is { } folder && (File.Exists(Path.Combine(folder, FirstPage)) || File.Exists(Path.Combine(folder, VersionFile)));

    /// <summary>
    /// The editor's version a language's Help is of; null when its folder does not say (one put there by hand without the
    /// version file), or it cannot be read (said in the log).
    /// </summary>
    /// <param name="code">The language's code.</param>
    public static string? VersionOf(string code)
    {
        if (FolderOf(code) is not { } folder)
        {
            return null;
        }
        string file = Path.Combine(folder, VersionFile);
        try
        {
            return File.Exists(file) && File.ReadAllText(file).Trim() is { Length: > 0 } version ? version : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Caught(ex, "reading the translated Help's version");
            return null;
        }
    }

    /// <summary>
    /// Downloads a language's Help and puts it in its folder, in place of the one there: prepared in a folder of its own
    /// beside it first, so the one there stays until the new one is whole.
    /// </summary>
    /// <param name="help">The language and its file.</param>
    /// <param name="fetch">Downloads the file.</param>
    /// <param name="progress">Told the bytes downloaded so far.</param>
    /// <param name="cancel">Stops it; what was there stays.</param>
    /// <exception cref="ReleaseFileException">The file could not be had, or is damaged.</exception>
    /// <exception cref="IOException">The folder cannot be written in; the message names it.</exception>
    public static async Task Install(TranslatedHelpFile help, FetchReleaseFile fetch, IProgress<long>? progress, CancellationToken cancel)
    {
        string folder = Folder;
        string prepared = Path.Combine(folder, Prepared + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            string unpacked = Path.Combine(prepared, "unpacked"), zip = Path.Combine(prepared, "help.zip");
            Directory.CreateDirectory(unpacked);
            await fetch(help.File, zip, progress, cancel).ConfigureAwait(false);
            Unpack(zip, help.Code, unpacked, cancel);
            Replace(Path.Combine(unpacked, help.Code), Path.Combine(folder, help.Code), Path.Combine(prepared, "before"));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new IOException(Lang.T("helpLang.error.folder", folder, ex.Message), ex);
        }
        finally
        {
            Clear(prepared);
            RemoveIfEmpty(folder);
        }
    }

    /// <summary>Removes a language's Help (its folder), and the folder of the languages once it is empty.</summary>
    /// <param name="code">The language's code.</param>
    /// <exception cref="IOException">It could not be removed; the message names the folder.</exception>
    public static void Remove(string code)
    {
        if (FolderOf(code) is not { } folder)
        {
            return;
        }
        try
        {
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, recursive: true);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new IOException(Lang.T("helpLang.error.remove", folder, ex.Message), ex);
        }
        RemoveIfEmpty(Folder);
    }

    /// <summary>
    /// Deletes what a download left behind when the editor was closed in the middle of it, a day ago or more (another
    /// editor may be downloading right now).
    /// </summary>
    public static void Tidy()
    {
        try
        {
            if (!Directory.Exists(Folder))
            {
                return;
            }
            foreach (string left in Directory.EnumerateDirectories(Folder, Prepared + "*").Where(d => Directory.GetLastWriteTimeUtc(d) < DateTime.UtcNow.AddDays(-1)).ToList())
            {
                Clear(left);
            }
            RemoveIfEmpty(Folder);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Caught(ex, "tidying the translated Help's folder");
        }
    }

    /// <summary>
    /// Unpacks a language's zip: only files under its own folder, and no more or bigger than a Help is. Anything else
    /// is refused as damaged.
    /// </summary>
    /// <param name="zip">The zip.</param>
    /// <param name="code">The language's code: the folder every file must be in.</param>
    /// <param name="to">Where the language's folder goes.</param>
    /// <param name="cancel">Stops it.</param>
    /// <param name="most">The most bytes its files may take.</param>
    internal static void Unpack(string zip, string code, string to, CancellationToken cancel, long most = MostBytes)
    {
        try
        {
            using var archive = ZipFile.OpenRead(zip);
            if (archive.Entries.Count > MostFiles)
            {
                throw new InvalidDataException("Too many files in it");
            }
            string inside = Path.GetFullPath(to) + Path.DirectorySeparatorChar;
            long left = most;
            foreach (var entry in archive.Entries.Where(e => !e.FullName.EndsWith('/')))
            {
                cancel.ThrowIfCancellationRequested();
                // Its parts are checked one by one; where they lead is checked again, whatever the system makes of them.
                string file = Path.GetFullPath(Path.Combine([to, .. PartsOf(entry.FullName, code)]));
                if (!file.StartsWith(inside, StringComparison.Ordinal))
                {
                    throw new InvalidDataException("Not a file of the language's folder: " + entry.FullName);
                }
                Directory.CreateDirectory(Path.GetDirectoryName(file)!);
                left = Copy(entry, file, left);
            }
            if (!File.Exists(Path.Combine(to, code, FirstPage)))
            {
                throw new InvalidDataException("No first page in it");
            }
        }
        catch (InvalidDataException ex)
        {
            throw new ReleaseFileException(ReleaseFileTrouble.Damaged, Lang.T("download.damaged"), ex);
        }
    }

    /// <summary>Unpacks one file, counting what really comes out of the zip (not the size it claims).</summary>
    /// <param name="entry">The file in the zip.</param>
    /// <param name="file">Where it goes.</param>
    /// <param name="left">The most bytes it may take.</param>
    /// <returns>What is left for the next files.</returns>
    /// <exception cref="InvalidDataException">It takes more.</exception>
    private static long Copy(ZipArchiveEntry entry, string file, long left)
    {
        using var from = entry.Open();
        using var to = new FileStream(file, FileMode.CreateNew, FileAccess.Write);
        byte[] buffer = new byte[81920];
        while (from.Read(buffer) is int n and > 0)
        {
            left -= n;
            if (left < 0)
            {
                throw new InvalidDataException("Too much in it");
            }
            to.Write(buffer, 0, n);
        }
        return left;
    }

    /// <summary>A zip entry's path, part by part, when it stays in the language's folder.</summary>
    /// <param name="path">The entry's path.</param>
    /// <param name="code">The language's code.</param>
    /// <exception cref="InvalidDataException">It leads elsewhere.</exception>
    private static string[] PartsOf(string path, string code)
    {
        string[] parts = path.Split('/');
        return parts.Length > 1 && parts[0] == code && Array.TrueForAll(parts, p => FilePart().IsMatch(p) && !SafeFile.IsDeviceName(p))
            ? parts
            : throw new InvalidDataException("Not a file of the language's folder: " + path);
    }

    /// <summary>Puts the new folder in the old one's place; the old one is put back when that fails.</summary>
    /// <param name="made">The new folder.</param>
    /// <param name="place">Its place.</param>
    /// <param name="before">Where the old one goes meanwhile.</param>
    private static void Replace(string made, string place, string before)
    {
        bool had = Directory.Exists(place);
        if (had)
        {
            Directory.Move(place, before);
        }
        try
        {
            Directory.Move(made, place);
        }
        catch when (had)
        {
            Directory.Move(before, place);
            throw;
        }
    }

    /// <summary>Deletes a folder a download was prepared in; said in the log when it cannot be (Tidy tries again).</summary>
    /// <param name="folder">The folder.</param>
    private static void Clear(string folder)
    {
        try
        {
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, recursive: true);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Caught(ex, "deleting what a download of the Help was prepared in");
        }
    }

    /// <summary>Removes the languages' folder when nothing is left in it.</summary>
    /// <param name="folder">The folder.</param>
    private static void RemoveIfEmpty(string folder)
    {
        try
        {
            if (Directory.Exists(folder) && !Directory.EnumerateFileSystemEntries(folder).Any())
            {
                Directory.Delete(folder);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Caught(ex, "removing the translated Help's empty folder");
        }
    }

    /// <summary>A language's folder, there or not; null for a name that is no language's code.</summary>
    /// <param name="code">The language's code.</param>
    private static string? FolderOf(string code) => IsCode(code) ? Path.Combine(Folder, Path.GetFileName(code)) : null;

    /// <summary>Whether a name is a language's code, as the folders are named.</summary>
    /// <param name="name">The name.</param>
    private static bool IsCode(string name) => CodeName().IsMatch(name);

    /// <summary>A language's code: "fr", "fil", "pt-BR".</summary>
    [GeneratedRegex(@"\A[A-Za-z]{2,3}(-[A-Za-z0-9]{2,8})*\z")]
    private static partial Regex CodeName();

    /// <summary>A plain name of a file or folder: no "..", no drive, no separator, nothing Windows refuses.</summary>
    [GeneratedRegex(@"\A[A-Za-z0-9_][A-Za-z0-9_.\-]*(?<!\.)\z")]
    private static partial Regex FilePart();
}
