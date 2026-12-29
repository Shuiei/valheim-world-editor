using TerrainEditor.App;
using Xunit;

namespace WorldEditor.Tests;

/// <summary>
/// The questions to the password store (SecretKeeper): a secret counts as kept only once it is read back, a store that
/// hangs, refuses or throws holds nothing up and is told in words, and no secret reaches the log.
/// </summary>
[Collection("DataDir")]
public sealed class SecretKeeperTests : IDisposable
{
    private readonly StandInStore _store = new();

    /// <inheritdoc/>
    public void Dispose() => _store.Dispose();

    [Fact]
    public async Task ASecretIsKeptReadAndForgotten()
    {
        Assert.True(await SecretKeeper.Exists());
        Assert.Equal(SecretTrouble.Gone, (await SecretKeeper.Read("a")).Trouble);
        Assert.Null((await SecretKeeper.Keep("a", "pass-one")).Trouble);
        Assert.Equal("pass-one", (await SecretKeeper.Read("a")).Value);
        Assert.Null((await SecretKeeper.Forget("a")).Trouble);
        Assert.Empty(_store.Kept);
    }

    [Fact]
    public async Task ASecretAlreadyKeptIsNotWrittenAgain()
    {
        await SecretKeeper.Keep("a", "pass-one");
        _store.Asked.Clear();

        Assert.Null((await SecretKeeper.Keep("a", "pass-one")).Trouble);

        Assert.Equal(["read a"], _store.Asked);
    }

    [Fact]
    public async Task ASecretThatDoesNotComeBackTheSameIsNotKept()
    {
        _store.Altered = kept => kept == null ? null : kept + "?";

        SecretAnswer answer = await SecretKeeper.Keep("a", "pass-one");

        Assert.Equal(SecretTrouble.Failed, answer.Trouble);
        Assert.Equal("The password store could not do it: it did not give back what was kept.", answer.Why.English);
    }

    // One encrypted for another account, say: the new one takes its place.
    [Fact]
    public async Task OneThatCannotBeReadAnyMoreIsReplaced()
    {
        int reads = 0;
        _store.Before = what =>
        {
            _store.Trouble = what.StartsWith("read", StringComparison.Ordinal) && reads++ == 0 ? SecretTrouble.Failed : null;
            return Task.CompletedTask;
        };

        Assert.Null((await SecretKeeper.Keep("a", "pass-new")).Trouble);

        Assert.Equal("pass-new", _store.Kept["a"]);
    }

    [Fact]
    public async Task WithNoStoreEveryAnswerSaysSo()
    {
        SecretKeeper.Store = null;

        Assert.False(await SecretKeeper.Exists());
        SecretAnswer[] answers = [await SecretKeeper.Read("a"), await SecretKeeper.Keep("a", "pass-any"), await SecretKeeper.Forget("a")];

        Assert.All(answers, a => Assert.Equal("This computer has no password store the editor can use.", a.Why.English));
    }

    [Theory]
    [InlineData(SecretTrouble.Locked, "The password store is locked and was not unlocked.")]
    [InlineData(SecretTrouble.NoAnswer, "The password store did not answer in time (it may be waiting for you to unlock it).")]
    [InlineData(SecretTrouble.Failed, "The password store could not do it: the stand-in refuses.")]
    public async Task WhatTheStoreRefusesIsSaid(SecretTrouble trouble, string said)
    {
        _store.Trouble = trouble;

        SecretAnswer answer = await SecretKeeper.Read("a");

        Assert.Equal((trouble, said), (answer.Trouble, answer.Why.English));
    }

    [Fact]
    public async Task AStoreThatThrowsAnythingElseHoldsNothingUp()
    {
        _store.Before = _ => throw new InvalidOperationException("broken");

        SecretAnswer answer = await SecretKeeper.Read("a");

        Assert.Equal((SecretTrouble.Failed, "broken"), (answer.Trouble, answer.Detail));
    }

    [Fact]
    public async Task AStoreThatHangsIsGivenUpOnAndKeepsItsTurn()
    {
        var hung = new TaskCompletionSource();
        _store.Before = _ => hung.Task;
        SecretKeeper.Limit = TimeSpan.FromMilliseconds(200);

        Assert.Equal(SecretTrouble.NoAnswer, (await SecretKeeper.Read("a")).Trouble);
        // Still busy with the first question: the second is not asked on top of it.
        Assert.Equal(SecretTrouble.NoAnswer, (await SecretKeeper.Read("b")).Trouble);
        Assert.Equal(["read a"], _store.Asked);

        // It lets go of it in the end, by failing: the next question is asked.
        _store.Before = null;
        SecretKeeper.Limit = TimeSpan.FromSeconds(30);
        hung.SetException(new InvalidOperationException("too late"));
        Assert.Equal(SecretTrouble.Gone, (await SecretKeeper.Read("c")).Trouble);
        Assert.Equal(["read a", "read c"], _store.Asked);
    }

    // Never on the window's thread, which draws and takes the clicks meanwhile.
    [Fact]
    public async Task TheStoreIsAskedOffTheCallersThread()
    {
        var release = new TaskCompletionSource();
        _store.Before = _ =>
        {
            release.Task.Wait(TimeSpan.FromSeconds(30));
            return Task.CompletedTask;
        };

        Task<SecretAnswer> asked = SecretKeeper.Read("a");

        Assert.False(asked.IsCompleted);
        release.SetResult();
        Assert.Equal(SecretTrouble.Gone, (await asked).Trouble);
    }

    [Fact]
    public async Task NoSecretIsInTheLogNorInAnAnswersText()
    {
        using var log = Log.Listen();
        await SecretKeeper.Keep("a", "made-up-secret-1");
        SecretAnswer answer = await SecretKeeper.Read("a");
        _store.Before = _ => throw new InvalidOperationException("refused made-up-secret-1");
        await SecretKeeper.Forget("a");

        Assert.DoesNotContain("made-up-secret-1", answer.ToString());
        Assert.NotEmpty(log.Lines);
        Assert.DoesNotContain(log.Lines, l => l.Contains("made-up-secret-1", StringComparison.Ordinal));
    }

    // An editor with its own data folder (a test, a driven one) never takes the user's entries.
    [Fact]
    public void ADataFolderOfItsOwnHasNamesOfItsOwn()
    {
        string? was = AppSettings.DataDirOverride;
        try
        {
            AppSettings.DataDirOverride = null;
            Assert.Equal("password of a@h:22", SecretKeeper.Key("password of a@h:22"));
            AppSettings.DataDirOverride = "/tests";
            Assert.Equal("password of a@h:22 (/tests)", SecretKeeper.Key("password of a@h:22"));
        }
        finally
        {
            AppSettings.DataDirOverride = was;
        }
    }
}
