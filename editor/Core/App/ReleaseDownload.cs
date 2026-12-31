using System.Buffers;
using System.Net;
using System.Security.Cryptography;

namespace TerrainEditor.App;

/// <summary>
/// Downloads files of this repository's releases (<see cref="ReleaseFile"/>): over HTTPS only, never more bytes than
/// the file has, under a temporary name until its size and SHA-256 are the ones expected. Left out of a build made
/// with <c>-p:Downloads=false</c>.
/// </summary>
/// <param name="handler">What sends the requests, left open; the system's when null.</param>
/// <param name="patience">How long the server may stay silent before it counts as gone; 30 seconds when null.</param>
public sealed class ReleaseDownload(HttpMessageHandler? handler = null, TimeSpan? patience = null) : IDisposable
{
    /// <summary>How much is read at a time.</summary>
    private const int Chunk = 128 * 1024;

    /// <summary>How long the server may stay silent before it counts as gone.</summary>
    private readonly TimeSpan _patience = patience ?? TimeSpan.FromSeconds(30);

    /// <summary>The connection. No time limit on the whole: a slow one may take minutes, and can be cancelled.</summary>
    private readonly HttpClient _http = new(handler ?? new SocketsHttpHandler(), disposeHandler: handler == null) { Timeout = Timeout.InfiniteTimeSpan };

    /// <summary>
    /// Downloads a file: to a temporary name beside <paramref name="to"/>, moved there once it is whole and checked. The
    /// temporary file is deleted when anything fails, or when it is cancelled.
    /// </summary>
    /// <param name="file">The file.</param>
    /// <param name="to">Where it goes (a file there is replaced).</param>
    /// <param name="progress">Told the bytes had so far.</param>
    /// <param name="cancel">Stops it (<c>OperationCanceledException</c>).</param>
    /// <exception cref="ReleaseFileException">It could not be had, or is not the file expected.</exception>
    public async Task Fetch(ReleaseFile file, string to, IProgress<long>? progress, CancellationToken cancel)
    {
        string part = $"{to}.{Guid.NewGuid():N}.part";
        using var silence = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        try
        {
            using var answer = await Ask(file, silence).ConfigureAwait(false);
            await Take(answer, file, part, progress, silence).ConfigureAwait(false);
            File.Move(part, to, overwrite: true);
        }
        catch (OperationCanceledException ex) when (!cancel.IsCancellationRequested)
        {
            throw Offline(ex);
        }
        finally
        {
            File.Delete(part);
        }
    }

    /// <summary>Asks for the file: the server's answer once it is the file's, checked to be so.</summary>
    /// <param name="file">The file.</param>
    /// <param name="silence">Cancelled when the server stays silent.</param>
    private async Task<HttpResponseMessage> Ask(ReleaseFile file, CancellationTokenSource silence)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, file.Address);
        request.Headers.UserAgent.ParseAdd("ValheimWorldEditor");
        HttpResponseMessage answer;
        try
        {
            silence.CancelAfter(_patience);
            answer = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, silence.Token).ConfigureAwait(false);
        }
        catch (HttpRequestException ex)
        {
            throw Offline(ex);
        }
        if (Refusal(answer, file) is { } refusal)
        {
            answer.Dispose();
            throw refusal;
        }
        return answer;
    }

    /// <summary>Why an answer is not the file's; null when it is.</summary>
    /// <param name="answer">The server's answer.</param>
    /// <param name="file">The file asked for.</param>
    private static ReleaseFileException? Refusal(HttpResponseMessage answer, ReleaseFile file)
    {
        // GitHub sends on to its file server: the address answered from, once followed, must be HTTPS as well.
        if (answer.RequestMessage?.RequestUri is { } from && from.Scheme != Uri.UriSchemeHttps)
        {
            return new ReleaseFileException(ReleaseFileTrouble.Refused, Lang.T("download.notSecure"));
        }
        if (answer.StatusCode == HttpStatusCode.NotFound)
        {
            return new ReleaseFileException(ReleaseFileTrouble.NotThere, Lang.T("download.notThere", file.Version));
        }
        if (!answer.IsSuccessStatusCode)
        {
            return new ReleaseFileException(ReleaseFileTrouble.Refused, Lang.T("download.refused", (int)answer.StatusCode));
        }
        return answer.Content.Headers.ContentLength is { } length && length != file.Size ? Damaged() : null;
    }

    /// <summary>Takes the file's bytes to a temporary file, and checks them.</summary>
    /// <param name="answer">The server's answer.</param>
    /// <param name="file">The file.</param>
    /// <param name="part">The temporary file.</param>
    /// <param name="progress">Told the bytes had so far.</param>
    /// <param name="silence">Cancelled when the server stays silent.</param>
    private async Task Take(HttpResponseMessage answer, ReleaseFile file, string part, IProgress<long>? progress, CancellationTokenSource silence)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        byte[] buffer = ArrayPool<byte>.Shared.Rent(Chunk);
        try
        {
            long had = 0;
            await using var to = new FileStream(part, FileMode.CreateNew, FileAccess.Write);
            await using var from = await answer.Content.ReadAsStreamAsync(silence.Token).ConfigureAwait(false);
            while (await Read(from, buffer, silence).ConfigureAwait(false) is int n and > 0)
            {
                had += n;
                if (had > file.Size)
                {
                    throw Damaged();
                }
                hash.AppendData(buffer, 0, n);
                await to.WriteAsync(buffer.AsMemory(0, n), silence.Token).ConfigureAwait(false);
                progress?.Report(had);
            }
            if (had != file.Size || !Convert.ToHexStringLower(hash.GetHashAndReset()).Equals(file.Sha256, StringComparison.OrdinalIgnoreCase))
            {
                throw Damaged();
            }
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    /// <summary>The next bytes from the server; a connection that breaks is <see cref="ReleaseFileTrouble.Offline"/>, not a problem of the disk.</summary>
    /// <param name="from">The server's answer.</param>
    /// <param name="buffer">Where they go.</param>
    /// <param name="silence">Cancelled when the server stays silent: given its whole time again here.</param>
    private async Task<int> Read(Stream from, byte[] buffer, CancellationTokenSource silence)
    {
        silence.CancelAfter(_patience);
        try
        {
            return await from.ReadAsync(buffer.AsMemory(0, Chunk), silence.Token).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or HttpRequestException)
        {
            throw Offline(ex);
        }
    }

    /// <summary>GitHub was not reached, or the connection stopped.</summary>
    /// <param name="ex">What failed.</param>
    private static ReleaseFileException Offline(Exception ex) => new(ReleaseFileTrouble.Offline, Lang.T("download.offline"), ex);

    /// <summary>What came is not the file expected.</summary>
    private static ReleaseFileException Damaged() => new(ReleaseFileTrouble.Damaged, Lang.T("download.damaged"));

    /// <inheritdoc/>
    public void Dispose() => _http.Dispose();
}
