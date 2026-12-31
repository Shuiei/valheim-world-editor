using System.Net;
using TerrainEditor.App;
using Xunit;

namespace WorldEditor.Tests;

/// <summary>What GitHub says of a release's file: its size and SHA-256, and nothing taken for them that is not.</summary>
public sealed class ReleaseAssetsTests
{
    /// <summary>A SHA-256.</summary>
    private static readonly string Sha = new('a', 64);

    /// <summary>GitHub's list with one file.</summary>
    private static string List(string digest, long size = 12) =>
        $$"""{"tag_name":"v1.2.3","assets":[{"name":"other.zip","size":1,"digest":null},{"name":"editor.zip","size":{{size}},"digest":{{digest}}}]}""";

    /// <summary>Asks for editor.zip of version 1.2.3.</summary>
    private static Task<ReleaseFile> Ask(HttpMessageHandler github, string name = "editor.zip") =>
        ReleaseFiles.Named(github)!("1.2.3", name, TestContext.Current.CancellationToken);

    [Fact]
    public async Task AFileIsKnownByItsSizeAndSha()
    {
        using var github = new Says(HttpStatusCode.OK, List($"\"sha256:{Sha}\""));
        Assert.Equal(new ReleaseFile("1.2.3", "editor.zip", 12, Sha), await Ask(github));
        var asked = Assert.IsType<HttpRequestMessage>(github.Asked);
        Assert.Equal("https://api.github.com/repos/Shuiei/valheim-world-editor/releases/tags/v1.2.3", asked.RequestUri!.AbsoluteUri);
        // Its name alone: nothing of the user.
        var header = Assert.Single(asked.Headers);
        Assert.Equal(("User-Agent", "ValheimWorldEditor"), (header.Key, Assert.Single(header.Value)));
    }

    [Theory]
    [InlineData("null", 12)]
    [InlineData("\"md5:0123\"", 12)]
    [InlineData("\"sha256:0123\"", 12)]
    [InlineData("SHA", 0)]
    public async Task AFileWithoutThemIsNotThereYet(string digest, long size)
    {
        using var github = new Says(HttpStatusCode.OK, List(digest.Replace("SHA", $"\"sha256:{Sha}\""), size));
        Assert.Equal(ReleaseFileTrouble.NotThere, (await Assert.ThrowsAsync<ReleaseFileException>(() => Ask(github))).Trouble);
    }

    [Fact]
    public async Task AFileOrAReleaseThatIsNotThereIsSaid()
    {
        using var github = new Says(HttpStatusCode.OK, List($"\"sha256:{Sha}\""));
        Assert.Equal(ReleaseFileTrouble.NotThere, (await Assert.ThrowsAsync<ReleaseFileException>(() => Ask(github, "none.zip"))).Trouble);
        using var none = new Says(HttpStatusCode.NotFound, "{}");
        Assert.Equal(ReleaseFileTrouble.NotThere, (await Assert.ThrowsAsync<ReleaseFileException>(() => Ask(none))).Trouble);
    }

    [Theory]
    [InlineData("not a list")]
    [InlineData("{}")]
    [InlineData("""{"assets":[{"name":5}]}""")]
    [InlineData("""{"assets":[{"name":"editor.zip","size":1.5}]}""")]
    public async Task AnAnswerThatIsNoListIsRefused(string answer)
    {
        using var github = new Says(HttpStatusCode.OK, answer);
        Assert.Equal(ReleaseFileTrouble.Damaged, (await Assert.ThrowsAsync<ReleaseFileException>(() => Ask(github))).Trouble);
    }

    [Fact]
    public async Task ARefusalAndNoConnectionAreSaid()
    {
        using var busy = new Says(HttpStatusCode.Forbidden, "{}");
        var refused = await Assert.ThrowsAsync<ReleaseFileException>(() => Ask(busy));
        Assert.Equal(ReleaseFileTrouble.Refused, refused.Trouble);
        Assert.Contains("403", refused.Message);
        using var away = new Says(null, "");
        Assert.Equal(ReleaseFileTrouble.Offline, (await Assert.ThrowsAsync<ReleaseFileException>(() => Ask(away))).Trouble);
    }

    /// <summary>GitHub's answer; null: it is not reached.</summary>
    private sealed class Says(HttpStatusCode? status, string body) : HttpMessageHandler
    {
        /// <summary>What was asked.</summary>
        public HttpRequestMessage? Asked { get; private set; }

        /// <inheritdoc/>
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Asked = request;
            return status is { } code
                ? Task.FromResult(new HttpResponseMessage(code) { RequestMessage = request, Content = new StringContent(body) })
                : Task.FromException<HttpResponseMessage>(new HttpRequestException("no route"));
        }
    }
}
