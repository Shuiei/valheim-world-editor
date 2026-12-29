using System.Numerics;
using TerrainEditor.App;

namespace TerrainEditor.Desktop;

// Looking inside the dungeons of a world without the Dungeon tool: from an entrance clicked on the map or in the 3D
// view, go up to the dungeon, or inspect it (its layout and what is inside). It only looks: nothing is changed.
public partial class MainWindow
{
    /// <summary>The panel about the dungeon inspected.</summary>
    internal DungeonInfoPanel DungeonInfo { get; } = new();
    /// <summary>What a click on an entrance in the 3D view offers.</summary>
    internal EntranceCard EntranceCard { get; } = new();

    /// <summary>
    /// How high over a level's floor the roofs are cut, in metres: under the lowest ceilings (a burial chamber's
    /// passages are 2.5 m high).
    /// </summary>
    private const double RoomCut = 2;

    /// <summary>The dungeon the view was last taken into: its levels say where the cut is.</summary>
    private DungeonSite? _inside;
    /// <summary>The cut was on when walking or flying began in a dungeon: its metres, put back after; null: it was off.</summary>
    private double? _cutBeforeWalk;

    /// <summary>
    /// The View panel's kinds switched on to see what is in a dungeon, switched off again when it is left: most are
    /// off at first, not to give away what is on the ground.
    /// </summary>
    private readonly HashSet<ObjectKind> _shownInside = [];

    /// <summary>Wires the entrance's card and the panel about a dungeon to the window.</summary>
    private void WireInside()
    {
        View.EntranceClicked += e =>
        {
            if (e is var (entrance, at))
            {
                EntranceCard.Show(Editing.DungeonEntrances.NameBehind(entrance.Location), entrance.Position, at, View.Bounds.Size);
            }
            else
            {
                EntranceCard.Hide();
            }
        };
        EntranceCard.Asked += async (entrance, inspect) => await LookInside(entrance, inspect);
        DungeonInfo.GoAsked += s => GoInside(s, DungeonInfo.Level);
        DungeonInfo.BackAsked += s => ShowEntrance(s.Entrance!.Value);
        DungeonInfo.LevelChosen += GoInside;
        DungeonInfo.ThingAsked += GoToThing;
        DungeonInfo.Closed += () => ShowRight(ChosenRight());
        View.EyeChanged += RoofsWhileWalking;
    }

    /// <summary>
    /// Goes to the dungeon of an entrance, or inspects it: read away from the window's thread. The status bar says why
    /// when there is nothing to go to (the game has not made it yet).
    /// </summary>
    /// <param name="entrance">The entrance's place, in world metres.</param>
    /// <param name="inspect">Inspect it; false: go to it.</param>
    internal async Task LookInside(Vector3 entrance, bool inspect)
    {
        if (await ReadSite(entrance) is not { } site)
        {
            return;
        }
        if (inspect)
        {
            DungeonInfo.Clear();
            DungeonInfo.Show(site);
            ShowRight(DungeonInfo.Card);
        }
        else if (site.Problem is { } why)
        {
            Msg(why);
        }
        else
        {
            GoInside(site, site.ArrivalLevel);
        }
    }

    /// <summary>The dungeon at a place, read on a worker; null (said) when it cannot be, or another area is open by then.</summary>
    private async Task<DungeonSite?> ReadSite(Vector3 at)
    {
        if (View.Scene is not { } scene)
        {
            return null;
        }
        try
        {
            var site = await Task.Run(() => DungeonSites.At(scene, at));
            if (View.Scene != scene)
            {
                return null;
            }
            if (site == null)
            {
                Msg("inside.msg.none");
            }
            return site;
        }
        catch (Exception ex)
        {
            Log.Caught(ex, "reading a dungeon to look inside it");
            Msg("inside.msg.unreadable", ex.Message);
            return null;
        }
    }

    /// <summary>The view up to a level of a dungeon, looking down into its rooms, the roofs cut away.</summary>
    /// <param name="site">The dungeon.</param>
    /// <param name="level">The level.</param>
    private void GoInside(DungeonSite site, int level)
    {
        var (middle, across) = site.Layout.Extent(level) ?? (new Vector2(site.Arrival.X, site.Arrival.Z), 40);
        View.StopWalking();
        View.Orbit(middle.X, middle.Y, 30, 55, Math.Clamp(across * 1.2f, 25, 100), site.FloorOf(level));
        View.ArriveAt(site.Arrival, site.Facing);
        CutAt(site, level, RoomCut);
        // Not the markers of what makes creatures and sounds: they are not there to see.
        ShowInside(site.Things, k => k is not (ObjectKind.SpawnPoints or ObjectKind.Effects or ObjectKind.Other));
    }

    /// <summary>Switches on the kinds of things in a dungeon, until it is left.</summary>
    /// <param name="things">The things, by index.</param>
    /// <param name="shown">Which kinds; null: all of them.</param>
    private void ShowInside(IReadOnlyList<int> things, Func<ObjectKind, bool>? shown = null)
    {
        if (View.Scene is { } s)
        {
            SwitchOnInside(KindsOf(s, things).Where(shown ?? (_ => true)));
        }
    }

    /// <summary>Switches kinds on until the dungeon is left; not remembered as the user's choice.</summary>
    private void SwitchOnInside(IEnumerable<ObjectKind> kinds)
    {
        var off = AreOff(kinds);
        // Noted first: the switches are remembered as they change, but for these.
        _shownInside.UnionWith(off);
        SwitchOn(off);
    }

    /// <summary>The view on an entrance, its building shown: the ruins are off at first, and it is one of them.</summary>
    /// <param name="entrance">The entrance's place, in world metres.</param>
    private void ShowEntrance(Vector3 entrance)
    {
        ToEntrance(entrance);
        SwitchOnInside([ObjectKind.Ruins]);
    }

    /// <summary>Switches off again the kinds switched on for a dungeon.</summary>
    private void HideInside()
    {
        foreach (var k in _shownInside)
        {
            _kindBoxes[k].IsChecked = false;
        }
        _shownInside.Clear();
    }

    /// <summary>The view to a thing in a dungeon, close, and the thing selected; the cut goes over it.</summary>
    private void GoToThing(DungeonSite site, DungeonContents.Found f)
    {
        if (View.Scene is not { } s || f.Index >= s.Things.Count || s.Things[f.Index].Gone)
        {
            return;
        }
        int level = site.Layout.LevelOf(f.Position);
        View.StopWalking();
        View.Orbit(f.Position.X, f.Position.Z, View.Camera.Yaw * 180f / MathF.PI, 55, 14, f.Position.Y);
        CutAt(site, level, Math.Max(RoomCut, Math.Ceiling(f.Position.Y - site.FloorOf(level) + 2)));
        ShowInside([f.Index]);
        View.Select([f.Index]);
    }

    /// <summary>The cut on, counted from a level's floor.</summary>
    private void CutAt(DungeonSite site, int level, double metres)
    {
        _inside = site;
        _cutBeforeWalk = null;
        ViewCut.FromDungeon(site.FloorOf(level));
        ViewCut.Set(metres);
    }

    /// <summary>
    /// The roofs are shown while walking or flying in a dungeon, as a player sees them; back in the usual view the cut
    /// is on again, over the level the walk ended on.
    /// </summary>
    private void RoofsWhileWalking(GlView.EyeMode eye)
    {
        if (eye != View.Eye)
        {
            // Told late: the view has gone on since.
            return;
        }
        if (eye != GlView.EyeMode.Orbit)
        {
            if (View.InDungeon.Inside && ViewCut is { On: true, From: ViewCut.Level.Dungeon })
            {
                _cutBeforeWalk = ViewCut.Slider.Value;
                ViewCut.Off();
            }
            return;
        }
        if (_cutBeforeWalk is double metres && View.InDungeon is var (inside, at) && inside)
        {
            if (_inside is { } site)
            {
                ViewCut.FromDungeon(site.FloorOf(site.Layout.LevelOf(at)));
            }
            ViewCut.Set(metres);
        }
        _cutBeforeWalk = null;
    }

    /// <summary>The dungeon inspected is read again after a change (an edit, an undo, the live game's).</summary>
    internal async Task FollowInside()
    {
        if (DungeonInfo.Site is not { } had || View.Scene is not { } scene)
        {
            return;
        }
        var now = await ReadSite(had.Entrance ?? had.Arrival);
        if (DungeonInfo.Site == null || View.Scene != scene)
        {
            return;
        }
        if (now != null)
        {
            DungeonInfo.Show(now);
        }
        else if (DungeonInfo.Card.IsVisible)
        {
            // Gone (undone, deleted) or not readable any more: said.
            DungeonInfo.Clear();
            ShowRight(ChosenRight());
        }
    }

    /// <summary>Another area is open: the last one's dungeon is left.</summary>
    private void LeaveInside()
    {
        EntranceCard.Hide();
        HideInside();
        _inside = null;
        _cutBeforeWalk = null;
        if (DungeonInfo.Card.IsVisible)
        {
            DungeonInfo.Clear();
            ShowRight(ChosenRight());
        }
        DungeonInfo.Clear();
    }

    /// <summary>
    /// From the map: opens the area around a dungeon's zone, then goes to the dungeon or inspects it, the view on its
    /// entrance.
    /// </summary>
    /// <param name="x">The area's middle, east.</param>
    /// <param name="z">Its middle, north.</param>
    /// <param name="size">How many zones wide it is.</param>
    /// <param name="entrance">The entrance's place.</param>
    /// <param name="inspect">Inspect it; false: go to it.</param>
    internal async Task LookInsideFromMap(int x, int z, int size, Vector3 entrance, bool inspect)
    {
        await EditArea(x, z, size);
        var (zx, zz) = TerrainEditor.Save.ChunkMath.SectorOf(entrance.X, entrance.Z);
        if (_pages.Content != _editorPage || View.Scene is not { } s || zx < s.X0 || zx >= s.X0 + s.ZonesX || zz < s.Z0 || zz >= s.Z0 + s.ZonesZ)
        {
            // Not opened (said), or another place asked for meanwhile.
            return;
        }
        ShowEntrance(entrance);
        await LookInside(entrance, inspect);
    }
}
