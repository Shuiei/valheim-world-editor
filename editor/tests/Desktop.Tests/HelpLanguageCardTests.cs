using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using TerrainEditor.App;
using WorldEditor.Tests;
using Xunit;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// The card that offers a translated Help, on the start page, in Settings and in the Help window: what it says and which
/// buttons it has in each state, and that a download started in one is followed by the others.
/// </summary>
[Collection("DataDir")]
public sealed class HelpLanguageCardTests
{
    /// <summary>The card's buttons shown, by their words.</summary>
    private static List<string> Buttons(HelpLanguageCard card) =>
        [.. new[] { card.DownloadButton, card.KeepButton, card.CancelButton, card.RemoveButton }.Where(b => b.IsVisible).Select(b => (string)b.Content!)];

    /// <summary>Clicks a button, and runs what it starts.</summary>
    private static void Click(Button b)
    {
        b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();
    }

    /// <summary>Shows cards in a window, and closes it.</summary>
    private static async Task Shown(Func<Task> test, params HelpLanguageCard[] cards)
    {
        var all = new StackPanel();
        all.Children.AddRange(cards.Select(c => c.View));
        var w = new Window { Width = 700, Height = 500, Content = all };
        w.Show();
        try
        {
            await test();
        }
        finally
        {
            w.Close();
        }
    }

    [AvaloniaFact]
    public async Task TheOfferIsDownloadedAndEveryCardFollows()
    {
        using var offered = new HelpOffered(language: null);
        var start = new HelpLanguageCard(HelpCardPlace.Start, "fr");
        var settings = new HelpLanguageCard(HelpCardPlace.Settings, "fr");
        await Shown(
            async () =>
            {
                Assert.True(start.View.IsVisible);
                Assert.Contains("12 MB", start.Message.Text);
                Assert.Contains(Ui.Tilde(TranslatedHelp.Folder), start.Message.Text);
                Assert.Equal(["Download (12 MB)", "Keep the English Help"], Buttons(start));
                var go = new TaskCompletionSource();
                offered.Meanwhile = (progress, _) =>
                {
                    progress!.Report(3_000_000);
                    return go.Task;
                };
                Click(start.DownloadButton);
                await TestWait(() => settings.Bar.Value > 0);
                Assert.Equal(0.25, settings.Bar.Value);
                Assert.Contains("3 of 12 MB", settings.Message.Text);
                Assert.Equal(["Stop the download"], Buttons(start));
                Assert.Equal(["Stop the download"], Buttons(settings));
                go.SetResult();
                await TestWait(() => offered.Downloads.Running == null);
                Assert.Equal([], Buttons(start));
                Assert.Contains(Path.Combine(Ui.Tilde(TranslatedHelp.Folder), "fr"), start.Message.Text);
                Assert.Equal(["Remove the translated Help"], Buttons(settings));
                Click(settings.RemoveButton);
                Assert.False(Directory.Exists(HelpOffered.French));
                // Answered already: only the download is left to have.
                Assert.Equal(["Download (12 MB)"], Buttons(settings));
            },
            start,
            settings);
    }

    /// <summary>Waits until something is so (a download's steps come by the window's thread).</summary>
    private static async Task TestWait(Func<bool> so)
    {
        for (int i = 0; i < 500 && !so(); i++)
        {
            await Task.Delay(10, TestContext.Current.CancellationToken);
            Dispatcher.UIThread.RunJobs();
        }
        Assert.True(so());
    }

    [AvaloniaFact]
    public async Task ANoHidesTheOfferForGoodAndSettingsKeepsTheDownload()
    {
        using var offered = new HelpOffered(language: null);
        var start = new HelpLanguageCard(HelpCardPlace.Start, "fr");
        var settings = new HelpLanguageCard(HelpCardPlace.Settings, "fr");
        await Shown(
            () =>
            {
                Click(start.KeepButton);
                Assert.False(start.View.IsVisible);
                Assert.Equal(["Download (12 MB)"], Buttons(settings));
                Assert.False(new HelpLanguageCard(HelpCardPlace.Start, "fr").View.IsVisible);
                // The language chosen in Settings: another one's Help, or none.
                settings.Code = "en";
                Assert.False(settings.View.IsVisible);
                settings.Code = "it";
                Assert.False(settings.View.IsVisible);
                settings.Code = "fr";
                Assert.True(settings.View.IsVisible);
                return Task.CompletedTask;
            },
            start,
            settings);
    }

    [AvaloniaFact]
    public async Task AFailedDownloadSaysWhyAndCanBeTriedAgain()
    {
        using var offered = new HelpOffered(language: null) { Meanwhile = (_, _) => throw new ReleaseFileException(ReleaseFileTrouble.Offline, "No connection.") };
        var start = new HelpLanguageCard(HelpCardPlace.Start, "fr");
        await Shown(
            async () =>
            {
                Assert.False(start.Error.IsVisible);
                Click(start.DownloadButton);
                await TestWait(() => start.Error.IsVisible);
                Assert.Equal("No connection.", start.Error.Text);
                Assert.Equal(["Download (12 MB)", "Keep the English Help"], Buttons(start));
                offered.Meanwhile = (_, cancel) => Task.Delay(Timeout.Infinite, cancel);
                Click(start.DownloadButton);
                Assert.False(start.Error.IsVisible);
                Click(start.CancelButton);
                await TestWait(() => offered.Downloads.Running == null);
                Assert.False(start.Error.IsVisible);
                Assert.Equal(["Download (12 MB)", "Keep the English Help"], Buttons(start));
            },
            start);
    }

    [AvaloniaFact]
    public async Task AnOlderHelpOffersTheNewOne()
    {
        using var offered = new HelpOffered(language: null);
        HelpOffered.PutByHand("1.1.0");
        var start = new HelpLanguageCard(HelpCardPlace.Start, "fr");
        var help = new HelpLanguageCard(HelpCardPlace.Help, "fr");
        await Shown(
            () =>
            {
                Assert.Contains("1.1.0", start.Message.Text);
                Assert.Equal(["Download the new one (12 MB)", "Not now"], Buttons(start));
                Assert.Equal(["Download the new one (12 MB)", "Remove the translated Help"], Buttons(help));
                return Task.CompletedTask;
            },
            start,
            help);
    }

    [AvaloniaFact]
    public void ABuildThatDownloadsNothingShowsNoCardAndOneWithoutFilesSaysSo()
    {
        using (new HelpOffered(language: null, downloads: false))
        {
            HelpOffered.PutByHand("1.1.0");
            Assert.All(Enum.GetValues<HelpCardPlace>(), p => Assert.False(new HelpLanguageCard(p, "fr").View.IsVisible));
        }
        using (new HelpOffered(language: null, listed: false))
        {
            Assert.False(new HelpLanguageCard(HelpCardPlace.Start, "fr").View.IsVisible);
            var settings = new HelpLanguageCard(HelpCardPlace.Settings, "fr");
            Assert.Equal(Lang.T("helpLang.msg.unavailable", "Français"), settings.Message.Text);
            Assert.Empty(Buttons(settings));
        }
    }

    [AvaloniaFact]
    public async Task TheHelpWindowIsDrawnAgainInTheLanguageDownloadedAndRemoved()
    {
        using var offered = new HelpOffered();
        var w = HelpWindow.Open(new HelpTarget("map.md"));
        try
        {
            Assert.Equal("map.md", w.ShownFile);
            Assert.True(w.LanguageCard.DownloadButton.IsVisible);
            await offered.Downloads.Download("fr");
            Assert.Equal("fr/map.md", w.ShownFile);
            Assert.Equal("Premiers pas", HelpContents.Sections[0].Title);
            // Its folder deleted by hand: English once the Help is opened again.
            Directory.Delete(HelpOffered.French, true);
            HelpWindow.Open(new HelpTarget("map.md"));
            Assert.Equal("map.md", w.ShownFile);
        }
        finally
        {
            w.Close();
        }
    }

    [AvaloniaFact]
    public void SettingsShowsTheHelpOfTheLanguageChosen()
    {
        using var offered = new HelpOffered(language: null);
        var form = new SettingsDialog.Form(offered.Settings);
        form.Build();
        Assert.False(form.HelpCard.View.IsVisible);
        var languages = form.Dialog.GetLogicalDescendants().OfType<ComboBox>().Single(b => b.Name == "Language");
        languages.SelectedItem = "Français";
        Assert.Equal("fr", form.HelpCard.Code);
        Assert.True(form.HelpCard.View.IsVisible);
        languages.SelectedItem = "English";
        Assert.False(form.HelpCard.View.IsVisible);
    }

    [AvaloniaFact]
    public void TheCardShowsOnlyCatalogueTexts()
    {
        using var offered = new HelpOffered(language: null);
        using var pseudo = new PseudoLang();
        string[] data = ["Français", "fr", Ui.Tilde(TranslatedHelp.Folder)];
        void Check() => Assert.All(Enum.GetValues<HelpCardPlace>(), p => Assert.Empty(PseudoLang.Untranslated(new HelpLanguageCard(p, "fr").View, data)));
        Check();
        HelpOffered.PutByHand("1.1.0");
        Check();
        HelpOffered.PutByHand(HelpOffered.Version);
        Check();
    }

    [AvaloniaFact]
    public async Task TheDriverOffersAReleasesFilesFromAFolder()
    {
        using var offered = new HelpOffered(language: null);
        string dir = Directory.CreateTempSubdirectory("vwe-release-").FullName;
        var w = new MainWindow(load: false);
        try
        {
            byte[] zip;
            using (var bytes = new MemoryStream())
            {
                using (var archive = new System.IO.Compression.ZipArchive(bytes, System.IO.Compression.ZipArchiveMode.Create, leaveOpen: true))
                {
                    archive.CreateEntry("fr/README.md");
                }
                zip = bytes.ToArray();
            }
            string version = File.ReadAllText(Path.Combine(Fixtures.Root, "..", "..", "..", "VERSION")).Trim();
            string file = Path.Combine(dir, TranslatedHelp.FileName(version, "fr"));
            await File.WriteAllBytesAsync(file, zip, TestContext.Current.CancellationToken);
            await Driver.Run(w, $"helpfiles {dir} {dir}/lang 1");
            await HelpDownloads.Shared.Download("fr");
            Assert.Null(HelpDownloads.Shared.Problem("fr"));
            Assert.True(File.Exists(Path.Combine(dir, "lang", "fr", "README.md")));
            // Not on the release any more.
            File.Delete(file);
            await HelpDownloads.Shared.Download("fr");
            Assert.Equal(Lang.T("download.notThere", version), HelpDownloads.Shared.Problem("fr"));
            await Assert.ThrowsAsync<ArgumentException>(() => Driver.Run(w, "helpfiles"));
        }
        finally
        {
            w.Close();
            Directory.Delete(dir, true);
        }
    }
}
