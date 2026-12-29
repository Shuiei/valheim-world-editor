using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.LogicalTree;
using TerrainEditor.App;
using WorldEditor.Tests;
using Xunit;
using static TerrainEditor.Desktop.Tests.SharedButtons;
using static TerrainEditor.Desktop.Tests.StartPageRun;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// The start page and the password store: old passwords moved there, a computer without a store told and asked each
/// time, a locked one said with a box to type in, and a server whose secrets stay in the store not forgotten.
/// </summary>
[Collection("DataDir")]
public sealed class StartPageSecretsTests : IDisposable
{
    private readonly StandInStore _store = new();

    /// <inheritdoc/>
    public void Dispose() => _store.Dispose();

    /// <summary>A password's line in servers.cfg (put together, as analyzers take the whole line for a real password).</summary>
    private static string PasswordLine(string password) => string.Join(" = ", "Password", password);

    private static ServerConfig.Server Saved(string token = "tk", string? key = null) =>
        new() { Name = "Valhalla", Host = "203.0.113.10", User = "valheim", Password = "pw", Token = token, KeyFile = key };

    private static Button Button(Control under, string text) => under.GetLogicalDescendants().OfType<Button>().Single(b => b.Content as string == text);

    private static List<TextBox> Boxes(Run r) => [.. r.P.SavedServers.GetLogicalDescendants().OfType<TextBox>()];

    /// <summary>A page over a servers.cfg an older editor wrote.</summary>
    private static async Task<StartPage> FromBefore(Run r)
    {
        // (The run's own page moves passwords too: done before there are any.)
        await r.P.SecretsMoved;
        File.WriteAllText(ServerConfig.FilePath, $"[Valhalla]\nHost = 203.0.113.10\nUser = valheim\n{PasswordLine("made-up")}\nToken = tk\n");
        var page = new StartPage(r.Settings);
        page.FillServers();
        await page.SecretsMoved;
        page.FillServers();
        return page;
    }

    [AvaloniaFact]
    public async Task OldPasswordsMoveWhenThePageOpens()
    {
        using var r = new Run();

        StartPage page = await FromBefore(r);

        Assert.DoesNotContain("made-up", File.ReadAllText(ServerConfig.FilePath));
        Assert.Equal("made-up", _store.One("password"));
        Assert.False(page.StoreNote.IsVisible);
        Assert.Contains("password saved", Texts(page.SavedServers));
        Assert.Empty(page.SavedServers.GetLogicalDescendants().OfType<TextBox>());
    }

    [AvaloniaFact]
    public async Task TheMoveIsSaidWhileTheStoreIsWaitedFor()
    {
        using var r = new Run();
        var unlocked = new TaskCompletionSource();
        _store.Before = _ => unlocked.Task;
        // (The run's own page moves passwords too: done before there are any.)
        await r.P.SecretsMoved;
        File.WriteAllText(ServerConfig.FilePath, $"[Valhalla]\nHost = 203.0.113.10\nUser = valheim\n{PasswordLine("made-up")}\n");
        var page = new StartPage(r.Settings);

        await TestWindows.Until(() => page.StoreNote.IsVisible);
        page.FillServers();

        Assert.StartsWith("Moving the saved passwords", page.StoreNote.Text);
        unlocked.SetResult();
        await page.SecretsMoved;
        Assert.False(page.StoreNote.IsVisible);
    }

    [AvaloniaFact]
    public async Task WithNoStoreThePageSaysSoAndLeavesOldPasswords()
    {
        using var r = new Run();
        (_store.There, _store.Trouble) = (false, SecretTrouble.NoStore);

        StartPage page = await FromBefore(r);

        Assert.Equal("Passwords and tokens still in plain text in servers.cfg: 2. This computer has no password store the editor can use. The editor tries again each time it starts; \"forget\" removes them with their server.", page.StoreNote.Text);
        Assert.True(page.StoreNote.IsVisible);
        Assert.Contains(PasswordLine("made-up"), File.ReadAllText(ServerConfig.FilePath));
        // Neither form offers to save a password, and both say why.
        Assert.All(page.NoStoreNotes, n => Assert.True(n.IsVisible));
        Assert.False(page.SSave.IsEnabled);
        Assert.False(page.FSave.IsEnabled);
        // The one there already can be unticked, not ticked again.
        page.SSave.IsChecked = true;
        Assert.True(page.SSave.IsEnabled);
        page.SSave.IsChecked = false;
        Assert.False(page.SSave.IsEnabled);
        // Forgetting the server takes them out.
        Click(Button(page.SavedServers, "forget"));
        await TestWindows.Until(() => ServerConfig.Load().Count == 0);
        await TestWindows.Until(() => !page.StoreNote.IsVisible);
    }

    [AvaloniaFact]
    public async Task AServersFileThatCannotBeWrittenIsSaid()
    {
        using var r = new Run();
        _store.Before = _ =>
        {
            // In the way of the file: it can be neither read nor replaced.
            File.Delete(ServerConfig.FilePath);
            Directory.CreateDirectory(ServerConfig.FilePath);
            _store.Before = null;
            return Task.CompletedTask;
        };
        // (The run's own page moves passwords too: done before there are any.)
        await r.P.SecretsMoved;
        File.WriteAllText(ServerConfig.FilePath, $"[Valhalla]\nHost = 203.0.113.10\nUser = valheim\n{PasswordLine("made-up")}\n");
        var page = new StartPage(r.Settings);

        await page.SecretsMoved;

        Assert.StartsWith("The saved servers could not be written: ", page.StoreNote.Text);
    }

    [AvaloniaFact]
    public async Task ALockedStoreIsSaidAndThePasswordCanBeTyped()
    {
        using var game = new FakeGame();
        using var r = new Run();
        await ServerConfig.Remember(Saved(game.Token));
        r.Tunnel(game.Port, game.Token);
        r.P.FillServers();
        Assert.Empty(Boxes(r));
        _store.Trouble = SecretTrouble.Locked;

        Click(Button(r.P.SavedServers, "Connect"));
        await TestWindows.Until(() => Boxes(r).Count == 2);

        Assert.Contains("The password store is locked and was not unlocked. Type it in the box, or press the button again to try once more.", Texts(r.P.ServerPanel));
        Assert.Empty(r.Tunnels);
        // Typed: what is typed is sent.
        (Boxes(r)[0].Text, Boxes(r)[1].Text) = (game.Token, "typed");
        Click(Button(r.P.SavedServers, "Connect"));
        await TestWindows.Until(() => r.Tunnels.Count == 1);
        Assert.Equal((game.Token, "typed", true), (r.Tunnels[0].Token, r.Tunnels[0].Password, r.Tunnels[0].SavePassword));
    }

    [AvaloniaFact]
    public async Task UnlockedMeanwhileTheSameButtonConnects()
    {
        using var game = new FakeGame();
        using var r = new Run();
        await ServerConfig.Remember(Saved(game.Token));
        r.Tunnel(game.Port, game.Token);
        r.P.FillServers();
        _store.Trouble = SecretTrouble.NoAnswer;
        Click(Button(r.P.SavedServers, "Connect"));
        await TestWindows.Until(() => Boxes(r).Count == 2);

        _store.Trouble = null;
        Click(Button(r.P.SavedServers, "Connect"));
        await TestWindows.Until(() => r.Tunnels.Count == 1);

        Assert.Equal(("pw", game.Token), (r.Tunnels[0].Password, r.Tunnels[0].Token));
    }

    // The key logs in: the password beside it is not worth a refusal, and stays kept.
    [AvaloniaFact]
    public async Task AKeyFileLogsInWithoutThePasswordBesideIt()
    {
        using var game = new FakeGame();
        using var r = new Run();
        await ServerConfig.Remember(Saved(game.Token, key: "/keys/id"));
        _store.Kept.Remove(_store.Kept.Keys.Single(k => k.StartsWith("password", StringComparison.Ordinal)));
        r.Tunnel(game.Port, game.Token);
        r.P.FillServers();

        Click(Button(r.P.SavedServers, "Connect"));
        await TestWindows.Until(() => r.Tunnels.Count == 1);

        Assert.Equal((null, "/keys/id", game.Token), (r.Tunnels[0].Password, r.Tunnels[0].KeyPath, r.Tunnels[0].Token));
    }

    [AvaloniaFact]
    public async Task ATileSaysWhereToTypeWhatCannotBeRead()
    {
        using var r = new Run();
        await ServerConfig.Remember(Saved());
        await r.P.FillHome();
        _store.Kept.Clear();

        Click(r.P.RecentTiles.Children.OfType<Button>().Single(b => Texts(b).Contains("Valhalla")));

        const string Said = "This computer's password store does not hold it any more. Try again, or open the server from the page \"A dedicated server\", where you can type it.";
        await TestWindows.Until(() => Texts(r.P.HomePanel).Contains(Said));
        Assert.Empty(r.Tunnels);
        // There, its boxes wait.
        r.P.FillServers();
        Assert.Equal(2, Boxes(r).Count);
    }

    [AvaloniaFact]
    public async Task EditingReadsThePasswordAndSaysWhenItCannot()
    {
        using var r = new Run();
        await ServerConfig.Remember(Saved());
        r.P.FillServers();
        _store.Trouble = SecretTrouble.Locked;

        Click(Button(r.P.SavedServers, "edit"));
        await TestWindows.Until(() => r.P.ServerError.Text!.StartsWith("The password store is locked", StringComparison.Ordinal));

        Assert.True(string.IsNullOrEmpty(r.P.SPass.Text));
        Assert.True(r.P.SSave.IsChecked);
        _store.Trouble = null;
        Click(Button(r.P.SavedServers, "edit"));
        await TestWindows.Until(() => r.P.SPass.Text == "pw");
        Assert.Equal("tk", r.P.SToken.Text);
    }

    [AvaloniaFact]
    public async Task WhatWasTypedOrAnotherServerIsNotFilledOver()
    {
        using var r = new Run();
        await ServerConfig.Remember(Saved());
        r.P.FillServers();
        var unlocked = new TaskCompletionSource();
        _store.Before = _ => unlocked.Task;

        Click(Button(r.P.SavedServers, "edit"));
        Assert.StartsWith("Reading what is saved", r.P.ServerError.Text);
        r.P.SPass.Text = "typed meanwhile";
        unlocked.SetResult();
        await TestWindows.Until(() => r.P.SToken.Text == "tk");
        Assert.Equal("typed meanwhile", r.P.SPass.Text);

        // The form turned to another server while the store was waited for: it gets none of this one's.
        r.P.FillServers();
        var again = new TaskCompletionSource();
        _store.Before = _ => again.Task;
        Click(Button(r.P.SavedServers, "edit"));
        (r.P.SHost.Text, r.P.SPass.Text, r.P.SToken.Text) = ("other.example", "", "");
        again.SetResult();
        await r.P.ConnectNew();
        Assert.Equal(("", ""), (r.P.SPass.Text, r.P.SToken.Text));
    }

    [AvaloniaTheory]
    [InlineData(SecretTrouble.Locked, true)]
    [InlineData(SecretTrouble.NoStore, false)]
    public async Task APasswordThatCouldNotBeSavedIsToldAndTheServerOpens(SecretTrouble trouble, bool told)
    {
        using var game = new FakeGame();
        using var r = new Run();
        var said = new List<string>();
        r.P.Tell = text =>
        {
            said.Add(text);
            return Task.CompletedTask;
        };
        r.Tunnel(game.Port, game.Token);
        (r.P.SName.Text, r.P.SHost.Text, r.P.SUser.Text, r.P.SPass.Text, r.P.SToken.Text, r.P.SSave.IsChecked) = ("Friends", "my.server.example", "valheim", "pw", game.Token, true);
        _store.Trouble = trouble;

        await r.P.ConnectNew();

        Assert.Single(r.Opened);
        Assert.False(Assert.Single(ServerConfig.Load()).HasToken);
        // With no store the form says it all along.
        Assert.Equal(told ? ["Friends is saved in the list, but its password or token is not. The password store is locked and was not unlocked. You will be asked for it next time."] : [], said);
    }

    [AvaloniaFact]
    public async Task AServerThatCannotBeSavedOpensAllTheSame()
    {
        using var game = new FakeGame();
        using var r = new Run();
        var said = new List<string>();
        r.P.Tell = text =>
        {
            said.Add(text);
            return Task.CompletedTask;
        };
        r.Tunnel(game.Port, game.Token);
        (r.P.SHost.Text, r.P.SUser.Text, r.P.SToken.Text) = ("my.server.example", "valheim", game.Token);
        await r.P.SecretsMoved;
        // A folder where the file goes.
        ServerConfig.PathOverride = Path.Combine(r.Temp, "taken");
        _store.Before = _ =>
        {
            Directory.CreateDirectory(ServerConfig.FilePath);
            return Task.CompletedTask;
        };

        await r.P.ConnectNew();

        Assert.StartsWith("The saved servers could not be written: ", Assert.Single(said));
        Assert.Single(r.Opened);
    }

    [AvaloniaFact]
    public async Task AServerWhoseSecretsStayIsNotForgotten()
    {
        using var r = new Run();
        await ServerConfig.Remember(Saved());
        r.P.FillServers();
        _store.Trouble = SecretTrouble.Locked;

        Click(Button(r.P.SavedServers, "forget"));

        await TestWindows.Until(() => Texts(r.P.ServerPanel).Contains("Valhalla stays in the list: its password and token could not be removed from the password store. The password store is locked and was not unlocked."));
        Assert.Single(ServerConfig.Load());
        _store.Trouble = null;
        Click(Button(r.P.SavedServers, "forget"));
        await TestWindows.Until(() => ServerConfig.Load().Count == 0);
        Assert.Empty(_store.Kept);
    }

    [AvaloniaFact]
    public async Task ForgettingWithAFileThatCannotBeWrittenIsSaid()
    {
        using var r = new Run();
        await ServerConfig.Remember(Saved());
        r.P.FillServers();
        string file = ServerConfig.FilePath;
        _store.Before = _ =>
        {
            if (File.Exists(file))
            {
                File.Delete(file);
                Directory.CreateDirectory(file);
            }
            return Task.CompletedTask;
        };

        Click(Button(r.P.SavedServers, "forget"));

        await TestWindows.Until(() => Texts(r.P.ServerPanel).Contains("The saved servers could not be written: "));
    }
}
