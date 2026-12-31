using TerrainEditor.App;

namespace TerrainEditor.Desktop;

/// <summary>What there is to say about the Help in a language.</summary>
public enum HelpState
{
    /// <summary>Nothing: the language is English, or its Help is on no release (another language's own menu texts).</summary>
    Nothing,

    /// <summary>This build of the editor knows no translated Help to download (it was not made by the release script).</summary>
    Unavailable,

    /// <summary>It can be downloaded: the Help is in English until then.</summary>
    Missing,

    /// <summary>It is there, of another version of the editor: this version's can be downloaded in its place.</summary>
    Old,

    /// <summary>It is there.</summary>
    Here,
}

/// <summary>A translated Help being downloaded.</summary>
/// <param name="help">The language and its file.</param>
public sealed class HelpDownload(TranslatedHelpFile help)
{
    /// <summary>Cancels it.</summary>
    internal CancellationTokenSource Stop { get; } = new();

    /// <summary>The language and its file.</summary>
    public TranslatedHelpFile Help { get; } = help;

    /// <summary>The bytes downloaded so far.</summary>
    public long Had { get; internal set; }
}

/// <summary>
/// The translated Help's downloads, for the whole app: what the start page, Settings and the Help window show and do
/// (HelpLanguageCard) goes through here, so a download goes on when the window it was started in is closed, and each of
/// them follows it. One at a time. Used on the window's thread.
/// </summary>
/// <param name="version">The editor's version.</param>
/// <param name="files">The files its release has (TranslatedHelp.Listed).</param>
/// <param name="fetch">Downloads one; null in a build that downloads nothing: nothing is then shown either.</param>
public sealed class HelpDownloads(string version, IReadOnlyList<TranslatedHelpFile> files, FetchReleaseFile? fetch)
{
    /// <summary>The app's (the tests and the driver put their own).</summary>
    public static HelpDownloads Shared { get; internal set; } = new(BuildInfo.Version, TranslatedHelp.Listed(CarriedList(), BuildInfo.Version), ReleaseFiles.Fetch()) { Quiet = Options.Driver };

    /// <summary>Why the last download, or removal, of a language failed, by its code; gone once tried again.</summary>
    private readonly Dictionary<string, string> _problems = [];

    /// <summary>Raised on the window's thread when a download starts, goes on or ends, and when a Help is removed or an offer answered.</summary>
    public event Action? Changed;

    /// <summary>The app's settings, which keep the answers; null: kept until the editor is closed.</summary>
    internal AppSettings? Settings { get; set; }

    /// <summary>Whether nothing is offered at the start by itself (a driven run: tests, the documentation's pictures).</summary>
    internal bool Quiet { get; init; }

    /// <summary>Whether this build downloads at all.</summary>
    public bool Enabled => fetch != null;

    /// <summary>The download going on; null for none.</summary>
    public HelpDownload? Running { get; private set; }

    /// <summary>The list its release put in the program; empty in another build.</summary>
    private static string CarriedList()
    {
        using var list = typeof(HelpDownloads).Assembly.GetManifestResourceStream("TerrainEditor.TranslatedHelp.txt");
        if (list == null)
        {
            return "";
        }
        using var reader = new StreamReader(list);
        return reader.ReadToEnd();
    }

    /// <summary>A language's file on this version's release; null when it has none.</summary>
    /// <param name="code">The language's code.</param>
    public TranslatedHelpFile? File(string code) => files.FirstOrDefault(f => f.Code == code);

    /// <summary>Why the last download or removal of a language's Help failed; null when it did not.</summary>
    /// <param name="code">The language's code.</param>
    public string? Problem(string code) => _problems.GetValueOrDefault(code);

    /// <summary>What there is to say about a language's Help, from what is next to the program now.</summary>
    /// <param name="code">The language's code.</param>
    public HelpState State(string code)
    {
        if (code == Lang.Source)
        {
            return HelpState.Nothing;
        }
        if (TranslatedHelp.IsInstalled(code))
        {
            return File(code) != null && TranslatedHelp.VersionOf(code) is { } of && of != version ? HelpState.Old : HelpState.Here;
        }
        if (files.Count == 0)
        {
            return HelpState.Unavailable;
        }
        return File(code) != null ? HelpState.Missing : HelpState.Nothing;
    }

    /// <summary>
    /// Whether to offer a language's Help at the start: once when it is not there, and once per version of the editor
    /// when the one there is of another. Not again after an answer, nor when its folder was deleted by hand.
    /// </summary>
    /// <param name="code">The language's code.</param>
    public bool Asks(string code)
    {
        if (!Enabled || Quiet)
        {
            return false;
        }
        var answers = Settings?.HelpAnswers;
        switch (State(code))
        {
            case HelpState.Missing:
                return answers?.ContainsKey(code) != true;
            case HelpState.Old:
                return answers?.GetValueOrDefault(code) != version;
            case HelpState.Here when answers?.ContainsKey(code) == false:
                // Put there by hand: known from now on, so deleting it by hand asks nothing either.
                Answered(code);
                return false;
            default:
                return false;
        }
    }

    /// <summary>Whether a language's offer has been answered (or its Help was there once).</summary>
    /// <param name="code">The language's code.</param>
    public bool HasAnswer(string code) => Settings?.HelpAnswers.ContainsKey(code) == true;

    /// <summary>The offer of a language's Help was answered with no: not offered again at the start.</summary>
    /// <param name="code">The language's code.</param>
    public void Keep(string code)
    {
        Answered(code);
        Changed?.Invoke();
    }

    /// <summary>Keeps that a language's Help was offered and answered in this version. Not saved: said in the log (Save), and it is asked again.</summary>
    /// <param name="code">The language's code.</param>
    private void Answered(string code)
    {
        if (Settings is { } settings)
        {
            settings.HelpAnswers[code] = version;
            settings.Save();
        }
    }

    /// <summary>
    /// Downloads a language's Help and puts it next to the program; does nothing while another download goes on, or when
    /// there is none to have. A failure is kept as the language's <see cref="Problem"/>; a cancelled one says nothing.
    /// </summary>
    /// <param name="code">The language's code.</param>
    public async Task Download(string code)
    {
        if (Running != null || fetch == null || File(code) is not { } help)
        {
            return;
        }
        var run = Running = new HelpDownload(help);
        _problems.Remove(code);
        Changed?.Invoke();
        try
        {
            var progress = new Progress<long>(had =>
            {
                run.Had = had;
                Changed?.Invoke();
            });
            await Task.Run(() => TranslatedHelp.Install(help, fetch, progress, run.Stop.Token));
            Answered(code);
        }
        catch (OperationCanceledException ex)
        {
            Log.CaughtBrief(ex, "downloading the translated Help (cancelled)");
        }
        catch (Exception ex) when (ex is ReleaseFileException or IOException)
        {
            Log.Caught(ex, "downloading the translated Help");
            _problems[code] = ex.Message;
        }
        finally
        {
            Running = null;
            run.Stop.Dispose();
            HelpDocs.Refresh();
            Changed?.Invoke();
        }
    }

    /// <summary>Cancels the download going on, if any.</summary>
    public void Cancel() => Running?.Stop.Cancel();

    /// <summary>Removes a language's Help from the computer: the Help is in English again.</summary>
    /// <param name="code">The language's code.</param>
    public void Remove(string code)
    {
        _problems.Remove(code);
        try
        {
            TranslatedHelp.Remove(code);
            Answered(code);
        }
        catch (IOException ex)
        {
            Log.Caught(ex, "removing the translated Help");
            _problems[code] = ex.Message;
        }
        HelpDocs.Refresh();
        Changed?.Invoke();
    }
}
