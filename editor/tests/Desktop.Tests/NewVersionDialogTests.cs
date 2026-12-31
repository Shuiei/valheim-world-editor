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
/// The pop-up that says a newer version of the editor is out: only then, once, over the start page, with the pages to get
/// it from, until that version is skipped or the check is turned off in Settings; and Update now, which puts it in place
/// and starts the editor again. Nothing is asked of GitHub here, and no editor is updated.
/// </summary>
[Collection("DataDir")]
public sealed class NewVersionDialogTests : IDisposable
{
    /// <summary>The sites' buttons, in order.</summary>
    private static readonly string[] Sites = ["GitHub", "Nexus Mods", "Thunderstore", "Hexium"];

    private readonly VersionCheck _app = VersionCheck.Shared;
    private readonly string? _file = AppSettings.PathOverride;
    private readonly string _dir = Directory.CreateTempSubdirectory("vwe-version-").FullName;
    private readonly AppSettings _settings;

    /// <summary>How many times the latest version was asked for.</summary>
    private int _asked;

    /// <summary>The tests' own settings file.</summary>
    public NewVersionDialogTests()
    {
        AppSettings.PathOverride = Path.Combine(_dir, "settings.json");
        _settings = AppSettings.Load();
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        VersionCheck.Shared = _app;
        Program.StartAgain = null;
        AppSettings.PathOverride = _file;
        Directory.Delete(_dir, true);
    }

    /// <summary>The app's check, of a 1.9.0, answered with this version.</summary>
    /// <param name="latest">The latest release's version.</param>
    /// <param name="quiet">Whether the run is a driven one.</param>
    /// <param name="update">What puts it in place; null: this editor cannot.</param>
    private VersionCheck Latest(string latest, bool quiet = false, EditorUpdate? update = null) =>
        VersionCheck.Shared = new VersionCheck("1.9.0", _ =>
        {
            Interlocked.Increment(ref _asked);
            return Task.FromResult(Version.Parse(latest));
        })
        { Settings = _settings, Quiet = quiet, Update = update };

    /// <summary>Clicks a button, and runs what it starts.</summary>
    private static void Click(Button b)
    {
        b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();
    }

    /// <summary>A window on its start page, whose pages opened are noted; closed after the test.</summary>
    private static async Task OnStart(List<string> opened, Func<MainWindow, Task> test, bool opens = true)
    {
        var w = new MainWindow(load: false);
        w.Show();
        try
        {
            w.ShowNewStart();
            w.StartPage!.OpenUrl = u => { opened.Add(u.AbsoluteUri); return Task.FromResult(opens); };
            await test(w);
        }
        finally
        {
            w.Close();
        }
    }

    /// <summary>The dialog's button with these words.</summary>
    private static Button Named(Window d, string words) => d.GetLogicalDescendants().OfType<Button>().Single(b => b.Content as string == words);

    [AvaloniaFact]
    public async Task ANewerVersionIsToldWithThePagesToGetItFrom()
    {
        Latest("1.10.0");
        var opened = new List<string>();
        await OnStart(opened, async w =>
        {
            await w.LookForNewVersion();
            var d = TestWindows.Shown(w);
            Assert.Contains(Lang.T("newVersion.msg.editor", "1.10.0", "1.9.0"), Texts(d));
            foreach (string site in Sites)
            {
                Click(Named(d, site));
            }
            Assert.Equal(["https://github.com/Shuiei/valheim-world-editor/releases/tag/v1.10.0", NewVersionDialog.NexusPage.AbsoluteUri,
                NewVersionDialog.ThunderstorePage.AbsoluteUri, NewVersionDialog.HexiumPage.AbsoluteUri], opened);

            // Not now: told once a start, and again at the next one.
            Click(Named(d, "Not now"));
            await w.NewVersionTold;
            w.ShowStart();
            Assert.Empty(w.OwnedWindows);
            Assert.Null(AppSettings.Load().VersionSkipped);
        });
        // Skipped: not told at the next start, until the version after it.
        await OnStart(opened, async w =>
        {
            await w.LookForNewVersion();
            Click(Named(TestWindows.Shown(w), "Skip this version"));
            await w.NewVersionTold;
            Assert.Equal("1.10.0", AppSettings.Load().VersionSkipped);
        });
        // As a next start would read them: the window saved them, not this test's settings.
        var saved = AppSettings.Load();
        var check = Latest("1.10.0");
        check.Settings = saved;
        await check.Look();
        Assert.Null(check.Newer);
        check = Latest("1.10.1");
        check.Settings = saved;
        await check.Look();
        Assert.Equal("1.10.1", check.Newer);
    }

    [AvaloniaFact]
    public async Task APageTheSystemDoesNotOpenIsNamed()
    {
        Latest("1.10.0");
        await OnStart([], async w =>
        {
            await w.LookForNewVersion();
            var d = TestWindows.Shown(w);
            Click(Named(d, "Hexium"));
            Assert.Contains(Lang.T("start.error.notOpened", NewVersionDialog.HexiumPage), d.GetLogicalDescendants().OfType<SelectableTextBlock>().Where(t => t.IsVisible).Select(t => t.Text));
            Click(Named(d, "Not now"));
            await w.NewVersionTold;
        }, opens: false);
    }

    [AvaloniaFact]
    public async Task AnAnswerThatComesElsewhereWaitsForTheStartPage()
    {
        Latest("1.10.0");
        await OnStart([], async w =>
        {
            w.ShowNewWorld();
            await w.LookForNewVersion();
            Assert.Empty(w.OwnedWindows);
            w.ShowStart();
            Click(Named(TestWindows.Shown(w), "Not now"));
            await w.NewVersionTold;
        });
    }

    /// <summary>An update whose download is this one, of a file of 200 MB.</summary>
    private EditorUpdate Downloads(FetchReleaseFile fetch) => new(_dir, (v, n, _) => Task.FromResult(new ReleaseFile(v, n, 200_000_000, "")), fetch);

    [AvaloniaFact]
    public async Task WithoutAnUpdateThereAreOnlyLinks()
    {
        Latest("1.10.0");
        await OnStart([], async w =>
        {
            await w.LookForNewVersion();
            var d = TestWindows.Shown(w);
            Assert.DoesNotContain("Update now", d.GetLogicalDescendants().OfType<Button>().Select(b => b.Content as string));
            Click(Named(d, "Not now"));
            await w.NewVersionTold;
        });
    }

    [AvaloniaFact]
    public async Task AnUpdateShowsHowFarItIsAndCanBeStopped()
    {
        var there = new TaskCompletionSource();
        Latest("1.10.0", update: Downloads(async (_, _, progress, cancel) =>
        {
            progress!.Report(50_000_000);
            there.SetResult();
            await Task.Delay(Timeout.Infinite, cancel);
        }));
        await OnStart([], async w =>
        {
            await w.LookForNewVersion();
            var d = TestWindows.Shown(w);
            Assert.False(Named(d, "Stop the update").IsVisible);
            Click(Named(d, "Update now"));
            await there.Task;
            string says = Lang.T("newVersion.msg.downloading", "1.10.0", 50, 200);
            await TestWindows.Until(() => Texts(d).Contains(says));
            Assert.Equal(0.25, d.GetLogicalDescendants().OfType<ProgressBar>().Single().Value);
            Assert.False(Named(d, "Update now").IsVisible);
            Assert.False(Named(d, "Not now").IsEnabled);

            Click(Named(d, "Stop the update"));
            await TestWindows.Until(() => Named(d, "Update now").IsVisible);
            Assert.False(Named(d, "Stop the update").IsVisible);
            Assert.Contains(Lang.T("newVersion.msg.update"), Texts(d));
            Click(Named(d, "Not now"));
            await w.NewVersionTold;
            Assert.Null(Program.StartAgain);
            Assert.True(w.IsVisible);
        });
    }

    [AvaloniaFact]
    public async Task AnUpdateThatFailsSaysWhyAndTheLinksStay()
    {
        Latest("1.10.0", update: Downloads((_, _, _, _) => throw new ReleaseFileException(ReleaseFileTrouble.Offline, "no route")));
        await OnStart([], async w =>
        {
            await w.LookForNewVersion();
            var d = TestWindows.Shown(w);
            Click(Named(d, "Update now"));
            string why = Lang.T("newVersion.error.failed", "no route");
            await TestWindows.Until(() => d.GetLogicalDescendants().OfType<SelectableTextBlock>().Any(t => t.IsVisible && t.Text == why));
            Assert.All(Sites, s => Assert.True(Named(d, s).IsEnabled));
            Click(Named(d, "Not now"));
            await w.NewVersionTold;
            Assert.Null(Program.StartAgain);
        });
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
    }

    [AvaloniaFact]
    public async Task ThePopUpShowsOnlyCatalogueTexts()
    {
        using var pseudo = new PseudoLang();
        var check = Latest("1.10.0", update: Downloads((_, _, _, _) => Task.CompletedTask));
        var owner = Owner();
        var shown = NewVersionDialog.Show(owner, check, "1.10.0", _ => Task.FromResult(true));
        var d = TestWindows.Shown(owner);
        Assert.Empty(PseudoLang.Untranslated(d, [.. Sites, "1.10.0", "1.9.0"]));
        d.Close();
        await shown;
    }

    [AvaloniaFact]
    public async Task TheDriverShowsThePopUp()
    {
        await OnStart([], async w =>
        {
            await Driver.Run(w, "newversion 9999.0.0");
            Assert.Equal("9999.0.0", VersionCheck.Shared.Newer);
            TestWindows.Shown(w).Close();
            await w.NewVersionTold;
            await Assert.ThrowsAsync<ArgumentException>(() => Driver.Run(w, "newversion"));
            // No package in the folder: said, and nothing is updated.
            await Assert.ThrowsAsync<EditorUpdateException>(() => Driver.Run(w, "update " + _dir));
        });
    }

    /// <summary>The switch in Settings.</summary>
    private static CheckBox Switch(Window d) => d.GetLogicalDescendants().OfType<CheckBox>().Single(b => b.Name == "CheckVersions");
}
