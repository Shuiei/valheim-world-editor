using TerrainEditor.App;
using Xunit;

namespace WorldEditor.Tests;

/// <summary>
/// The player's own game: what the log says of a bridge that does not answer (the start page asks every 2.5 seconds).
/// The rest of LocalGame is checked on a pretend home (HomeFolderTests).
/// </summary>
public sealed class LocalGameTests
{
    // Not a port: no other test's probe touches its reason.
    private const int NoPort = -1;

    // The log has a failure once for the same reason, not at every probe. Asked without a probe: on a slow computer a
    // closed port may time out once and refuse the next time, two reasons.
    [Fact]
    public void AProbesFailureIsNewOnlyWhenItsReasonChangesOrAfterAnAnswer()
    {
        Assert.True(LocalGame.IsNewFailure(NoPort, "refused"));
        Assert.False(LocalGame.IsNewFailure(NoPort, "refused"));
        Assert.True(LocalGame.IsNewFailure(NoPort, "timed out"));
        Assert.False(LocalGame.IsNewFailure(NoPort, "timed out"));

        LocalGame.ProbeAnswered(NoPort);
        Assert.True(LocalGame.IsNewFailure(NoPort, "timed out"));
    }

    [Fact]
    public async Task ABridgeThatDoesNotAnswerIsNotRunningAndIsLogged()
    {
        var closed = new LocalGame.Bridge("cfg", "here", FakeGame.FreePort(), "t");
        using var log = Log.Listen();

        Assert.Null(await LocalGame.FindRunning([closed]));
        Assert.Single(log.Lines, l => l.Contains($"while asking the bridge on port {closed.Port} whether the game runs", StringComparison.Ordinal));
    }
}
