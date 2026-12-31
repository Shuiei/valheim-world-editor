using System.Globalization;
using System.Text;
using TerrainEditor.App;

namespace TerrainEditor.Desktop;

/// <summary>
/// The Help's translations next to the program (TranslatedHelp), as they were when last read: their pages, kept whole,
/// so one deleted since is still shown, and where their pictures are. Files are named as under docs/ ("fr/map.md").
/// </summary>
internal sealed class InstalledHelp
{
    /// <summary>The folder the languages' folders are in.</summary>
    private readonly string _folder = TranslatedHelp.Folder;

    /// <summary>The pages' bytes, by their path.</summary>
    private readonly Dictionary<string, byte[]> _pages = [];

    /// <summary>The languages there, in alphabetical order.</summary>
    public IReadOnlyList<string> Languages { get; }

    /// <summary>What is there, said in a text that differs once a page, its date or a language's version does.</summary>
    public string Stamp { get; }

    /// <summary>The translated pages there.</summary>
    public IReadOnlyCollection<string> Pages => _pages.Keys;

    /// <summary>Reads the languages' pages from the disk.</summary>
    private InstalledHelp()
    {
        var stamp = new StringBuilder(_folder);
        Languages = TranslatedHelp.Installed();
        foreach (string code in Languages)
        {
            stamp.Append('\n').Append(code).Append(' ').Append(TranslatedHelp.VersionOf(code));
            ReadPages(code, stamp);
        }
        Stamp = stamp.ToString();
    }

    /// <summary>The translations next to the program now.</summary>
    public static InstalledHelp Read() => new();

    /// <summary>A language's pages; one that cannot be read is said in the log and shown in English.</summary>
    /// <param name="code">The language's code.</param>
    /// <param name="stamp">Told each page and its date.</param>
    private void ReadPages(string code, StringBuilder stamp)
    {
        try
        {
            foreach (string file in Directory.EnumerateFiles(Path.Combine(_folder, code), "*.md", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
            {
                string page = Path.GetRelativePath(_folder, file).Replace('\\', '/');
                try
                {
                    _pages[page] = File.ReadAllBytes(file);
                    stamp.Append('\n').Append(page).Append(' ').Append(File.GetLastWriteTimeUtc(file).Ticks.ToString(CultureInfo.InvariantCulture));
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    Log.Caught(ex, "reading a page of the translated Help (shown in English)");
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Caught(ex, "reading the translated Help (shown in English)");
        }
    }

    /// <summary>Whether a file is in a translation there: a page read, or a picture on the disk now.</summary>
    /// <param name="path">Its path ("fr/images/map.webp").</param>
    public bool Has(string path) => _pages.ContainsKey(path) || (IsPicture(path) && File.Exists(OnDisk(path)));

    /// <summary>A file of a translation, opened for reading; null when it is not there, or cannot be read (said in the log).</summary>
    /// <param name="path">Its path.</param>
    public Stream? Open(string path)
    {
        if (_pages.TryGetValue(path, out byte[]? page))
        {
            return new MemoryStream(page, false);
        }
        if (!Has(path))
        {
            return null;
        }
        try
        {
            return new MemoryStream(File.ReadAllBytes(OnDisk(path)), false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Caught(ex, "reading a picture of the translated Help");
            return null;
        }
    }

    /// <summary>Whether a path is a picture's of a language there, and stays in that language's folder.</summary>
    /// <param name="path">The path.</param>
    private bool IsPicture(string path) =>
        path.EndsWith(".webp", StringComparison.Ordinal) && !path.Split('/').Contains("..") && Languages.Any(l => path.StartsWith(l + "/", StringComparison.Ordinal));

    /// <summary>Where a file is on the disk.</summary>
    /// <param name="path">Its path, with forward slashes.</param>
    private string OnDisk(string path) => Path.Combine(_folder, path.Replace('/', Path.DirectorySeparatorChar));
}
