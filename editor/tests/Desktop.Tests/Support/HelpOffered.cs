using System.IO.Compression;
using System.Text;
using TerrainEditor.App;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// A release with a French Help for the tests, in place of the app's own downloads (HelpDownloads.Shared): the files are
/// made here, the folder lang and the settings are the test's own, and French is the language when asked. All as before
/// once disposed. It changes the language and shared places, so a test using it runs in the DataDir collection.
/// </summary>
internal sealed class HelpOffered : IDisposable
{
    /// <summary>The editor's version, for the tests.</summary>
    public const string Version = "1.2.0";

    private readonly string _dir = Path.Combine(Path.GetTempPath(), "vwe-help-ui-" + Guid.NewGuid().ToString("N")[..8]);
    private readonly HelpDownloads _downloads = HelpDownloads.Shared;
    private readonly string? _lang = TranslatedHelp.FolderOverride, _settings = AppSettings.PathOverride;

    /// <summary>Puts the release in place.</summary>
    /// <param name="language">The language to take ("fr"), or null to leave English.</param>
    /// <param name="downloads">Whether the build downloads at all.</param>
    /// <param name="listed">Whether the build knows its release's files.</param>
    public HelpOffered(string? language = "fr", bool downloads = true, bool listed = true)
    {
        Directory.CreateDirectory(_dir);
        TranslatedHelp.FolderOverride = Path.Combine(_dir, "lang");
        AppSettings.PathOverride = Path.Combine(_dir, "settings.json");
        HelpDocs.Refresh();
        Settings = AppSettings.Load();
        var file = new ReleaseFile(Version, TranslatedHelp.FileName(Version, "fr"), 12_000_000, new string('a', 64));
        Downloads = HelpDownloads.Shared = new HelpDownloads(Version, listed ? [new TranslatedHelpFile("fr", file)] : [], downloads ? Fetch : null) { Settings = Settings };
        if (language != null)
        {
            Lang.Use(language);
        }
    }

    /// <summary>The downloads in place of the app's.</summary>
    public HelpDownloads Downloads { get; }

    /// <summary>The settings that keep the answers.</summary>
    public AppSettings Settings { get; }

    /// <summary>French's folder.</summary>
    public static string French => Path.Combine(TranslatedHelp.Folder, "fr");

    /// <summary>What a download does before its file is there: nothing, waits, or fails.</summary>
    public Func<IProgress<long>?, CancellationToken, Task> Meanwhile { get; set; } = (_, _) => Task.CompletedTask;

    /// <summary>Puts a French Help in the folder, as by hand.</summary>
    /// <param name="version">Its version; null for no version file.</param>
    public static void PutByHand(string? version)
    {
        Directory.CreateDirectory(French);
        File.WriteAllText(Path.Combine(French, "README.md"), "# Aide\n\n## Premiers pas\n\n- [La carte](map.md)\n");
        File.WriteAllText(Path.Combine(French, "map.md"), "# La carte\n\nZorglub.\n");
        if (version != null)
        {
            File.WriteAllText(Path.Combine(French, "version.txt"), version);
        }
        HelpDocs.Refresh();
    }

    /// <summary>The release's file: a small zip with the French Help.</summary>
    private async Task Fetch(ReleaseFile file, string to, IProgress<long>? progress, CancellationToken cancel)
    {
        await Meanwhile(progress, cancel);
        using var zip = ZipFile.Open(to, ZipArchiveMode.Create);
        foreach (var (name, text) in new[] { ("README.md", "# Aide\n\n## Premiers pas\n\n- [La carte](map.md)\n"), ("map.md", "# La carte\n\nZorglub.\n"), ("version.txt", Version + "\n") })
        {
            await using var entry = await zip.CreateEntry("fr/" + name).OpenAsync(cancel);
            await entry.WriteAsync(Encoding.UTF8.GetBytes(text), cancel);
        }
    }

    /// <summary>The app's downloads, folder, settings and English again.</summary>
    public void Dispose()
    {
        HelpDownloads.Shared = _downloads;
        TranslatedHelp.FolderOverride = _lang;
        AppSettings.PathOverride = _settings;
        Lang.Use(Lang.Source);
        HelpDocs.Refresh();
        Directory.Delete(_dir, true);
    }
}
