using System.Net;
using TerrainEditor.App;
using Xunit;

namespace WorldEditor.Tests;

/// <summary>
/// Downloading a release's file: from this repository's release over HTTPS, whole and with the SHA-256 expected or not at
/// all, with nothing left behind when it fails, stops or is cancelled.
/// </summary>
public sealed class ReleaseDownloadTests : IDisposable
{
    private static readonly byte[] Bytes = [.. Enumerable.Range(0, 300_000).Select(i => (byte)(i * 7))];
    private static readonly ReleaseFile File1 = ReleaseAnswers.File("a file.zip", Bytes);
    private readonly string _dir = Directory.CreateTempSubdirectory("vwe-download-").FullName;

    /// <summary>Where the file goes.</summary>
    private string To => Path.Combine(_dir, "file.zip");

    /// <inheritdoc/>
    public void Dispose() => Directory.Delete(_dir, true);

    /// <summary>Downloads the file from these answers.</summary>
    private async Task Fetch(HttpMessageHandler answers, ReleaseFile? file = null, IProgress<long>? progress = null, TimeSpan? patience = null, CancellationToken cancel = default)
    {
        using var download = new ReleaseDownload(answers, patience);
        await download.Fetch(file ?? File1, To, progress, cancel);
    }

    /// <summary>The download fails for this reason, and leaves nothing.</summary>
    private async Task Fails(ReleaseFileTrouble trouble, HttpMessageHandler answers, ReleaseFile? file = null, TimeSpan? patience = null)
    {
        var ex = await Assert.ThrowsAsync<ReleaseFileException>(() => Fetch(answers, file, patience: patience, cancel: TestContext.Current.CancellationToken));
        Assert.Equal(trouble, ex.Trouble);
        Assert.NotEmpty(ex.Message);
        Assert.Empty(Directory.GetFileSystemEntries(_dir));
    }

    [Fact]
    public async Task AFileComesWholeFromThisRepositorysRelease()
    {
        using var answers = new ReleaseAnswers(_ => new ByteArrayContent(Bytes));
        var said = new Told();
        await File.WriteAllTextAsync(To, "the one before", TestContext.Current.CancellationToken);
        await Fetch(answers, progress: said, cancel: TestContext.Current.CancellationToken);
        Assert.Equal(Bytes, await File.ReadAllBytesAsync(To, TestContext.Current.CancellationToken));
        Assert.Equal([To], Directory.GetFileSystemEntries(_dir));
        Assert.Equal("https://github.com/Shuiei/valheim-world-editor/releases/download/v1.2.3/a%20file.zip", Assert.Single(answers.Asked).AbsoluteUri);
        Assert.Equal(Bytes.Length, said.Had[^1]);
        Assert.Equal(said.Had.Order(), said.Had);
    }

    [Fact]
    public async Task TheAppsOwnDownloadIsTheSame()
    {
        using var answers = new ReleaseAnswers(_ => ReleaseAnswers.Unsized(Bytes));
        await ReleaseFiles.Fetch(answers)!(File1, To, null, TestContext.Current.CancellationToken);
        Assert.Equal(Bytes, await File.ReadAllBytesAsync(To, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task AnythingButTheFileExpectedIsDamaged()
    {
        byte[] changed = [.. Bytes];
        changed[1000] ^= 1;
        await Fails(ReleaseFileTrouble.Damaged, new ReleaseAnswers(_ => new ByteArrayContent(changed)));
        // Another size: said beforehand, or found out while it comes (never more than the file has is taken).
        await Fails(ReleaseFileTrouble.Damaged, new ReleaseAnswers(_ => new ByteArrayContent(Bytes[1..])));
        await Fails(ReleaseFileTrouble.Damaged, new ReleaseAnswers(_ => ReleaseAnswers.Unsized(Bytes[1..])));
        await Fails(ReleaseFileTrouble.Damaged, new ReleaseAnswers(_ => ReleaseAnswers.Unsized([.. Bytes, 1])));
    }

    [Fact]
    public async Task AFileNotThereARefusalAndAnAddressThatIsNotSecureAreSaidApart()
    {
        await Fails(ReleaseFileTrouble.NotThere, new ReleaseAnswers(_ => new ByteArrayContent([])) { Status = HttpStatusCode.NotFound });
        await Fails(ReleaseFileTrouble.Refused, new ReleaseAnswers(_ => new ByteArrayContent([])) { Status = HttpStatusCode.TooManyRequests });
        await Fails(ReleaseFileTrouble.Refused, new ReleaseAnswers(_ => new ByteArrayContent(Bytes)) { From = new UriBuilder(Uri.UriSchemeHttp, "files.example").Uri });
    }

    [Fact]
    public async Task NoConnectionABrokenOneAndASilentOneAreOffline()
    {
        await Fails(ReleaseFileTrouble.Offline, new ReleaseAnswers(_ => throw new HttpRequestException("no route")));
        await Fails(ReleaseFileTrouble.Offline, new ReleaseAnswers(_ => new StreamContent(new Halting(Bytes[..1000], new IOException("reset")))));
        await Fails(ReleaseFileTrouble.Offline, new ReleaseAnswers(_ => new StreamContent(new Halting(Bytes[..1000], null))), patience: TimeSpan.FromMilliseconds(100));
    }

    [Fact]
    public async Task ACancelledDownloadStopsAndLeavesNothing()
    {
        using var cancel = new CancellationTokenSource();
        var stop = new Told { Then = cancel.Cancel };
        using var answers = new ReleaseAnswers(_ => new StreamContent(new Halting(Bytes[..1000], null)));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Fetch(answers, progress: stop, cancel: cancel.Token));
        Assert.Empty(Directory.GetFileSystemEntries(_dir));
    }

    /// <summary>What a download said, at once (Progress would say it later, on another thread).</summary>
    private sealed class Told : IProgress<long>
    {
        /// <summary>The bytes had, each time.</summary>
        public List<long> Had { get; } = [];

        /// <summary>Done each time.</summary>
        public Action? Then { get; init; }

        /// <inheritdoc/>
        public void Report(long value)
        {
            Had.Add(value);
            Then?.Invoke();
        }
    }

    /// <summary>A connection that gives a few bytes, then breaks, or says nothing more.</summary>
    /// <param name="first">What it gives.</param>
    /// <param name="breaks">How it breaks; null: it stays silent.</param>
    private sealed class Halting(byte[] first, Exception? breaks) : MemoryStream(first)
    {
        /// <inheritdoc/>
        public override bool CanSeek => false;

        /// <inheritdoc/>
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            int n = await base.ReadAsync(buffer, cancellationToken);
            if (n > 0)
            {
                return n;
            }
            if (breaks != null)
            {
                throw breaks;
            }
            await Task.Delay(Timeout.Infinite, cancellationToken);
            return 0;
        }
    }
}
