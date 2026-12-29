using TerrainEditor.App;
using Xunit;

namespace WorldEditor.Tests;

/// <summary>
/// The saved servers' passwords and tokens (ServerConfig.Secrets): in the password store, never in servers.cfg; moved
/// there out of an older file without losing one, whatever goes wrong; and removed from it when a server is forgotten.
/// </summary>
[Collection("DataDir")]
public sealed class ServerConfigSecretsTests : AppSettingsTestBase, IDisposable
{
    private const string Old = """
        # Valheim World Editor: dedicated servers, saved after connecting. Edit or delete freely.
        # Password is only kept when "Save password" was ticked (plain text: keep this file private).

        # my own note
        [Friends]
        Host = my.server.example
        User = anna
        Password =  pass = #1 
        Token = token-of-anna
        Colour = blue

        [Friends, as bob]
        Host = my.server.example
        User = bob
        Password = pass-of-bob
        Token =

        """;

    private readonly StandInStore _store = new();

    /// <inheritdoc/>
    void IDisposable.Dispose()
    {
        _store.Dispose();
        Dispose();
    }

    private static string Text => File.ReadAllText(ServerConfig.FilePath);

    /// <summary>A password's line in servers.cfg (put together, as analyzers take the whole line for a real password).</summary>
    private static string PasswordLine(string password) => string.Join(" = ", "Password", password);

    private static ServerConfig.Server Anna(string? password = "pw", string? token = "tk") =>
        new() { Name = "Friends", Host = "my.server.example", User = "anna", Password = password, Token = token };

    [Fact]
    public async Task NoSecretIsInTheFile()
    {
        Assert.Null((await ServerConfig.Remember(Anna("pw-made-up", "tk-made-up"))).Trouble);

        Assert.DoesNotContain("made-up", Text);
        Assert.Contains("PasswordKept = yes", Text);
        Assert.Contains("TokenKept = yes", Text);
        Assert.Equal("pw-made-up", _store.One("password of anna@my.server.example:22"));
        Assert.Equal("tk-made-up", _store.One("plugin token of anna@my.server.example:22"));
        Assert.Equal(0, ServerConfig.InPlainText());
    }

    [Fact]
    public async Task TwoAccountsOnOneAddressAndTwoWorldsHaveTheirOwn()
    {
        await ServerConfig.Remember(Anna("pass-one"));
        await ServerConfig.Remember(new ServerConfig.Server { Host = "my.server.example", User = "bob", Password = "pass-two" });
        await ServerConfig.Remember(new ServerConfig.Server { Host = "my.server.example", User = "bob", Password = "pass-three", WorldFolder = "/worlds/Midgard" });

        var list = ServerConfig.Load();
        foreach (var s in list)
        {
            Assert.Null((await ServerConfig.ReadSecrets(s)).Trouble);
        }

        Assert.Equal(["pass-three", "pass-two", "pass-one"], list.Select(s => s.Password));
    }

    [Fact]
    public async Task AnotherNameKeepsThePassword()
    {
        await ServerConfig.Remember(Anna());
        File.WriteAllText(ServerConfig.FilePath, Text.Replace("[Friends]", "[Our server]", StringComparison.Ordinal));

        var s = Assert.Single(ServerConfig.Load());

        Assert.Equal("Our server", s.Name);
        Assert.Null((await ServerConfig.ReadSecrets(s)).Trouble);
        Assert.Equal(("pw", "tk"), (s.Password, s.Token));
    }

    [Fact]
    public async Task OnlyWhatIsNeededIsRead()
    {
        await ServerConfig.Remember(Anna());
        _store.Asked.Clear();
        var s = Assert.Single(ServerConfig.Load());

        await ServerConfig.ReadSecrets(s, password: false);

        Assert.Equal((null, "tk"), (s.Password, s.Token));
        Assert.StartsWith("read plugin token", Assert.Single(_store.Asked));
    }

    [Theory]
    [InlineData(SecretTrouble.Locked, 1)]
    [InlineData(SecretTrouble.Failed, 1)]
    public async Task AStoreThatRefusesIsAskedOnce(SecretTrouble trouble, int asked)
    {
        await ServerConfig.Remember(Anna());
        _store.Asked.Clear();
        _store.Trouble = trouble;
        var s = Assert.Single(ServerConfig.Load());

        Assert.Equal(trouble, (await ServerConfig.ReadSecrets(s)).Trouble);

        Assert.Equal(asked, _store.Asked.Count);
        Assert.Equal((null, null, true), (s.Password, s.Token, s.HasPassword));
    }

    // servers.cfg copied to another computer: it says there is a password, the store there has none.
    [Fact]
    public async Task ACopiedFileBringsNoPassword()
    {
        await ServerConfig.Remember(Anna());
        _store.Kept.Clear();
        var s = Assert.Single(ServerConfig.Load());

        SecretAnswer read = await ServerConfig.ReadSecrets(s);

        Assert.Equal(("This computer's password store does not hold it any more.", null, null), (read.Why.English, s.Password, s.Token));
    }

    [Theory]
    [InlineData(SecretTrouble.NoStore)]
    [InlineData(SecretTrouble.Locked)]
    public async Task WhatCannotBeKeptIsNotSavedAndTheServerIs(SecretTrouble trouble)
    {
        _store.Trouble = trouble;

        Assert.Equal(trouble, (await ServerConfig.Remember(Anna("pw-made-up", "tk-made-up"))).Trouble);

        Assert.DoesNotContain("made-up", Text);
        var s = Assert.Single(ServerConfig.Load());
        Assert.Equal((false, false), (s.HasPassword, s.HasToken));
    }

    [Fact]
    public async Task SavingWithoutThePasswordForgetsTheOneKept()
    {
        await ServerConfig.Remember(Anna());

        await ServerConfig.Remember(Anna(password: null));

        Assert.False(Assert.Single(ServerConfig.Load()).HasPassword);
        Assert.Null(_store.One("password"));
        Assert.Equal("tk", _store.One("plugin token"));
    }

    [Fact]
    public async Task OneTheStoreWillNotLetGoOfStaysMarked()
    {
        await ServerConfig.Remember(Anna(token: null));
        _store.Trouble = SecretTrouble.Locked;

        Assert.Equal(SecretTrouble.Locked, (await ServerConfig.Remember(Anna(password: null, token: null))).Trouble);

        Assert.True(Assert.Single(ServerConfig.Load()).HasPassword);
    }

    // A key file logged in, and the password beside it was not read: it is still wanted.
    [Fact]
    public async Task APasswordThatWasNotReadStays()
    {
        await ServerConfig.Remember(Anna());
        var s = Anna(password: null);
        s.PasswordKept = true;

        await ServerConfig.Remember(s);

        Assert.True(Assert.Single(ServerConfig.Load()).HasPassword);
        Assert.Equal("pw", _store.One("password"));
    }

    [Fact]
    public async Task ForgettingAServerRemovesItsSecrets()
    {
        await ServerConfig.Remember(Anna());
        await ServerConfig.Remember(new ServerConfig.Server { Host = "my.server.example", User = "bob", Password = "bob's" });

        Assert.Null((await ServerConfig.Forget("anna@my.server.example:22")).Trouble);

        Assert.Equal("bob", Assert.Single(ServerConfig.Load()).User);
        Assert.Equal("bob's", Assert.Single(_store.Kept).Value);
    }

    [Fact]
    public async Task AServerWhoseSecretsAreNotRemovedStays()
    {
        await ServerConfig.Remember(Anna());
        _store.Trouble = SecretTrouble.Locked;

        Assert.Equal(SecretTrouble.Locked, (await ServerConfig.Forget("anna@my.server.example:22")).Trouble);

        Assert.Single(ServerConfig.Load());
    }

    [Theory]
    [InlineData(SecretTrouble.Locked)]
    [InlineData(SecretTrouble.NoStore)]
    public async Task AServerWithNothingKeptIsForgottenAllTheSame(SecretTrouble trouble)
    {
        _store.Trouble = trouble;
        await ServerConfig.Remember(Anna(password: null, token: null));

        Assert.Null((await ServerConfig.Forget("anna@my.server.example:22")).Trouble);

        Assert.Empty(ServerConfig.Load());
    }

    [Fact]
    public async Task WhatAnOlderEditorSavedMovesToTheStore()
    {
        File.WriteAllText(ServerConfig.FilePath, Old);
        Assert.Equal(3, ServerConfig.InPlainText());

        Assert.Null((await ServerConfig.MoveSecrets()).Trouble);

        Assert.Equal(0, ServerConfig.InPlainText());
        foreach (string gone in new[] { "pass = #1", "token-of-anna", "pass-of-bob", "plain text" })
        {
            Assert.DoesNotContain(gone, Text);
        }
        // Everything else stays as it was written.
        Assert.Contains("# my own note", Text);
        Assert.Contains("Colour = blue", Text);
        var list = ServerConfig.Load();
        Assert.All(list, s => Assert.True(s.HasPassword));
        Assert.Equal([true, false], list.Select(s => s.HasToken));
        await ServerConfig.ReadSecrets(list[0]);
        await ServerConfig.ReadSecrets(list[1]);
        Assert.Equal((" pass = #1 ", "token-of-anna", "pass-of-bob"), (list[0].Password, list[0].Token, list[1].Password));
        if (!OperatingSystem.IsWindows())
        {
            Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(ServerConfig.FilePath));
        }
        // Nothing left to do the next time.
        _store.Asked.Clear();
        Assert.Null((await ServerConfig.MoveSecrets()).Trouble);
        Assert.Empty(_store.Asked);
    }

    [Theory]
    [InlineData(SecretTrouble.NoStore)]
    [InlineData(SecretTrouble.Locked)]
    [InlineData(SecretTrouble.Failed)]
    public async Task WhatCannotBeMovedStaysWhereItWas(SecretTrouble trouble)
    {
        File.WriteAllText(ServerConfig.FilePath, Old);
        _store.Trouble = trouble;

        Assert.Equal(trouble, (await ServerConfig.MoveSecrets()).Trouble);

        Assert.Equal(Old, Text);
        Assert.Equal(3, ServerConfig.InPlainText());
    }

    // The store gives back something else: the only good copy is the file's.
    [Fact]
    public async Task OneThatDoesNotReadBackStaysInTheFile()
    {
        File.WriteAllText(ServerConfig.FilePath, Old);
        _store.Altered = kept => kept?.Replace("token", "nekot", StringComparison.Ordinal);

        Assert.Equal(SecretTrouble.Failed, (await ServerConfig.MoveSecrets()).Trouble);

        Assert.Equal(1, ServerConfig.InPlainText());
        Assert.Contains("Token = token-of-anna", Text);
        Assert.DoesNotContain("pass-of-bob", Text);
    }

    // Stopped half way: the store has the first, the file still has them all; the next start finishes.
    [Fact]
    public async Task AMoveThatWasInterruptedIsFinishedLater()
    {
        File.WriteAllText(ServerConfig.FilePath, Old);
        _store.Before = what =>
        {
            Assert.Equal(Old, Text);
            _store.Trouble = what.Contains("token", StringComparison.Ordinal) ? SecretTrouble.NoAnswer : null;
            return Task.CompletedTask;
        };
        Assert.Equal(SecretTrouble.NoAnswer, (await ServerConfig.MoveSecrets()).Trouble);
        Assert.Equal(2, ServerConfig.InPlainText());

        (_store.Before, _store.Trouble) = (null, null);
        Assert.Null((await ServerConfig.MoveSecrets()).Trouble);

        Assert.Equal(0, ServerConfig.InPlainText());
        Assert.Equal(3, _store.Kept.Count);
    }

    // Changed by hand while it was being moved: the new one is not lost.
    [Fact]
    public async Task APasswordChangedMeanwhileStays()
    {
        File.WriteAllText(ServerConfig.FilePath, Old);
        _store.Before = _ =>
        {
            File.WriteAllText(ServerConfig.FilePath, Old.Replace("pass-of-bob", "newer-of-bob", StringComparison.Ordinal));
            return Task.CompletedTask;
        };

        Assert.Null((await ServerConfig.MoveSecrets()).Trouble);

        Assert.Contains(PasswordLine("newer-of-bob"), Text);
        Assert.Equal(1, ServerConfig.InPlainText());
    }

    // Written by hand (or by an older editor) beside the mark: it is the newer one, and replaces the one kept.
    [Fact]
    public async Task OneWrittenByHandReplacesTheOneKept()
    {
        await ServerConfig.Remember(Anna());
        File.WriteAllText(ServerConfig.FilePath, Text.Replace(PasswordLine(""), PasswordLine("by-hand"), StringComparison.Ordinal));
        Assert.Equal(("by-hand", false), (ServerConfig.Load()[0].Password, ServerConfig.Load()[0].PasswordKept));

        Assert.Null((await ServerConfig.MoveSecrets()).Trouble);

        Assert.Equal("by-hand", _store.One("password"));
        Assert.DoesNotContain("by-hand", Text);
        Assert.Single(Text.Split('\n'), l => l.StartsWith("PasswordKept", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ThePlainPasswordStaysOnlyWhileItIsTheSame()
    {
        File.WriteAllText(ServerConfig.FilePath, Old);
        _store.Trouble = SecretTrouble.NoStore;

        await ServerConfig.Remember(Anna(" pass = #1 ", "another-token"));

        // Nothing is lost that was there, and nothing new is written.
        Assert.Contains(PasswordLine(" pass = #1 "), Text);
        Assert.DoesNotContain("another-token", Text);
        Assert.DoesNotContain("token-of-anna", Text);
    }

    [Theory]
    [InlineData("yes", true)]
    [InlineData("True", true)]
    [InlineData("no", false)]
    [InlineData("", false)]
    public void TheMarkIsReadAsAHandMayWriteIt(string value, bool kept)
    {
        var s = Assert.Single(ServerConfigFile.Parse(["[S]", "PasswordKept = " + value, "TokenKept = " + value]));

        Assert.Equal((kept, kept), (s.PasswordKept, s.TokenKept));
    }
}
