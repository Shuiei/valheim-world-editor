using TerrainEditor.App;

namespace TerrainEditor.Desktop;

/// <summary>
/// Whether a newer version of the editor is out, for the whole app: asked of GitHub once at each start, in the background,
/// and told by a pop-up over the start page (NewVersionDialog), which can also put it in place (EditorUpdate). Used on
/// the window's thread.
/// </summary>
/// <param name="version">The editor's version.</param>
/// <param name="ask">Asks for the latest release's version; null in a build that asks nothing: nothing is then shown either.</param>
public sealed class VersionCheck(string version, AskLatestRelease? ask)
{
    /// <summary>The app's (the tests and the driver put their own).</summary>
    public static VersionCheck Shared { get; internal set; } = new(BuildInfo.Version, ReleaseFiles.Latest())
    {
        Quiet = Options.Driver,
        Update = EditorUpdate.OfThisEditor(ReleaseFiles.Named(), ReleaseFiles.Fetch()),
    };

    /// <summary>The latest release's version, once GitHub said it.</summary>
    private Version? _latest;

    /// <summary>The app's settings: whether to ask, and the version skipped; null: ask, and none.</summary>
    internal AppSettings? Settings { get; set; }

    /// <summary>Whether nothing is asked (a driven run: tests, the documentation's pictures).</summary>
    internal bool Quiet { get; init; }

    /// <summary>What puts the newer version in place; null when this editor cannot update itself: only links then.</summary>
    internal EditorUpdate? Update { get; init; }

    /// <summary>Whether this build asks at all.</summary>
    public bool Enabled => ask != null;

    /// <summary>The editor's version.</summary>
    public string Current => version;

    /// <summary>The newer version to tell of; null when there is none, it was skipped or the check is turned off.</summary>
    public string? Newer =>
        _latest is { } latest && latest > Version.Parse(version) && Settings?.CheckVersions != false && Settings?.VersionSkipped != latest.ToString() ? latest.ToString() : null;

    /// <summary>
    /// Asks for the latest version, unless the check is turned off. Without an answer (no internet, GitHub not there)
    /// nothing is shown: only the log says so.
    /// </summary>
    public async Task Look()
    {
        if (ask != null && !Quiet && Settings?.CheckVersions != false)
        {
            try
            {
                _latest = await Task.Run(() => ask(CancellationToken.None));
            }
            catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or InvalidDataException)
            {
                Log.CaughtBrief(ex, "asking GitHub for the editor's latest version (not told of one)");
            }
        }
    }

    /// <summary>Not told of this newer version again, only of the one after it. Not saved: said in the log (Save), and it is told of at the next start.</summary>
    public void Skip()
    {
        if (Newer is { } newer && Settings is { } settings)
        {
            settings.VersionSkipped = newer;
            settings.Save();
        }
    }
}
