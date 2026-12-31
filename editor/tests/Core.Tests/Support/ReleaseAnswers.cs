using System.Net;
using System.Security.Cryptography;
using TerrainEditor.App;

namespace WorldEditor.Tests;

/// <summary>GitHub's answers for the download tests, made here: nothing goes to the network.</summary>
/// <param name="answer">The answer to a request.</param>
public sealed class ReleaseAnswers(Func<HttpRequestMessage, HttpContent> answer) : HttpMessageHandler
{
    /// <summary>The addresses asked for.</summary>
    public List<Uri> Asked { get; } = [];

    /// <summary>The answers' status.</summary>
    public HttpStatusCode Status { get; init; } = HttpStatusCode.OK;

    /// <summary>The address answered from, once followed; null: the one asked.</summary>
    public Uri? From { get; init; }

    /// <summary>A release's file with these bytes.</summary>
    /// <param name="name">Its name.</param>
    /// <param name="bytes">What is in it.</param>
    public static ReleaseFile File(string name, byte[] bytes) => new("1.2.3", name, bytes.Length, Convert.ToHexStringLower(SHA256.HashData(bytes)));

    /// <summary>An answer whose length is not said beforehand.</summary>
    /// <param name="bytes">What is in it.</param>
    public static HttpContent Unsized(byte[] bytes) => new StreamContent(new Unseekable(bytes));

    /// <inheritdoc/>
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Asked.Add(request.RequestUri!);
        var said = new HttpResponseMessage(Status) { Content = answer(request), RequestMessage = request };
        if (From != null)
        {
            request.RequestUri = From;
        }
        return Task.FromResult(said);
    }

    /// <summary>Bytes read once, their number unknown.</summary>
    private sealed class Unseekable(byte[] bytes) : MemoryStream(bytes)
    {
        /// <inheritdoc/>
        public override bool CanSeek => false;
    }
}
