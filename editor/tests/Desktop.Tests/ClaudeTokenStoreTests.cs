using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.LogicalTree;
using TerrainEditor.App;
using WorldEditor.Tests;
using Xunit;
using static TerrainEditor.Desktop.Tests.SharedButtons;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// The token for Claude and the password store: the server does not start with a token it cannot read, Settings says
/// why and never replaces it by itself, the relay answers what is wrong, and the option that chooses the store.
/// </summary>
[Collection("DataDir")]
public sealed class ClaudeTokenStoreTests : IDisposable
{
    private readonly StandInStore _store = new();

    /// <inheritdoc/>
    public void Dispose()
    {
        Options.Parse([]);
        _store.Dispose();
    }

    private static T Named<T>(Window d, string name) where T : Control => d.GetLogicalDescendants().OfType<T>().Single(c => c.Name == name);

    private static Button Button(Window d, string text) => d.GetLogicalDescendants().OfType<Button>().Single(b => b.Content as string == text);

    [AvaloniaFact]
    public async Task TheServerDoesNotStartWithATokenItCannotRead()
    {
        var w = new MainWindow(load: false);
        var settings = new AppSettings { ClaudeConnect = true, ClaudeTokenKept = true, ClaudePort = LoopbackPort.Free() };
        _store.Trouble = SecretTrouble.Locked;
        try
        {
            string? problem = await ClaudeServer.Apply(settings, w);

            Assert.Equal("Could not start: the token could not be read. The password store is locked and was not unlocked.", problem);
            Assert.Equal(problem, ClaudeServer.Status);
            Assert.Equal((null, true), (settings.ClaudeToken, settings.ClaudeTokenKept));

            // Gone for good (settings copied from another computer): another one is made, and kept.
            _store.Trouble = null;
            Assert.Null(await ClaudeServer.Apply(settings, w));
            Assert.Equal(settings.ClaudeToken, _store.One("token for Claude"));
            Assert.Equal($"Listening on {ClaudeServer.Url(settings.ClaudePort)}", ClaudeServer.Status);
        }
        finally
        {
            settings.ClaudeConnect = false;
            Assert.Null(await ClaudeServer.Apply(settings, w));
        }
    }

    [AvaloniaFact]
    public async Task ANewTokenThatWasNotSavedIsSaid()
    {
        var w = new MainWindow(load: false);
        var settings = new AppSettings { ClaudeConnect = true, ClaudePort = LoopbackPort.Free() };
        _store.Trouble = SecretTrouble.Failed;
        try
        {
            Assert.Null(await ClaudeServer.Apply(settings, w));

            Assert.EndsWith(". The token was not saved, and changes the next time the editor starts: The password store could not do it: the stand-in refuses.", ClaudeServer.Status);
        }
        finally
        {
            settings.ClaudeConnect = false;
            Assert.Null(await ClaudeServer.Apply(settings, w));
        }
    }

    // Off, with a token an older editor wrote: it leaves the file all the same.
    [AvaloniaFact]
    public async Task ATokenInTheSettingsMovesEvenWithTheConnectionOff()
    {
        var settings = new AppSettings { ClaudeToken = "from before", ClaudeTokenInFile = true };

        Assert.Null(await ClaudeServer.Apply(settings, new MainWindow(load: false)));

        Assert.Equal((true, false), (settings.ClaudeTokenKept, settings.ClaudeTokenInFile));
        Assert.Equal("from before", _store.One("token for Claude"));
    }

    [AvaloniaFact]
    public async Task SettingsShowsTheTokenOnceItIsRead()
    {
        var settings = new AppSettings { ClaudeTokenKept = true };
        await SecretKeeper.Keep(ClaudeTokens.Key, "kept-token");
        _store.Asked.Clear();
        var owner = new Window();
        owner.Show();
        var shown = SettingsDialog.Show(owner, settings);
        var d = TestWindows.Shown(owner);
        // Off: not read, the user is asked nothing.
        Assert.Empty(_store.Asked);

        d.GetLogicalDescendants().OfType<CheckBox>().Single(c => c.Content as string == "Allow Claude to connect").IsChecked = true;
        await TestWindows.Until(() => Named<TextBox>(d, "ClaudeCommand").Text!.Contains("Bearer kept-token", StringComparison.Ordinal));

        Assert.False(Named<TextBlock>(d, "ClaudeTokenNote").IsVisible);
        Click(Button(d, "Cancel"));
        Assert.False(await shown);
    }

    [AvaloniaFact]
    public async Task ATokenThatCannotBeReadStaysUnlessANewOneIsAskedFor()
    {
        var settings = new AppSettings { ClaudeConnect = true, ClaudeTokenKept = true };
        _store.Trouble = SecretTrouble.Locked;
        var owner = new Window();
        owner.Show();
        var shown = SettingsDialog.Show(owner, settings);
        var d = TestWindows.Shown(owner);
        var note = Named<TextBlock>(d, "ClaudeTokenNote");

        await TestWindows.Until(() => note.Text == "The token could not be read. The password store is locked and was not unlocked. \"New token\" makes another one.");
        Assert.Contains("Bearer …", Named<TextBox>(d, "ClaudeCommand").Text);
        Click(Button(d, "Save"));
        Assert.True(await shown);
        Assert.Equal((null, true), (settings.ClaudeToken, settings.ClaudeTokenKept));

        shown = SettingsDialog.Show(owner, settings);
        d = TestWindows.Shown(owner);
        Click(Button(d, "New token"));
        Assert.False(Named<TextBlock>(d, "ClaudeTokenNote").IsVisible);
        Click(Button(d, "Save"));
        Assert.True(await shown);
        Assert.Equal((48, false), (settings.ClaudeToken!.Length, settings.ClaudeTokenKept));
    }

    [AvaloniaFact]
    public async Task ATokenInTheSettingsFileIsSaid()
    {
        var owner = new Window();
        owner.Show();
        var shown = SettingsDialog.Show(owner, new AppSettings { ClaudeConnect = true, ClaudeToken = "tok", ClaudeTokenInFile = true });
        var d = TestWindows.Shown(owner);

        Assert.Equal("This computer has no password store the editor can use: the token is kept in settings.json, in plain text.", Named<TextBlock>(d, "ClaudeTokenNote").Text);

        Click(Button(d, "Cancel"));
        Assert.False(await shown);
    }

    [Fact]
    public async Task TheRelaySaysWhyTheTokenCannotBeRead()
    {
        _store.Trouble = SecretTrouble.Locked;
        var output = new StringWriter();
        const string Input = "{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"initialize\"}\n{\"jsonrpc\":\"2.0\",\"method\":\"notifications/initialized\"}\n";

        await ClaudeRelay.RunAsync(new StringReader(Input), output, () => new AppSettings { ClaudeConnect = true, ClaudeTokenKept = true }, new HttpClientHandler());

        // One answer: a notification has none.
        string line = Assert.Single(output.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries));
        Assert.Contains("token could not be read. The password store is locked and was not unlocked.", line);
    }

    [Fact]
    public void TheOptionChoosesTheStore()
    {
        Options.Parse([]);
        Assert.NotNull(Options.SecretStore());
        Assert.IsNotType<MemorySecretStore>(Options.SecretStore());
        // A driven editor leaves the user's store alone, unless told.
        Options.Parse(["--driver"]);
        Assert.Null(Options.SecretStore());
        Options.Parse(["--driver", "--secret-store", "memory"]);
        Assert.IsType<MemorySecretStore>(Options.SecretStore());
        Options.Parse(["--secret-store", "none"]);
        Assert.Null(Options.SecretStore());
        Assert.Contains("not elsewhere", Assert.Throws<ArgumentException>(() => Options.Parse(["--secret-store", "elsewhere"])).Message);
    }
}
