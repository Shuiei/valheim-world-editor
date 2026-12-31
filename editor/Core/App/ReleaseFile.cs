namespace TerrainEditor.App;

/// <summary>A file of one of this repository's releases on GitHub, as it is known before it is downloaded.</summary>
/// <param name="Version">The release's version ("1.154.0"; its tag is "v1.154.0").</param>
/// <param name="Name">The file's name on the release.</param>
/// <param name="Size">Its size in bytes: not one more is taken.</param>
/// <param name="Sha256">Its SHA-256, in lower-case hexadecimal.</param>
public sealed record ReleaseFile(string Version, string Name, long Size, string Sha256)
{
    /// <summary>The page of this repository's releases.</summary>
    public const string Releases = "https://github.com/Shuiei/valheim-world-editor/releases";

    /// <summary>Its address: on this repository's release, over HTTPS.</summary>
    public Uri Address => new($"{Releases}/download/v{Uri.EscapeDataString(Version)}/{Uri.EscapeDataString(Name)}");
}

/// <summary>Downloads a release's file (<see cref="ReleaseFiles.Fetch"/>, or the tests' own).</summary>
/// <param name="file">The file.</param>
/// <param name="to">Where it goes: there only once it is whole and checked.</param>
/// <param name="progress">Told the bytes had so far.</param>
/// <param name="cancel">Stops it; nothing is left behind.</param>
/// <exception cref="ReleaseFileException">It could not be had, or is not the file expected.</exception>
public delegate Task FetchReleaseFile(ReleaseFile file, string to, IProgress<long>? progress, CancellationToken cancel);

/// <summary>Asks for the version of the editor's latest release (<see cref="ReleaseFiles.Latest"/>, or the tests' own).</summary>
/// <param name="cancel">Stops it.</param>
public delegate Task<Version> AskLatestRelease(CancellationToken cancel);

/// <summary>Asks for what is known of a release's file before it is downloaded (<see cref="ReleaseFiles.Named"/>, or the tests' own).</summary>
/// <param name="version">The release's version.</param>
/// <param name="name">The file's name on it.</param>
/// <param name="cancel">Stops it.</param>
/// <exception cref="ReleaseFileException">It could not be known, or there is no such file.</exception>
public delegate Task<ReleaseFile> AskReleaseFile(string version, string name, CancellationToken cancel);

/// <summary>How this build of the editor downloads a release's file, and learns of a newer one.</summary>
public static class ReleaseFiles
{
    /// <summary>
    /// What downloads a release's file; null in a build made with <c>-p:Downloads=false</c>, which downloads nothing and
    /// offers nothing to download.
    /// </summary>
    /// <param name="handler">What sends the requests; the system's when null.</param>
    public static FetchReleaseFile? Fetch(HttpMessageHandler? handler = null) =>
#if NO_DOWNLOADS
        null;
#else
        async (file, to, progress, cancel) =>
        {
            using var download = new ReleaseDownload(handler);
            await download.Fetch(file, to, progress, cancel).ConfigureAwait(false);
        };
#endif

    /// <summary>
    /// What asks for the latest release's version; null in a build made with <c>-p:Downloads=false</c>, which asks nothing.
    /// </summary>
    /// <param name="handler">What sends the request; the system's when null.</param>
    /// <param name="patience">How long the answer is waited for; 30 seconds when null.</param>
    public static AskLatestRelease? Latest(HttpMessageHandler? handler = null, TimeSpan? patience = null) =>
#if NO_DOWNLOADS
        null;
#else
        cancel => LatestRelease.Ask(handler, patience, cancel);
#endif

    /// <summary>
    /// What asks GitHub for the size and SHA-256 of a release's file; null in a build made with <c>-p:Downloads=false</c>.
    /// </summary>
    /// <param name="handler">What sends the request; the system's when null.</param>
    public static AskReleaseFile? Named(HttpMessageHandler? handler = null) =>
#if NO_DOWNLOADS
        null;
#else
        (version, name, cancel) => ReleaseAssets.Ask(handler, version, name, cancel);
#endif
}

/// <summary>Why a release's file could not be had.</summary>
public enum ReleaseFileTrouble
{
    /// <summary>GitHub was not reached, or the connection stopped.</summary>
    Offline,

    /// <summary>The release has no such file (or is not there yet).</summary>
    NotThere,

    /// <summary>The server refused, or led to an address that is not HTTPS.</summary>
    Refused,

    /// <summary>What came is not the file expected: another size, another SHA-256, or not readable.</summary>
    Damaged,
}

/// <summary>A release's file could not be had: why, and in the language in use as its message.</summary>
/// <param name="trouble">Why.</param>
/// <param name="message">The same, to show.</param>
/// <param name="inner">What failed underneath, if anything.</param>
public sealed class ReleaseFileException(ReleaseFileTrouble trouble, string message, Exception? inner = null) : Exception(message, inner)
{
    /// <summary>Why it could not be had.</summary>
    public ReleaseFileTrouble Trouble { get; } = trouble;
}
