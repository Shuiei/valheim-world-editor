using TerrainEditor.App;
using Xunit;

namespace WorldEditor.Tests;

/// <summary>
/// The token of the connection for Claude (ClaudeTokens): in the password store, out of settings.json; in the file only
/// where there is no store, or as long as the store does not take it.
/// </summary>
[Collection("DataDir")]
public sealed class ClaudeTokensTests : AppSettingsTestBase, IDisposable
{
    private readonly StandInStore _store = new();
    private readonly string? _settings = AppSettings.PathOverride;

    /// <summary>The settings file is this test's own.</summary>
    public ClaudeTokensTests() => AppSettings.PathOverride = Path.Combine(Data, "settings.json");

    /// <inheritdoc/>
    void IDisposable.Dispose()
    {
        AppSettings.PathOverride = _settings;
        _store.Dispose();
        Dispose();
    }

    private string Text => File.ReadAllText(Path.Combine(Data, "settings.json"));

    private AppSettings FromBefore()
    {
        File.WriteAllText(Path.Combine(Data, "settings.json"), """{"ClaudeConnect":true,"ClaudeToken":"token-from-before"}""");
        return AppSettings.Load();
    }

    [Fact]
    public async Task ATokenFromBeforeMovesToTheStore()
    {
        var settings = FromBefore();
        Assert.Equal(("token-from-before", true, false), (settings.ClaudeToken, settings.ClaudeTokenInFile, settings.ClaudeTokenKept));

        Assert.Null((await ClaudeTokens.Keep(settings)).Trouble);

        Assert.DoesNotContain("token-from-before", Text);
        var later = AppSettings.Load();
        Assert.Equal((null, true, false), (later.ClaudeToken, later.ClaudeTokenKept, later.ClaudeTokenInFile));
        Assert.Null((await ClaudeTokens.Read(later)).Trouble);
        Assert.Equal("token-from-before", later.ClaudeToken);
        // Read once.
        _store.Asked.Clear();
        await ClaudeTokens.Read(later);
        await ClaudeTokens.Keep(later);
        Assert.Empty(_store.Asked);
    }

    [Theory]
    [InlineData(SecretTrouble.NoStore)]
    [InlineData(SecretTrouble.Locked)]
    public async Task ATokenTheStoreDoesNotTakeStaysInTheFile(SecretTrouble trouble)
    {
        var settings = FromBefore();
        _store.Trouble = trouble;

        Assert.Equal(trouble, (await ClaudeTokens.Keep(settings)).Trouble);
        settings.Save();

        Assert.Equal(("token-from-before", true), (AppSettings.Load().ClaudeToken, AppSettings.Load().ClaudeTokenInFile));
    }

    [Theory]
    [InlineData(SecretTrouble.NoStore, true)]
    [InlineData(SecretTrouble.NoAnswer, false)]
    public async Task ANewTokenIsInTheFileOnlyWhereThereIsNoStore(SecretTrouble trouble, bool written)
    {
        var settings = new AppSettings { ClaudeConnect = true };
        ClaudeTokens.Replace(settings, "new-token");
        _store.Trouble = trouble;

        await ClaudeTokens.Keep(settings);
        settings.Save();

        Assert.Equal(written, Text.Contains("new-token", StringComparison.Ordinal));
        Assert.Equal("new-token", settings.ClaudeToken);
    }

    [Fact]
    public async Task ATokenThatCannotBeReadIsSaidAndStaysKept()
    {
        var settings = new AppSettings { ClaudeTokenKept = true };

        Assert.Equal(SecretTrouble.Gone, (await ClaudeTokens.Read(settings)).Trouble);
        _store.Trouble = SecretTrouble.Locked;
        Assert.Equal(SecretTrouble.Locked, (await ClaudeTokens.Read(settings)).Trouble);

        Assert.Equal((null, true), (settings.ClaudeToken, settings.ClaudeTokenKept));
    }

    // An older editor makes and writes a token of its own: it is the one Claude was given last.
    [Fact]
    public void ATokenInTheFileCountsOverTheOneKept()
    {
        File.WriteAllText(Path.Combine(Data, "settings.json"), """{"ClaudeToken":"newer","ClaudeTokenKept":true}""");

        var settings = AppSettings.Load();

        Assert.Equal(("newer", false), (settings.ClaudeToken, settings.ClaudeTokenKept));
    }
}
