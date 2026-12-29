using System.Numerics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;
using TerrainEditor.App;
using TerrainEditor.Editing;
using Xunit;

using static TerrainEditor.Desktop.Tests.SharedButtons;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// The panel about a dungeon (DungeonInfoPanel), its plan (DungeonPlanView) and the card an entrance offers
/// (EntranceCard): what they say of a dungeon, level by level, and what a click on each part asks for.
/// </summary>
[Collection("World files")]
public class DungeonInfoPanelTests
{
    /// <summary>The panel, shown in a window, on the made crypt.</summary>
    private static (DungeonInfoPanel Panel, DungeonSite Site, Vector3 At, Window W) Open()
    {
        var (s, at) = MadeCrypt.Flat();
        var site = DungeonSites.At(s.Scene, at)!;
        var panel = new DungeonInfoPanel();
        panel.Show(site);
        panel.Card.IsVisible = true;
        var w = new Window { Width = 600, Height = 900, Content = panel.Card };
        w.Show();
        return (panel, site, at, w);
    }

    /// <summary>The words of the lists, line by line.</summary>
    private static List<string> Words(DungeonInfoPanel panel) =>
        [.. panel.Lists.Children.Select(c => string.Join(" | ", (c is Button { Content: Panel lines } ? lines.Children.OfType<TextBlock>() : c.GetVisualDescendants().OfType<TextBlock>()).Select(t => t.Text)))];

    /// <summary>The line of the lists that starts with these words.</summary>
    private static Button Line(DungeonInfoPanel panel, string start, int which = 0) =>
        panel.Lists.Children.OfType<Button>().Where(b => ((TextBlock)((Panel)b.Content!).Children[0]).Text!.StartsWith(start, StringComparison.Ordinal)).ElementAt(which);

    [AvaloniaFact]
    public void ItListsWhatIsInsideWithCounts()
    {
        var (panel, site, _, _) = Open();
        Assert.Equal("Burial Chambers", panel.Title.Text);
        Assert.Equal("3 room(s), 2 levels", panel.Summary.Text);
        Assert.True(panel.Go.IsEnabled && panel.Back.IsVisible && panel.Levels.IsVisible);
        Assert.Equal((0, 2), (panel.Level, panel.Levels.Children.Count));
        var words = Words(panel);
        Assert.Contains("TreasureChest_forestcrypt | IronScrap × 3", words);
        Assert.Contains("TreasureChest_forestcrypt | The game has not filled it yet: it does when a player comes near.", words);
        Assert.Contains("mudpile2 × 2", words);
        Assert.Contains("Pickable_Mushroom_yellow × 1", words);
        Assert.Contains("Spawner_Blob × 1 | Blob", words);
        // Four headings and five lines.
        Assert.Equal(9, words.Count);
        Assert.Same(site, panel.Site);
    }

    [AvaloniaFact]
    public void AChestSaysWhenItIsEmptyAndWhenItCannotBeRead()
    {
        var (panel, site, at, _) = Open();
        DungeonContents.Found Chest(IReadOnlyList<DungeonContents.Held>? items, string? problem) => new(DungeonContents.Group.Chest, 0, "TreasureChest_forestcrypt", at) { Items = items, Problem = problem };
        panel.Show(site with { Found = [Chest([], null), Chest(null, "too short")] });
        Assert.Contains("TreasureChest_forestcrypt | Empty", Words(panel));
        Assert.Contains("TreasureChest_forestcrypt | Its contents could not be read: too short", Words(panel));
    }

    [AvaloniaFact]
    public void ALineAsksForItsThingsOneAfterTheOther()
    {
        var (panel, site, at, _) = Open();
        List<Vector3> asked = [];
        panel.ThingAsked += (s, f) =>
        {
            Assert.Same(site, s);
            asked.Add(f.Position - at);
        };
        var mud = Line(panel, "mudpile2");
        Click(mud);
        Click(mud);
        Click(mud);
        Assert.Equal(2, asked.Distinct().Count());
        Assert.Equal(asked[0], asked[2]);
        // On the other level: its plan is shown.
        Click(Line(panel, "Pickable_Mushroom"));
        Assert.Equal(MadeCrypt.Mushroom, asked[^1]);
        Assert.Equal(1, panel.Level);
        Assert.Equal([false, true], panel.Levels.Children.Cast<ToggleButton>().Select(b => b.IsChecked == true));
    }

    [AvaloniaFact]
    public void ItsButtonsAskForTheViewAndForALevel()
    {
        var (panel, site, _, _) = Open();
        List<string> asked = [];
        panel.GoAsked += s => asked.Add("go " + ReferenceEquals(s, site));
        panel.BackAsked += s => asked.Add("back " + ReferenceEquals(s, site));
        panel.LevelChosen += (_, l) => asked.Add("level " + l);
        panel.Closed += () => asked.Add("closed");
        Click(panel.Go);
        Click(panel.Back);
        Click((Button)panel.Levels.Children[1]);
        Assert.Equal(1, panel.Level);
        // Read again after a change: the level stays. Shown for another: where a player arrives.
        panel.Show(site with { Found = [] });
        Assert.Equal(1, panel.Level);
        panel.Show(site, 0);
        Assert.Equal(0, panel.Level);
        Click(panel.Card.GetVisualDescendants().OfType<Button>().First(b => b.HorizontalAlignment == Avalonia.Layout.HorizontalAlignment.Right));
        Assert.Equal(["go True", "back True", "level 1", "closed"], asked);
        Assert.Null(panel.Site);
        Assert.False(panel.Card.IsVisible);
        // With nothing shown they ask for nothing.
        Click(panel.Go);
        Click(panel.Back);
        Assert.Equal(4, asked.Count);
    }

    [AvaloniaFact]
    public void OtherDungeonsAreSummedUpInTheirOwnWords()
    {
        var (panel, site, _, _) = Open();
        panel.Show(site with { Problem = Said.Of("dungeon.error.notLaidOut") });
        Assert.StartsWith("The game has not laid this dungeon out yet", panel.Summary.Text);
        Assert.False(panel.Go.IsEnabled);
        panel.Show(site with { Rooms = null, Entrance = null });
        Assert.Equal("Built of pieces, 2 levels", panel.Summary.Text);
        Assert.False(panel.Back.IsVisible);
        panel.Show(site with { Rooms = null, Layout = DungeonLayout.OfRooms([]) });
        Assert.Equal("One cave, without separate rooms", panel.Summary.Text);
        Assert.False(panel.Levels.IsVisible);
        // Its plan is only what is in it.
        Assert.Empty(panel.Plan.Children.OfType<Polygon>());
        Assert.NotEmpty(panel.Plan.Children.OfType<Ellipse>());
    }

    [AvaloniaFact]
    public void ThePlanShowsTheLevelsRoomsDoorsAndThings()
    {
        var (panel, _, at, w) = Open();
        // Two rooms on the level, one over it.
        Assert.Equal(3, panel.Plan.Children.OfType<Polygon>().Count());
        Assert.Contains(panel.Plan.Children, c => c is Polygon && ToolTip.GetTip(c) as string == "forestcrypt_entrance_large");
        // The way in, the door, two chests, two mud piles, the spawner.
        List<string?> dots = [.. panel.Plan.Children.OfType<Ellipse>().Select(d => ToolTip.GetTip(d) as string)];
        Assert.Equal(7, dots.Count);
        Assert.Contains("way in", dots);
        Assert.Contains("door", dots);
        Assert.DoesNotContain("Pickable_Mushroom_yellow", dots);
        // A dot is clicked as its line is.
        Vector3? asked = null;
        panel.ThingAsked += (_, f) => asked = f.Position;
        var spawner = panel.Plan.Children.OfType<Ellipse>().Single(d => ToolTip.GetTip(d) as string == "Spawner_Blob");
        var middle = spawner.TranslatePoint(new Point(3, 3), w)!.Value;
        w.MouseDown(middle, MouseButton.Left);
        w.MouseUp(middle, MouseButton.Left);
        Assert.Equal(at + new Vector3(-3, MadeCrypt.Floor, 12), asked);
        // Upstairs: the mushroom, and no way in.
        panel.ShowLevel(1);
        Assert.Equal("Pickable_Mushroom_yellow", ToolTip.GetTip(Assert.Single(panel.Plan.Children.OfType<Ellipse>())));
    }

    [AvaloniaFact]
    public void APlanIsDrawnNorthUpAtOneScale()
    {
        var plan = new DungeonPlanView(108, 108);
        plan.Draw([new(0, 0), new(100, 50)], [new([new(0, 0), new(100, 0), new(100, 50)], Colors.Red, 1, "room"), new([new(0, 0)], Colors.Blue, 0, null)], [new(new Vector2(100, 50), 10, Colors.Green)]);
        var rooms = plan.Children.OfType<Polygon>().ToList();
        // The south-west corner at the lower left; both ways at the same scale.
        Assert.Equal([new Point(4, 104), new Point(104, 104), new Point(104, 54)], rooms[0].Points);
        Assert.NotNull(rooms[0].Stroke);
        Assert.Null(rooms[1].Stroke);
        var dot = Assert.Single(plan.Children.OfType<Ellipse>());
        Assert.Equal((99, 49), (Canvas.GetLeft(dot), Canvas.GetTop(dot)));
        // Nothing to draw: empty.
        plan.Draw([], [], []);
        Assert.Empty(plan.Children);
    }

    [AvaloniaFact]
    public void TheCardOfAnEntranceStaysInTheViewAndAsksOnce()
    {
        var card = new EntranceCard();
        new Window { Width = 1000, Height = 800, Content = card.Card }.Show();
        List<(Vector3, bool)> asked = [];
        card.Asked += (at, inspect) => asked.Add((at, inspect));
        Assert.False(card.Card.IsVisible);
        var entrance = new Vector3(1, 2, 3);
        card.Show(Said.Raw("Crypt"), entrance, new Point(100, 50), new Size(1000, 800));
        Assert.True(card.Card.IsVisible);
        Assert.Equal("Crypt", card.Title.Text);
        Assert.Equal(new Thickness(112, 62, 0, 0), card.Card.Margin);
        Click(card.Inspect);
        Assert.False(card.Card.IsVisible);
        // In the view's corner: moved into it.
        card.Show(Said.Raw("Crypt"), entrance, new Point(999, 799), new Size(1000, 800));
        Assert.True(card.Card.Margin.Left < 999 && card.Card.Margin.Top < 799, card.Card.Margin.ToString());
        Click(card.Go);
        Assert.Equal([(entrance, true), (entrance, false)], asked);
    }
}
