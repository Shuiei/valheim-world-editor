namespace TerrainEditor.App;

/// <summary>
/// Asks GitHub which release of the editor is the latest: only where the page of the latest release leads, whose address
/// ends with its version. Nothing is downloaded, and nothing is said of the computer or of this editor but its name.
/// Left out of a build made with <c>-p:Downloads=false</c>.
/// </summary>
internal static class LatestRelease
{
    /// <summary>The page that leads to the latest release's.</summary>
    internal static readonly Uri Page = new($"{ReleaseFile.Releases}/latest");

    /// <summary>The latest release's version.</summary>
    /// <param name="handler">What sends the request, left open; the system's when null.</param>
    /// <param name="patience">How long the answer is waited for; 30 seconds when null.</param>
    /// <param name="cancel">Stops it.</param>
    /// <exception cref="HttpRequestException">GitHub was not reached.</exception>
    /// <exception cref="OperationCanceledException">It did not answer in time.</exception>
    /// <exception cref="InvalidDataException">Its answer names no version.</exception>
    public static async Task<Version> Ask(HttpMessageHandler? handler, TimeSpan? patience, CancellationToken cancel)
    {
        // Not followed: the address it leads to is the answer.
        using var http = new HttpClient(handler ?? new SocketsHttpHandler { AllowAutoRedirect = false }, disposeHandler: handler == null) { Timeout = patience ?? TimeSpan.FromSeconds(30) };
        using var request = new HttpRequestMessage(HttpMethod.Head, Page);
        request.Headers.UserAgent.ParseAdd("ValheimWorldEditor");
        using var answer = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancel).ConfigureAwait(false);
        return VersionAt(answer.Headers.Location)
            ?? throw new InvalidDataException($"GitHub's answer ({(int)answer.StatusCode}) names no latest version of the editor");
    }

    /// <summary>The version of the release at an address of this repository ("…/releases/tag/v1.2.3"); null for any other address.</summary>
    /// <param name="address">The address.</param>
    private static Version? VersionAt(Uri? address)
    {
        const string Tag = ReleaseFile.Releases + "/tag/v";
        if (address == null)
        {
            return null;
        }
        string full = new Uri(Page, address).AbsoluteUri;
        return full.StartsWith(Tag, StringComparison.Ordinal) && Version.TryParse(full.AsSpan(Tag.Length), out var version) && version is { Build: >= 0, Revision: < 0 }
            ? version : null;
    }
}
