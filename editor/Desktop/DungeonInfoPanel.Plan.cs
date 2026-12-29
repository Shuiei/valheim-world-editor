using System.Numerics;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Layout;
using Avalonia.Media;
using TerrainEditor.App;

namespace TerrainEditor.Desktop;

/// <summary>The plan of the level shown: rooms, doors, the way in, and a dot for each thing found.</summary>
internal sealed partial class DungeonInfoPanel
{
    /// <summary>The colours of the rooms, of the one a player arrives in, and of the level under it.</summary>
    private static readonly Color Room = Color.Parse("#5a4632"), FirstRoom = Color.Parse("#7a5c3a"), Below = Color.Parse("#1d1915");
    /// <summary>The colours of the way in and of the doors.</summary>
    private static readonly Color WayIn = Color.Parse("#ffffff"), Door = Color.Parse("#5aa9e6");

    /// <summary>The colour of a group's dots.</summary>
    private static Color ColorOf(DungeonContents.Group group) => group switch
    {
        DungeonContents.Group.Chest => Color.Parse("#ffd84a"),
        DungeonContents.Group.Loot => Color.Parse("#7bc47f"),
        DungeonContents.Group.Ore => Color.Parse("#b98a5e"),
        _ => Color.Parse("#e0503f"),
    };

    /// <summary>What the plan's colours mean, a dot and a word each.</summary>
    private static WrapPanel Legend()
    {
        static StackPanel Entry(Color color, string word) => new()
        {
            Orientation = Orientation.Horizontal,
            Spacing = 4,
            Children =
            {
                new Ellipse { Width = 8, Height = 8, Fill = new SolidColorBrush(color), VerticalAlignment = VerticalAlignment.Center },
                new TextBlock { Text = Lang.T(word), FontSize = 11, Foreground = Ui.Muted },
            },
        };
        return new WrapPanel
        {
            ItemSpacing = 10,
            LineSpacing = 2,
            Children =
            {
                Entry(WayIn, "inside.legend.wayIn"), Entry(Door, "inside.legend.door"), Entry(ColorOf(DungeonContents.Group.Chest), "inside.legend.chest"),
                Entry(ColorOf(DungeonContents.Group.Loot), "inside.legend.loot"), Entry(ColorOf(DungeonContents.Group.Ore), "inside.legend.ore"),
                Entry(ColorOf(DungeonContents.Group.Spawner), "inside.legend.spawner"),
            },
        };
    }

    /// <summary>Draws the level shown, the other levels' rooms dark under it.</summary>
    private void DrawPlan()
    {
        if (Site is not { } site)
        {
            return;
        }
        var layout = site.Layout;
        static Vector2 Flat(Vector3 p) => new(p.X, p.Z);
        // A dungeon without rooms or floor pieces (a troll cave) is as wide as what is in it.
        var all = layout.Areas.SelectMany(a => a.Corners).Concat(site.Found.Select(f => Flat(f.Position))).Append(Flat(site.Arrival));
        var shapes = layout.Areas.Where(a => a.Level != Level).Select(a => new DungeonPlanView.Shape(a.Corners, Below, 0, null))
            .Concat(layout.Areas.Where(a => a.Level == Level).Select(a => new DungeonPlanView.Shape(a.Corners, a.Entrance ? FirstRoom : Room, a.Name.Length > 0 ? 0.6 : 0, a.Name.Length > 0 ? a.Name : null)));
        // Chests over the rest: they are the fewest, and what is looked for most.
        var dots = site.Doors.Where(d => layout.LevelOf(d) == Level).Select(d => new DungeonPlanView.Dot(Flat(d), 4, Door, Lang.T("inside.legend.door")))
            .Concat(site.Found.Where(f => layout.LevelOf(f.Position) == Level).OrderByDescending(f => f.Group)
                .Select(f => new DungeonPlanView.Dot(Flat(f.Position), f.Group == DungeonContents.Group.Chest ? 8 : 6, ColorOf(f.Group), f.Item ?? f.Name, () => Ask(f))));
        if (site.ArrivalLevel == Level)
        {
            dots = dots.Append(new DungeonPlanView.Dot(Flat(site.Arrival), 9, WayIn, Lang.T("inside.legend.wayIn")));
        }
        Plan.Draw(all, shapes, dots);
    }
}
