using System.Net;
using TerrainEditor.App;
using Xunit;

namespace WorldEditor.Tests;

/// <summary>Asking GitHub for the editor's latest version: read from where the latest release's page leads, and from nothing else.</summary>
public sealed class LatestReleaseTests
{
    /// <summary>Asks these answers.</summary>
    private static Task<Version> Ask(HttpMessageHandler answers, TimeSpan? patience = null) =>
        ReleaseFiles.Latest(answers, patience)!(TestContext.Current.CancellationToken);

    [Theory]
    [InlineData("https://github.com/Shuiei/valheim-world-editor/releases/tag/v1.200.3")]
    [InlineData("/Shuiei/valheim-world-editor/releases/tag/v1.200.3")]
    public async Task TheVersionIsTheOneTheLatestReleasesPageLeadsTo(string to)
    {
        using var github = new Leads(to);
        Assert.Equal(new Version(1, 200, 3), await Ask(github));
        var asked = Assert.IsType<HttpRequestMessage>(github.Asked);
        Assert.Equal(HttpMethod.Head, asked.Method);
        Assert.Equal("https://github.com/Shuiei/valheim-world-editor/releases/latest", asked.RequestUri!.AbsoluteUri);
        // Its name alone: neither the version, nor the system, nor anything of the user.
        var header = Assert.Single(asked.Headers);
        Assert.Equal(("User-Agent", "ValheimWorldEditor"), (header.Key, Assert.Single(header.Value)));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("https://github.com/Shuiei/valheim-world-editor/releases")]
    [InlineData("https://github.com/Shuiei/valheim-world-editor/releases/tag/v1.2")]
    [InlineData("https://github.com/Shuiei/valheim-world-editor/releases/tag/v1.2.3.4")]
    [InlineData("https://github.com/Shuiei/valheim-world-editor/releases/tag/v1.2.3-beta")]
    [InlineData("https://github.com/someone/else/releases/tag/v9.9.9")]
    public async Task AnyOtherAnswerNamesNoVersion(string? to)
    {
        using var github = new Leads(to);
        await Assert.ThrowsAsync<InvalidDataException>(() => Ask(github));
    }

    [Fact]
    public async Task AnAddressThatIsNotSecureNamesNoVersion()
    {
        using var github = new Leads(new UriBuilder(Uri.UriSchemeHttp, "github.com") { Path = "Shuiei/valheim-world-editor/releases/tag/v9.9.9" }.Uri.AbsoluteUri);
        await Assert.ThrowsAsync<InvalidDataException>(() => Ask(github));
    }

    [Fact]
    public async Task ASilentGitHubIsNotWaitedForLong()
    {
        using var github = new Leads(null) { Silent = true };
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Ask(github, TimeSpan.FromMilliseconds(50)));
    }

    /// <summary>GitHub's answer: leads to another page, says nothing of one, or never comes.</summary>
    /// <param name="to">Where it leads; null: nowhere.</param>
    private sealed class Leads(string? to) : HttpMessageHandler
    {
        /// <summary>What was asked.</summary>
        public HttpRequestMessage? Asked { get; private set; }

        /// <summary>Whether no answer comes.</summary>
        public bool Silent { get; init; }

        /// <inheritdoc/>
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Asked = request;
            if (Silent)
            {
                await Task.Delay(Timeout.Infinite, cancellationToken);
            }
            var answer = new HttpResponseMessage(to == null ? HttpStatusCode.NotFound : HttpStatusCode.Found) { RequestMessage = request };
            answer.Headers.Location = to == null ? null : new Uri(to, UriKind.RelativeOrAbsolute);
            return answer;
        }
    }
}
