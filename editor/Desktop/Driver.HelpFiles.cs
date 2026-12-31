using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using TerrainEditor.App;

namespace TerrainEditor.Desktop;

/// <summary>The command that gives the translated Help's files from a folder, as if they were on GitHub.</summary>
public static partial class Driver
{
    /// <summary>The 'helpfiles' command (see the class summary).</summary>
    /// <param name="call">The command as given.</param>
    private static async Task<string> CmdHelpFiles(Call call)
    {
        if (call.Args is not [var release, var lang, .. var late])
        {
            throw new ArgumentException("helpfiles <release folder> <lang folder> [ms]");
        }
        int wait = late is [var ms] ? int.Parse(ms, CultureInfo.InvariantCulture) : 0;
        string start = TranslatedHelp.FileName(BuildInfo.Version, ""), before = start[..^".zip".Length];
        var files = new List<TranslatedHelpFile>();
        foreach (string file in Directory.EnumerateFiles(release, before + "*.zip").Order(StringComparer.Ordinal))
        {
            byte[] bytes = await File.ReadAllBytesAsync(file);
            string code = Path.GetFileNameWithoutExtension(file)[before.Length..];
            files.Add(new(code, new(BuildInfo.Version, Path.GetFileName(file), bytes.Length, Convert.ToHexStringLower(SHA256.HashData(bytes)))));
        }
        TranslatedHelp.FolderOverride = Path.GetFullPath(lang);
        HelpDocs.Refresh();
        HelpDownloads.Shared = new HelpDownloads(BuildInfo.Version, files, ReleaseFiles.Fetch(new FolderRelease(release, wait))) { Settings = call.W.Settings };
        call.W.ShowNewStart();
        return State(call.W);
    }

    /// <summary>Answers a release's files from a folder; one that is not in it is not on the release (404).</summary>
    /// <param name="folder">The folder.</param>
    /// <param name="wait">The milliseconds each piece comes late.</param>
    private sealed class FolderRelease(string folder, int wait) : HttpMessageHandler
    {
        /// <inheritdoc/>
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            string file = Path.Combine(folder, Path.GetFileName(request.RequestUri!.LocalPath));
            return Task.FromResult(File.Exists(file)
                ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(new LateFile(file, wait)), RequestMessage = request }
                : new HttpResponseMessage(HttpStatusCode.NotFound) { RequestMessage = request });
        }
    }

    /// <summary>A file read in pieces that each come late, as over a slow connection.</summary>
    /// <param name="file">The file.</param>
    /// <param name="wait">The milliseconds each piece comes late.</param>
    private sealed class LateFile(string file, int wait) : FileStream(file, FileMode.Open, FileAccess.Read)
    {
        /// <inheritdoc/>
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (wait > 0)
            {
                await Task.Delay(wait, cancellationToken).ConfigureAwait(false);
            }
            return await base.ReadAsync(buffer, cancellationToken).ConfigureAwait(false);
        }
    }
}
