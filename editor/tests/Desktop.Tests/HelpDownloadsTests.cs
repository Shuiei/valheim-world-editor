using Avalonia.Headless.XUnit;
using TerrainEditor.App;
using Xunit;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// The translated Help's downloads: when a language is offered at the start (once, never after a no or a folder deleted by
/// hand, again for a newer version of one that is there), and what a download, its failure and a removal leave.
/// </summary>
[Collection("DataDir")]
public sealed class HelpDownloadsTests
{
    [AvaloniaFact]
    public async Task ALanguageIsOfferedOnceUntilItIsAnswered()
    {
        using var offered = new HelpOffered();
        var downloads = offered.Downloads;
        Assert.Equal(HelpState.Missing, downloads.State("fr"));
        Assert.True(downloads.Asks("fr"));
        // English, and a language with no translated Help: nothing is asked.
        Assert.Equal(HelpState.Nothing, downloads.State("en"));
        Assert.Equal(HelpState.Nothing, downloads.State("it"));
        Assert.False(downloads.Asks("en"));
        Assert.False(downloads.Asks("it"));

        downloads.Keep("fr");
        Assert.False(downloads.Asks("fr"));
        Assert.True(downloads.HasAnswer("fr"));
        Assert.Equal(HelpOffered.Version, AppSettings.Load().HelpAnswers["fr"]);

        // Still there to have, by its button; then deleted by hand, nothing is asked.
        await downloads.Download("fr");
        Assert.Equal(HelpState.Here, downloads.State("fr"));
        Assert.Null(downloads.Problem("fr"));
        Directory.Delete(HelpOffered.French, true);
        Assert.Equal(HelpState.Missing, downloads.State("fr"));
        Assert.False(downloads.Asks("fr"));
    }

    [AvaloniaFact]
    public async Task AnOlderHelpIsOfferedAgainOncePerVersion()
    {
        using var offered = new HelpOffered();
        offered.Settings.HelpAnswers["fr"] = "1.1.0";
        HelpOffered.PutByHand("1.1.0");
        Assert.Equal(HelpState.Old, offered.Downloads.State("fr"));
        Assert.True(offered.Downloads.Asks("fr"));
        offered.Downloads.Keep("fr");
        Assert.False(offered.Downloads.Asks("fr"));
        // The old one is shown meanwhile, and the new one takes its place when asked for.
        Assert.Equal("fr/map.md", HelpDocs.ShownFile("map.md"));
        await offered.Downloads.Download("fr");
        Assert.Equal(HelpState.Here, offered.Downloads.State("fr"));
        Assert.Equal(HelpOffered.Version, TranslatedHelp.VersionOf("fr"));
    }

    [AvaloniaFact]
    public void AFolderPutThereByHandIsUsedAndAsksNothingOnceDeleted()
    {
        using var offered = new HelpOffered();
        HelpOffered.PutByHand(null);
        Assert.Equal(HelpState.Here, offered.Downloads.State("fr"));
        Assert.False(offered.Downloads.Asks("fr"));
        Assert.Equal("fr", HelpDocs.Language);
        Directory.Delete(TranslatedHelp.Folder, true);
        Assert.True(HelpDocs.Refresh());
        Assert.Null(HelpDocs.Language);
        Assert.False(offered.Downloads.Asks("fr"));
    }

    [AvaloniaFact]
    public async Task AFailureIsSaidUntilTriedAgainAndAnswersNothing()
    {
        using var offered = new HelpOffered();
        offered.Meanwhile = (_, _) => throw new ReleaseFileException(ReleaseFileTrouble.Offline, "No connection.");
        await offered.Downloads.Download("fr");
        Assert.Equal("No connection.", offered.Downloads.Problem("fr"));
        Assert.True(offered.Downloads.Asks("fr"));

        // The folder cannot be written in (a file is in its place): named, and nothing is kept elsewhere.
        offered.Meanwhile = (_, _) => Task.CompletedTask;
        await File.WriteAllTextAsync(TranslatedHelp.Folder, "", TestContext.Current.CancellationToken);
        await offered.Downloads.Download("fr");
        Assert.Contains(TranslatedHelp.Folder, offered.Downloads.Problem("fr"));
        File.Delete(TranslatedHelp.Folder);

        await offered.Downloads.Download("fr");
        Assert.Null(offered.Downloads.Problem("fr"));
        Assert.Equal(HelpState.Here, offered.Downloads.State("fr"));
    }

    [AvaloniaFact]
    public async Task OneDownloadAtATimeAndACancelledOneSaysNothing()
    {
        using var offered = new HelpOffered();
        offered.Meanwhile = (_, cancel) => Task.Delay(Timeout.Infinite, cancel);
        var run = offered.Downloads.Download("fr");
        Assert.NotNull(offered.Downloads.Running);
        await offered.Downloads.Download("fr");
        Assert.False(run.IsCompleted);
        offered.Downloads.Cancel();
        await run;
        Assert.Null(offered.Downloads.Running);
        Assert.Null(offered.Downloads.Problem("fr"));
        Assert.False(offered.Downloads.HasAnswer("fr"));
        Assert.False(Directory.Exists(TranslatedHelp.Folder));
        offered.Downloads.Cancel();
        // A language with no file: nothing starts.
        await offered.Downloads.Download("it");
        Assert.Null(offered.Downloads.Problem("it"));
    }

    [AvaloniaFact]
    public async Task ARemovedHelpIsInEnglishAgain()
    {
        using var offered = new HelpOffered();
        int changes = 0;
        offered.Downloads.Changed += () => changes++;
        await offered.Downloads.Download("fr");
        Assert.Equal("fr/map.md", HelpDocs.ShownFile("map.md"));
        offered.Downloads.Remove("fr");
        Assert.Equal("map.md", HelpDocs.ShownFile("map.md"));
        Assert.False(Directory.Exists(TranslatedHelp.Folder));
        Assert.False(offered.Downloads.Asks("fr"));
        Assert.True(changes >= 3);
    }

    [AvaloniaFact]
    public async Task ABuildThatDownloadsNothingOffersNothingAndStillReadsAFolderPutByHand()
    {
        using var offered = new HelpOffered(downloads: false);
        Assert.False(offered.Downloads.Enabled);
        Assert.False(offered.Downloads.Asks("fr"));
        await offered.Downloads.Download("fr");
        Assert.False(Directory.Exists(TranslatedHelp.Folder));
        HelpOffered.PutByHand("1.1.0");
        Assert.Equal("fr/map.md", HelpDocs.ShownFile("map.md"));
        Assert.False(offered.Downloads.Asks("fr"));
    }

    [AvaloniaFact]
    public void ABuildThatKnowsNoFilesHasNothingToDownload()
    {
        using var offered = new HelpOffered(listed: false);
        Assert.Equal(HelpState.Unavailable, offered.Downloads.State("fr"));
        Assert.False(offered.Downloads.Asks("fr"));
        // One put there by hand has no newer one to have.
        HelpOffered.PutByHand("1.1.0");
        Assert.Equal(HelpState.Here, offered.Downloads.State("fr"));
    }

    [AvaloniaFact]
    public void ADrivenRunIsOfferedNothingAtTheStart()
    {
        using var offered = new HelpOffered();
        var quiet = new HelpDownloads(HelpOffered.Version, [offered.Downloads.File("fr")!], (_, _, _, _) => Task.CompletedTask) { Quiet = true };
        Assert.Equal(HelpState.Missing, quiet.State("fr"));
        Assert.False(quiet.Asks("fr"));
        // With no settings, an answer is not remembered (and nothing fails).
        quiet.Keep("fr");
        Assert.False(quiet.HasAnswer("fr"));
    }

    [AvaloniaFact]
    public void ATranslationsMissingPageOrPictureIsInEnglish()
    {
        using var offered = new HelpOffered();
        HelpOffered.PutByHand(null);
        Assert.Equal("select.md", HelpDocs.ShownFile("select.md"));
        Assert.Equal("images/map.webp", HelpDocs.Picture("fr/map.md", "images/map.webp"));
        Directory.CreateDirectory(Path.Combine(HelpOffered.French, "images"));
        File.WriteAllBytes(Path.Combine(HelpOffered.French, "images", "map.webp"), [1, 2, 3]);
        Assert.Equal("fr/images/map.webp", HelpDocs.Picture("fr/map.md", "images/map.webp"));
        using (var picture = HelpDocs.Open("fr/images/map.webp"))
        {
            Assert.Equal(3, picture!.Length);
        }
        // No other file next to the program is read as one of the Help's.
        File.WriteAllText(Path.Combine(TranslatedHelp.Folder, "secret.webp"), "x");
        Assert.False(HelpDocs.Has("fr/../secret.webp"));
        Assert.False(HelpDocs.Has("secret.webp"));
        Assert.False(HelpDocs.Has("fr/version.txt"));
    }
}
