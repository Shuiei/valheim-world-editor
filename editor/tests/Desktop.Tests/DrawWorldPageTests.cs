using Avalonia.Headless.XUnit;
using TerrainEditor.App;
using Xunit;
using static TerrainEditor.Desktop.Tests.NewWorldPageTests;
using K = TerrainEditor.App.MasterMap.Kind;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// The Draw a world page past the drawing: the world it makes seen from above with what is missing on it, the checks
/// beside the drawing, and Create.
/// </summary>
public class DrawWorldPageTests
{
    [AvaloniaFact]
    public async Task TheChecksFollowTheDrawing()
    {
        using var r = new DrawWorldRun();
        await r.ChecksSay("No start point is drawn, and the middle of the world is water");
        Assert.Contains("No Swamp drawn: no Bonemass", Texts(r.P.Checks));
        Assert.Contains("are checked when the World view shows this drawing's world", Texts(r.P.Checks));
        r.ClickMap(0, 0);
        await TestWindows.Until(() => !Texts(r.P.Checks).Contains("the middle of the world is water", StringComparison.Ordinal), SeedWait);
        Assert.Contains("No Swamp drawn: no Bonemass", Texts(r.P.Checks));
        Assert.DoesNotContain("No Meadows drawn", Texts(r.P.Checks));
    }

    [AvaloniaFact]
    public async Task TheWorldViewShowsTheWorldMadeAndWhatHasNoPlaceOnIt()
    {
        using var r = new DrawWorldRun();
        r.Press("Fill");
        r.ClickMap(0, 0);
        Assert.Equal(K.Meadows, r.KindAt(5000, 5000));
        r.Press("World");
        Assert.True(r.P.Loading.IsVisible);
        Assert.True(r.P.Preview.IsVisible);
        Assert.False(r.P.Canvas.IsVisible);
        // Nothing to paint on, nor to open or undo, meanwhile.
        Assert.False(r.P.ToolsCard.IsEnabled);
        Assert.False(r.P.PictureButtons.IsEnabled);
        await TestWindows.Until(() => !r.P.Loading.IsVisible, SeedWait);
        // All Meadows: the start has its place, and what the game keeps in other biomes has none.
        string facts = Texts(r.P.Facts);
        Assert.Contains("No place for: ", facts);
        Assert.Contains("The Elder", facts);
        Assert.Contains("Haldor", facts);
        Assert.DoesNotContain("The start,", facts);
        Assert.NotEmpty(r.P.Preview.Dots);
        await r.ChecksSay("No Sunken Crypts: no iron");
        Assert.DoesNotContain("Looking where the dungeons will be", Texts(r.P.Checks));
        // The buttons over the map are the world's now.
        Settle();
        float all = r.P.Preview.MetersPerPixel;
        r.Press("+");
        Assert.Equal(all / 1.6f, r.P.Preview.MetersPerPixel, 3);
        r.Press("−");
        Assert.Equal(all, r.P.Preview.MetersPerPixel, 3);
        r.Press("+");
        r.Press("⤢");
        Assert.Equal(all, r.P.Preview.MetersPerPixel, 3);
        // Back to the drawing, and to the same world: not made again.
        r.Press("Drawing");
        Assert.True(r.P.Canvas.IsVisible);
        Assert.False(r.P.Preview.IsVisible);
        Assert.True(r.P.ToolsCard.IsEnabled);
        Assert.True(r.P.PictureButtons.IsEnabled);
        var made = r.P.Pending;
        r.Press("World");
        Assert.False(r.P.Loading.IsVisible);
        Assert.Same(made, r.P.Pending);
    }

    [AvaloniaFact]
    public async Task AWorldMadeOfADrawingChangedSinceIsNotShown()
    {
        using var r = new DrawWorldRun();
        r.ClickMap(0, 0);
        r.Press("World");
        r.P.Undo();
        await TestWindows.Until(() => !r.P.Loading.IsVisible, SeedWait);
        Assert.Empty(r.P.Facts.Children);
        Assert.Empty(r.P.Preview.Dots);
    }

    [AvaloniaFact]
    public async Task CreateChecksTheNameThenAsksForTheWorldDrawn()
    {
        using var r = new DrawWorldRun();
        r.ClickMap(0, 0);
        var asked = new List<(string Folder, string Name, string Seed, string? Generator)>();
        var making = new TaskCompletionSource();
        r.P.CreateRequested = (folder, name, seed, rules) =>
        {
            asked.Add((folder, name, seed, rules.Generator?.Id));
            return making.Task;
        };
        r.P.NameBox.Text = "a/b";
        await r.P.AskCreate();
        Assert.StartsWith("Give the world a name that can be a file name", r.P.Problem.Text);
        Assert.Empty(asked);
        r.P.NameBox.Text = " Isle ";
        r.P.SeedBox.Text = " abc ";
        var create = r.P.AskCreate();
        Assert.Equal("", r.P.Problem.Text);
        await TestWindows.Until(() => asked.Count > 0, SeedWait);
        Assert.Equal((r.PathOf("Isle"), "Isle", "abc", MasterMapWorlds.Id), Assert.Single(asked));
        // Held as it was copied until the world is made.
        Assert.False(r.P.Create.IsEnabled);
        Assert.False(r.P.Canvas.IsHitTestVisible);
        Assert.False(r.P.PictureButtons.IsEnabled);
        making.SetResult();
        await create;
        Assert.True(r.P.Create.IsEnabled);
        Assert.True(r.P.Canvas.IsHitTestVisible);
        Assert.True(r.P.PictureButtons.IsEnabled);
    }

    [AvaloniaFact]
    public async Task CreateWithoutASeedTakesTheFixedOneAndWithNobodyListeningMakesNothing()
    {
        using var r = new DrawWorldRun();
        r.P.NameBox.Text = "Isle";
        await r.P.AskCreate();
        Assert.Equal("", r.P.Problem.Text);
        Assert.True(r.P.Create.IsEnabled);
        string? seed = null;
        r.P.CreateRequested = (_, _, s, _) => { seed = s; return Task.CompletedTask; };
        await r.P.AskCreate();
        Assert.Equal("Drawn", seed);
    }

    [AvaloniaFact]
    public void StartGoesBackAndWithoutWorldFoldersTheInstalledGamesIsOffered()
    {
        using var page = new DrawWorldPage([]);
        Assert.Equal(Places.GameWorldRoot(AppSettings.Load()), Assert.Single((List<string>)page.Where.Tag!));
        int back = 0;
        page.BackRequested += () => back++;
        Click(DrawWorldRun.ButtonIn(page.View, "Start"));
        Assert.Equal(1, back);
    }
}
