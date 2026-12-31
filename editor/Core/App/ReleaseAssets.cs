using System.Net;
using System.Text.Json;

namespace TerrainEditor.App;

/// <summary>
/// Asks GitHub about a file of one of this repository's releases before it is downloaded: its size and SHA-256, as GitHub
/// counted them when it was put there. Left out of a build made with <c>-p:Downloads=false</c>.
/// </summary>
internal static class ReleaseAssets
{
    /// <summary>GitHub's list of a release's files, before its tag.</summary>
    internal const string Tags = "https://api.github.com/repos/Shuiei/valheim-world-editor/releases/tags/v";

    /// <summary>How a SHA-256 starts in GitHub's list.</summary>
    private const string Sha = "sha256:";

    /// <summary>The most the list may weigh, in bytes.</summary>
    private const int MostBytes = 4_000_000;

    /// <summary>A release's file, as it is known before it is downloaded.</summary>
    /// <param name="handler">What sends the request, left open; the system's when null.</param>
    /// <param name="version">The release's version.</param>
    /// <param name="name">The file's name on it.</param>
    /// <param name="cancel">Stops it.</param>
    /// <exception cref="ReleaseFileException">GitHub was not reached or refused, or the release has no such file.</exception>
    public static async Task<ReleaseFile> Ask(HttpMessageHandler? handler, string version, string name, CancellationToken cancel)
    {
        using var http = new HttpClient(handler ?? new SocketsHttpHandler(), disposeHandler: handler == null) { Timeout = TimeSpan.FromSeconds(30), MaxResponseContentBufferSize = MostBytes };
        using var request = new HttpRequestMessage(HttpMethod.Get, Tags + Uri.EscapeDataString(version));
        request.Headers.UserAgent.ParseAdd("ValheimWorldEditor");
        try
        {
            using var answer = await http.SendAsync(request, cancel).ConfigureAwait(false);
            if (answer.StatusCode == HttpStatusCode.NotFound)
            {
                throw NotThere(version);
            }
            if (!answer.IsSuccessStatusCode)
            {
                throw new ReleaseFileException(ReleaseFileTrouble.Refused, Lang.T("download.refused", (int)answer.StatusCode));
            }
            return Listed(await answer.Content.ReadAsStringAsync(cancel).ConfigureAwait(false), version, name) ?? throw NotThere(version);
        }
        catch (Exception ex) when (ex is HttpRequestException || (ex is OperationCanceledException && !cancel.IsCancellationRequested))
        {
            throw new ReleaseFileException(ReleaseFileTrouble.Offline, Lang.T("download.offline"), ex);
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or KeyNotFoundException or FormatException)
        {
            // Not the list expected.
            throw new ReleaseFileException(ReleaseFileTrouble.Damaged, Lang.T("download.damaged"), ex);
        }
    }

    /// <summary>A file in GitHub's list; null when it is not there, or not whole yet (still being put on the release).</summary>
    /// <param name="list">The list (JSON).</param>
    /// <param name="version">The release's version.</param>
    /// <param name="name">The file's name.</param>
    private static ReleaseFile? Listed(string list, string version, string name)
    {
        using var release = JsonDocument.Parse(list);
        foreach (var file in release.RootElement.GetProperty("assets").EnumerateArray())
        {
            if (file.GetProperty("name").GetString() == name)
            {
                return file.GetProperty("size").GetInt64() is > 0 and var size
                    && file.GetProperty("digest").GetString() is { Length: 71 } digest && digest.StartsWith(Sha, StringComparison.Ordinal)
                    ? new ReleaseFile(version, name, size, digest[Sha.Length..]) : null;
            }
        }
        return null;
    }

    /// <summary>The release, or its file, is not there.</summary>
    /// <param name="version">The release's version.</param>
    private static ReleaseFileException NotThere(string version) => new(ReleaseFileTrouble.NotThere, Lang.T("download.notThere", version));
}
