using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.LogicalTree;
using Avalonia.Media.Imaging;
using TerrainEditor.App;
using WorldEditor.Tests;
using Xunit;
using static TerrainEditor.Desktop.Tests.SharedButtons;
using static TerrainEditor.Desktop.Tests.StartPageRun;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// The start page's buttons and tiles, which ask the window only when it listens; a world folder opened from its box;
/// the saved worlds looked for by themselves; an address connected to once; pictures replaced, or that cannot be read;
/// and the running game's card with or without where it runs. Runs alone (the folders are shared).
/// </summary>
[Collection("DataDir")]
public sealed class StartPageHeardTests : IDisposable
{
    /// <summary>A 1 × 1 PNG picture.</summary>
    private static readonly byte[] Png = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==");

    private readonly string _dir = Path.Combine(Path.GetTempPath(), "vwe-start-heard-" + Guid.NewGuid().ToString("N")[..8]);
    private readonly string? _folder = Homestead.FolderOverride, _settings = AppSettings.PathOverride;

    public StartPageHeardTests()
    {
        Directory.CreateDirectory(_dir);
        Homestead.FolderOverride = Path.Combine(_dir, "blueprints");
        AppSettings.PathOverride = Path.Combine(_dir, "settings.json");
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        Homestead.FolderOverride = _folder;
        AppSettings.PathOverride = _settings;
        Directory.Delete(_dir, recursive: true);
    }

    /// <summary>The page's button with this tip key.</summary>
    private static Button ButtonOf(StartPage p, string tip) => p.View.GetLogicalDescendants().OfType<Button>().Single(b => Tips.KeyOf(b) == tip);

    [AvaloniaFact]
    public void ItsButtonsAskTheWindowThatListens()
    {
        using var r = new Run();
        Button[] buttons = [ButtonOf(r.P, "start.settings"), r.P.NewBuildingButton, r.P.NewWorldButton, r.P.DrawWorldButton];
        // Nobody listens yet: nothing happens.
        foreach (var b in buttons)
        {
            Click(b);
        }
        var asked = new List<string>();
        r.P.SettingsRequested += () => asked.Add("settings");
        r.P.WorkshopRequested += path => asked.Add("workshop " + (path ?? "empty"));
        r.P.NewWorldRequested += () => asked.Add("new world");
        r.P.DrawWorldRequested += () => asked.Add("draw a world");
        foreach (var b in buttons)
        {
            Click(b);
        }
        Assert.Equal(["settings", "workshop empty", "new world", "draw a world"], asked);
        Assert.Empty(r.Opened);
    }

    [AvaloniaFact]
    public void AWorldFolderInTheBoxIsOpenedByItsButton()
    {
        using var r = new Run();
        r.P.PathBox.Text = null;
        Click(ButtonOf(r.P, "start.open"));
        Assert.Empty(r.Opened);
        Assert.Equal("Enter the world's folder.", r.P.PathError.Text);
        string world = Fixtures.CopyFixture();
        try
        {
            r.P.PathBox.Text = world;
            Click(ButtonOf(r.P, "start.open"));
            Assert.Equal([Lang.T("start.msg.opening")], r.Opened);
            Assert.Equal("", r.P.PathError.Text);
        }
        finally
        {
            Directory.Delete(Path.GetDirectoryName(world)!, recursive: true);
        }
    }

    [AvaloniaFact]
    public async Task TheSavedWorldsAreLookedForAgainByThemselves()
    {
        using var r = new Run();
        List<Worlds.Info> found = [];
        r.P.FindWorlds = _ => found;
        r.P.SetMode("offline");
        await r.P.WorldsCheck!;
        Assert.Empty(r.P.WorldCards.Children.OfType<Button>());
        // A world made while the page is open: shown without Refresh, a few seconds later.
        found = [new Worlds.Info("Added", "/somewhere", DateTime.Now, 1, "a test folder", true, null)];
        await TestWindows.Until(() => r.P.WorldCards.Children.OfType<Button>().Any(), 30000);
        Assert.Contains("Added", Texts(r.P.WorldCards));
        r.P.Stop();
        Assert.False(r.P.Polling);
    }

    [AvaloniaFact]
    public async Task AnAddressIsConnectedToOnceAndNeedsBothItsParts()
    {
        using var game = new FakeGame();
        using var r = new Run();
        r.P.LiveUrl.Text = null;
        r.P.LiveToken.Text = null;
        await r.P.ConnectUrl();
        Assert.Contains("That is not a valid address", r.P.UrlError.Text);
        r.P.LiveUrl.Text = game.Url;
        await r.P.ConnectUrl();
        Assert.Contains("refused the token", r.P.UrlError.Text);
        Assert.Empty(r.Opened);
        // Pressed twice before the first answers: one world opens.
        r.P.LiveToken.Text = game.Token;
        await Task.WhenAll(r.P.ConnectUrl(), r.P.ConnectUrl());
        Assert.Single(r.Opened);
    }

    [AvaloniaFact]
    public async Task TilesFilledAgainShowTheirPicturesAnewAndOpenNothingUnheard()
    {
        using var r = new Run();
        StartPageBlueprintsTests.Blueprint("Hut", 0, Png);
        await r.P.FillBlueprints();
        await r.P.FillHome();
        var (inWorkshop, onHome) = (PictureOf(r.P.BlueprintTiles), PictureOf(r.P.RecentTiles));
        // Nobody listens: a click opens nothing.
        Click(r.P.BlueprintTiles.Children.OfType<Button>().Single());
        Click(r.P.RecentTiles.Children.OfType<Button>().Single());
        Assert.Empty(r.Opened);
        // The pictures shown before are let go: each tile has a new one.
        await r.P.FillBlueprints();
        await r.P.FillHome();
        Assert.NotSame(inWorkshop, PictureOf(r.P.BlueprintTiles));
        Assert.NotSame(onHome, PictureOf(r.P.RecentTiles));
    }

    /// <summary>The picture on the only tile there.</summary>
    private static object PictureOf(Panel tiles) => Assert.Single(tiles.GetLogicalDescendants().OfType<Image>()).Source!;

    [AvaloniaFact]
    public void APictureThatCannotBeReadIsLeftOut()
    {
        // A link to nothing: there as a file, but it cannot be read (even by root).
        string picture = Path.Combine(_dir, "Hut.png");
        File.CreateSymbolicLink(picture, Path.Combine(_dir, "missing.png"));
        Homestead.Entry[] entries = [new(Path.Combine(_dir, "Hut.blueprint"), "Hut", null, null, 3, picture, DateTime.Now)];

        var pictured = (List<(Homestead.Entry Entry, Bitmap? Picture)>)PrivateMethods.Call(typeof(StartPage), "Pictured", null, (object)entries)!;

        var (entry, shown) = Assert.Single(pictured);
        Assert.Equal(entries[0], entry);
        Assert.Null(shown);
    }

    [AvaloniaTheory]
    [InlineData("", "2 player(s) connected", "2 player(s) connected · changes show in game at once")]
    [InlineData("Steam", "2 player(s) connected (Steam)", "2 player(s) connected · changes show in game at once (Steam)")]
    public void TheRunningGamesCardsSayWhereItRunsWhenItIsKnown(string where, string inMyGame, string onHome)
    {
        using var r = new Run();
        var running = new LocalGame.Running(new LocalGame.Bridge("bridge.cfg", where, 5182, "t"), "Midgard", 2);
        string[] texts = Texts(r.P.GameContent(running, "running", where)).Split(" | ");
        Assert.Contains(Lang.T("start.game.running", "Midgard"), texts);
        Assert.Contains(inMyGame, texts);
        var card = (Control)PrivateMethods.Call(typeof(StartPage), "RunningCard", r.P, running, where)!;
        Assert.Contains(onHome, Texts(card).Split(" | "));
    }
}
