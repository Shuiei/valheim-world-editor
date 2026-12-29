using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using TerrainEditor.App;

namespace TerrainEditor.Desktop;

/// <summary>What is inside, listed with counts.</summary>
internal sealed partial class DungeonInfoPanel
{
    /// <summary>Each group's heading and its lines: a line for each chest, and one for each kind of anything else.</summary>
    /// <param name="site">The dungeon.</param>
    private void FillLists(DungeonSite site)
    {
        Lists.Children.Clear();
        foreach (var group in Enum.GetValues<DungeonContents.Group>())
        {
            var found = site.Found.Where(f => f.Group == group).ToList();
            Lists.Children.Add(Ui.Counted(Lang.T(group switch
            {
                DungeonContents.Group.Chest => "inside.head.chests",
                DungeonContents.Group.Loot => "inside.head.loot",
                DungeonContents.Group.Ore => "inside.head.ore",
                _ => "inside.head.spawners",
            }), found.Sum(f => f.Count)));
            var lines = group == DungeonContents.Group.Chest ? found.Select(f => Line(f.Name, Holds(f), [f]))
                : found.GroupBy(f => f.Item ?? f.Name).OrderBy(g => g.Key, StringComparer.OrdinalIgnoreCase)
                    .Select(g => Line(Lang.T("inside.line.many", g.Key, g.Sum(f => f.Count)), string.Join(", ", g.First().Creatures), [.. g]));
            foreach (var line in lines)
            {
                Lists.Children.Add(line);
            }
        }
    }

    /// <summary>What a chest holds, in words.</summary>
    private static string Holds(DungeonContents.Found chest) => chest.Problem is { } why ? Lang.T("inside.chest.unreadable", why)
        : chest.Items is not { } items ? Lang.T("inside.chest.notFilled")
        : items.Count == 0 ? Lang.T("inside.chest.empty") : string.Join(", ", items.Select(i => Lang.T("inside.line.many", i.Name, i.Count)));

    /// <summary>A line: a click goes to its thing, each click more to the next one of the same kind.</summary>
    /// <param name="name">Its name, with how many there are.</param>
    /// <param name="more">What else is said of it, under the name; empty: nothing.</param>
    /// <param name="things">The things it stands for.</param>
    private Button Line(string name, string more, IReadOnlyList<DungeonContents.Found> things)
    {
        var text = new StackPanel { Children = { new TextBlock { Text = name, FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis } } };
        if (more.Length > 0)
        {
            text.Children.Add(Ui.Hint(more));
        }
        var line = new Button { Content = text, Padding = new Thickness(6, 3), HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Left }
            .Classed("ghost").Tip(things.Count > 1 ? "inside.lines" : "inside.line");
        int next = 0;
        line.Click += (_, _) =>
        {
            Ask(things[next]);
            next = (next + 1) % things.Count;
        };
        return line;
    }
}
