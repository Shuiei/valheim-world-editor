using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using TerrainEditor.App;
using ValheimGen;
using WorldEditor.Tests;
using Xunit;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// The window's Draw a world page: shown in place of the start page, left only once a drawing not saved may go, a world
/// made and opened from it, and a folder that already holds a world refused with the page saying why; and the help each
/// of the window's pages opens.
/// </summary>
[Collection("World files")]
public sealed class MainWindowDrawWorldTests : WorldsFolder
{
    /// <summary>What the window asked and told, in order.</summary>
    private readonly List<string> _asked = [], _told = [];

    /// <summary>A test's own folder for its worlds.</summary>
    public MainWindowDrawWorldTests() : base("vwe-drawnworld-")
    {
    }

    /// <summary>A shown window on its Draw a world page, its questions answered so.</summary>
    private MainWindow OnDrawWorldPage(Func<bool> answer)
    {
        var w = new MainWindow(load: false) { Width = 1600, Height = 1000 };
        w.Show();
        w.Ask = (_, text, _, _) => { _asked.Add(text); return Task.FromResult(answer()); };
        w.Tell = text => { _told.Add(text); return Task.CompletedTask; };
        w.ShowDrawWorld();
        return w;
    }

    /// <summary>Presses the page's button with this tip.</summary>
    private static void Press(DrawWorldPage page, string tip) =>
        page.View.GetLogicalDescendants().OfType<Button>().Single(b => Tips.KeyOf(b) == tip).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

    [AvaloniaFact]
    public void ADrawingNotSavedIsAskedAboutBeforeThePageIsLeft()
    {
        bool leave = false;
        var w = OnDrawWorldPage(() => leave);
        var page = w.DrawWorld!;
        Assert.Equal(Lang.T("world.title.drawWorld", BuildInfo.Version), w.Title);
        Assert.Equal(HelpTopics.DrawWorld, w.HelpTopic());
        // A new sheet, then the one before it back: a change that no picture holds.
        Press(page, "drawWorld.new");
        page.Undo();
        Assert.True(page.Unsaved);

        Press(page, "drawWorld.back");
        Assert.Equal(Lang.T("drawWorld.ask.leave.text"), Assert.Single(_asked));
        Assert.Same(page, w.DrawWorld);
        Assert.Equal(HelpTopics.DrawWorld, w.HelpTopic());

        leave = true;
        Press(page, "drawWorld.back");
        Assert.Equal(2, _asked.Count);
        Assert.Null(w.DrawWorld);
        Assert.Equal(HelpTopics.StartPage, w.HelpTopic());
        w.StartPage!.Stop();
    }

    [AvaloniaFact]
    public void ABlankSheetIsLeftWithoutAQuestion()
    {
        var w = OnDrawWorldPage(() => false);
        Press(w.DrawWorld!, "drawWorld.back");
        Assert.Empty(_asked);
        Assert.Null(w.DrawWorld);
        w.StartPage!.Stop();
    }

    [AvaloniaFact]
    public async Task AWorldIsMadeFromThePageButNeverOverAnother()
    {
        string taken = Fixtures.CopyFixture();
        var w = OnDrawWorldPage(() => true);
        try
        {
            var page = w.DrawWorld!;
            await page.CreateRequested!(taken, "CITest", "abc", WorldRules.Vanilla);
            Assert.Same(page, w.DrawWorld);
            Assert.Null(w.World);
            Assert.StartsWith("Could not make the world:", page.Problem.Text);
            Assert.Contains("already holds a world", page.Problem.Text);
            Assert.Empty(_told);

            // The page is drawn again and again while the world is made and opened: it still has its pictures.
            var making = page.CreateRequested(Path.Combine(Dir, "Fresh"), "Fresh", "abc", WorldRules.Vanilla);
            while (!making.IsCompleted)
            {
                page.Canvas.InvalidateVisual();
                AvaloniaHeadlessPlatform.ForceRenderTimerTick();
                await Task.Delay(5);
            }
            await making;
            Assert.Null(w.DrawWorld);
            Assert.NotNull(w.World);
            Assert.StartsWith("Made Fresh (seed abc).", Assert.Single(_told));
            Assert.True(w.MapShown);
            Assert.Equal(HelpTopics.Map, w.HelpTopic());
        }
        finally
        {
            await w.LeaveWorld();
            w.CloseWithoutAsking();
            Directory.Delete(Path.GetDirectoryName(taken)!, recursive: true);
        }
    }

    [AvaloniaFact]
    public async Task TheHelpFollowsTheNewWorldPageTheWorkshopAndTheRunningGame()
    {
        var page = MainWindowNewWorldTests.OnNewWorldPage();
        Assert.Equal(HelpTopics.NewWorld, page.HelpTopic());
        page.CloseWithoutAsking();

        using var workshop = new BlueprintsPanelRun();
        var w = await workshop.OpenWorkshop();
        w.Tools.ChooseMode(ToolMode.View);
        Assert.Equal(HelpTopics.Workshop, w.HelpTopic());
        w.Tools.ChooseMode(ToolMode.Select);
        Assert.Equal(HelpTopics.Tool(ToolMode.Select), w.HelpTopic());
        await w.LeaveWorkshop();
        w.StartPage?.Stop();

        using var live = new WorldWindowRun();
        await live.OpenLive();
        live.W.Tools.ChooseMode(ToolMode.View);
        Assert.Equal(HelpTopics.Live, live.W.HelpTopic());
    }
}
