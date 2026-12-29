using System.Numerics;
using Avalonia.Controls;
using Avalonia.Media;
using TerrainEditor.App;
using TerrainEditor.Editing;

namespace TerrainEditor.Desktop;

/// <summary>
/// The dungeon whose entrance stands in the zone picked: go to it, or inspect it. Said only with Show ruins on: a
/// dungeon is a thing to find, and its name on the map would give it away.
/// </summary>
public sealed partial class MapPage
{
    /// <summary>What dungeon is there; with Show ruins off, how to see whether there is one.</summary>
    internal TextBlock DungeonText { get; } = new() { FontSize = 12, TextWrapping = TextWrapping.Wrap };
    /// <summary>Opens the area and goes up to the dungeon.</summary>
    internal Button DungeonGo { get; } = new Button { Content = Lang.T("dungeon.label.toDungeon"), FontSize = 12 }.Tip("inside.go");
    /// <summary>Opens the area and the panel about the dungeon.</summary>
    internal Button DungeonInspect { get; } = new Button { Content = Lang.T("inside.label.inspect"), FontSize = 12 }.Tip("inside.inspect");
    /// <summary>The two buttons; hidden while no dungeon is known to be there.</summary>
    private readonly WrapPanel _dungeonButtons = new() { ItemSpacing = 6, LineSpacing = 6 };
    /// <summary>The entrance in the zone picked; null: none, or Show ruins is off.</summary>
    private Vector3? _entrance;

    /// <summary>A dungeon was asked for: the zone picked, the area's size, the entrance's place, and whether to inspect it.</summary>
    public event Action<int, int, int, Vector3, bool>? DungeonRequested;

    /// <summary>The dungeon's part of the picked zone's box.</summary>
    private StackPanel BuildDungeonSpot()
    {
        void Ask(bool inspect)
        {
            if (Spot is var (x, z) && _entrance is { } entrance)
            {
                DungeonRequested?.Invoke(x, z, Size, entrance, inspect);
            }
        }
        DungeonGo.Click += (_, _) => Ask(false);
        DungeonInspect.Click += (_, _) => Ask(true);
        RuinsBox.IsCheckedChanged += (_, _) => ShowDungeon();
        _dungeonButtons.Children.AddRange([DungeonGo, DungeonInspect]);
        return new StackPanel { Spacing = 6, Children = { DungeonText, _dungeonButtons } };
    }

    /// <summary>
    /// Shows the dungeon of the zone picked. With Show ruins off, the same line for every zone, whether it has a dungeon
    /// or not.
    /// </summary>
    private void ShowDungeon()
    {
        _entrance = null;
        bool open = RuinsBox.IsChecked == true;
        string text = open ? "" : Lang.T("inside.hint.hidden");
        if (open && Spot is var (x, z) && _session?.World is { } world)
        {
            bool Here(Vector3 at, int location) => Save.ChunkMath.SectorOf(at.X, at.Z) == (x, z) && DungeonEntrances.LeadsIn(location);
            (Vector3 Position, int Location) found;
            int planned = 0;
            lock (world.Sync)
            {
                found = world.Locations.Find(l => Here(l.Position, l.Location));
                if (found.Location == 0)
                {
                    planned = world.Zones?.Locations.Find(l => !l.Placed && Here(l.Position, l.Hash)).Hash ?? 0;
                }
            }
            if (found.Location != 0)
            {
                _entrance = found.Position;
                text = Lang.T("inside.label.here", DungeonEntrances.NameBehind(found.Location).Shown);
            }
            else if (planned != 0)
            {
                // The game knows it will be there, and makes it with its zone: no entrance to go to before.
                text = Lang.T("inside.label.here", DungeonEntrances.NameBehind(planned).Shown) + "\n" + Lang.T("dungeon.error.notLaidOut");
            }
        }
        DungeonText.Text = text;
        DungeonText.Foreground = open ? Ui.Text : Ui.Muted;
        DungeonText.IsVisible = text.Length > 0;
        _dungeonButtons.IsVisible = _entrance != null;
    }
}
