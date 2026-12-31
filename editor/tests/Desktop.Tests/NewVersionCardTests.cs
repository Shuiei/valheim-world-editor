using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using TerrainEditor.App;
using Xunit;
using static TerrainEditor.Desktop.Tests.SettingsDialogRun;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// The start page's card that says a newer version of the editor is out: only then, with the pages to get it from, until
/// that version is skipped or the check is turned off in Settings. Nothing is asked of GitHub here.
/// </summary>
[Collection("DataDir")]
public sealed class NewVersionCardTests : IDisposable
{
    private readonly VersionCheck _app = VersionCheck.Shared;
    private readonly string? _file = AppSettings.PathOverride;
    private readonly string _dir = Directory.CreateTempSubdirectory("vwe-version-").FullName;
    private readonly AppSettings _settings;

    /// <summary>How many times the latest version was asked for.</summary>
    private int _asked;

    /// <summary>The tests' own settings file.</summary>
    public NewVersionCardTests()
    {
        AppSettings.PathOverride = Path.Combine(_dir, "settings.json");
        _settings = AppSettings.Load();
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        VersionCheck.Shared = _app;
        AppSettings.PathOverride = _file;
        Directory.Delete(_dir, true);
    }

    /// <summary>The app's check, of a 1.9.0, answered with this version.</summary>
    /// <param name="latest">The latest release's version.</param>
    /// <param name="quiet">Whether the run is a driven one.</param>
    private VersionCheck Latest(string latest, bool quiet = false) =>
        VersionCheck.Shared = new VersionCheck("1.9.0", _ =>
        {
            Interlocked.Increment(ref _asked);
            return Task.FromResult(Version.Parse(latest));
        })
        { Settings = _settings, Quiet = quiet };

    /// <summary>Clicks a button, and runs what it starts.</summary>
    private static void Click(Button b)
    {
        b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();
    }

    [AvaloniaFact]
    public async Task ANewerVersionIsToldWithThePagesToGetItFrom()
    {
        var check = Latest("1.10.0");
        var opened = new List<string>();
        var page = new StartPage(_settings) { OpenUrl = u => { opened.Add(u.AbsoluteUri); return Task.FromResult(true); } };
        var w = new Window { Width = 1200, Height = 800, Content = page.View };
        w.Show();
        try
        {
            var card = page.NewVersion;
            Assert.False(card.View.IsVisible);
            await check.Look();
            Assert.True(card.View.IsVisible);
            Assert.Equal(Lang.T("newVersion.msg.editor", "1.10.0", "1.9.0"), card.Message.Text);
            foreach (var b in new[] { card.GitHubButton, card.NexusButton, card.ThunderstoreButton, card.HexiumButton })
            {
                Click(b);
            }
            Assert.Equal(["https://github.com/Shuiei/valheim-world-editor/releases/tag/v1.10.0", NewVersionCard.NexusPage.AbsoluteUri,
                NewVersionCard.ThunderstorePage.AbsoluteUri, NewVersionCard.HexiumPage.AbsoluteUri], opened);

            // Skipped: gone, at the next start too, until the version after it.
            Click(card.SkipButton);
            Assert.False(card.View.IsVisible);
            Assert.Equal("1.10.0", AppSettings.Load().VersionSkipped);
            check = Latest("1.10.0");
            await check.Look();
            Assert.Null(check.Newer);
            check = Latest("1.10.1");
            await check.Look();
            Assert.Equal("1.10.1", check.Newer);
        }
        finally
        {
            w.Close();
        }
    }

    [AvaloniaTheory]
    [InlineData("1.9.0")]
    [InlineData("1.8.7")]
    public async Task TheSameVersionOrAnOlderOneIsNotTold(string latest)
    {
        var check = Latest(latest);
        await check.Look();
        Assert.Equal(1, _asked);
        Assert.Null(check.Newer);
        Assert.False(new NewVersionCard(_ => Task.FromResult(true)).View.IsVisible);
    }

    [AvaloniaFact]
    public async Task NoAnswerIsNoError()
    {
        foreach (var trouble in new Exception[] { new HttpRequestException("no route"), new TaskCanceledException("no answer"), new InvalidDataException("no version") })
        {
            var check = new VersionCheck("1.9.0", _ => Task.FromException<Version>(trouble));
            await check.Look();
            Assert.Null(check.Newer);
        }
    }

    [AvaloniaFact]
    public async Task NothingIsAskedWhenTurnedOffInADrivenRunOrInABuildThatNeverAsks()
    {
        await Latest("2.0.0", quiet: true).Look();
        _settings.CheckVersions = false;
        await Latest("2.0.0").Look();
        Assert.Equal(0, _asked);
        var never = VersionCheck.Shared = new VersionCheck("1.9.0", null);
        await never.Look();
        Assert.Null(never.Newer);
        var form = new SettingsDialog.Form(new AppSettings());
        form.Build();
        Assert.False(((Control)Switch(form.Dialog).Parent!).IsVisible);
    }

    [AvaloniaFact]
    public async Task SettingsTurnsItOffAndOnAgain()
    {
        var check = Latest("2.0.0");
        await check.Look();
        var owner = Owner();
        foreach (bool on in new[] { false, true })
        {
            var shown = SettingsDialog.Show(owner, _settings);
            var d = TestWindows.Shown(owner);
            Assert.Equal(!on, Switch(d).IsChecked);
            Switch(d).IsChecked = on;
            Click(Buttons(d, "Save").Single());
            Assert.True(await shown);
            Assert.Equal(on, AppSettings.Load().CheckVersions);
            Assert.Equal(on ? "2.0.0" : null, check.Newer);
        }
        // Asked again as it was turned on.
        await TestWindows.Until(() => Volatile.Read(ref _asked) == 2);
    }

    [AvaloniaFact]
    public async Task TheCardShowsOnlyCatalogueTexts()
    {
        using var pseudo = new PseudoLang();
        await Latest("1.10.0").Look();
        var card = new NewVersionCard(_ => Task.FromResult(true));
        Assert.True(card.View.IsVisible);
        Assert.Empty(PseudoLang.Untranslated(card.View, ["GitHub", "Nexus Mods", "Thunderstore", "Hexium", "1.10.0", "1.9.0"]));
    }

    [AvaloniaFact]
    public async Task TheDriverShowsTheCard()
    {
        var w = new MainWindow(load: false);
        w.Show();
        try
        {
            await Driver.Run(w, "newversion 9999.0.0");
            Assert.Equal("9999.0.0", VersionCheck.Shared.Newer);
            await Assert.ThrowsAsync<ArgumentException>(() => Driver.Run(w, "newversion"));
        }
        finally
        {
            w.Close();
        }
    }

    /// <summary>The switch in Settings.</summary>
    private static CheckBox Switch(Window d) => d.GetLogicalDescendants().OfType<CheckBox>().Single(b => b.Name == "CheckVersions");
}
