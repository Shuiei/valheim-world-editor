namespace TerrainEditor.Desktop;

/// <summary>
/// Where the documentation speaks of each part of the app: what F1 and the panels' help buttons (Ui.HelpButton) open
/// in the Help window. HelpTopicsTests checks that each one leads to a page and heading the app carries.
/// </summary>
public static class HelpTopics
{
    /// <summary>The start page: the help's first page, where getting started begins.</summary>
    public static HelpTarget StartPage { get; } = HelpTarget.Home;

    /// <summary>The start page's form for a rented server, reached by its files only.</summary>
    public static HelpTarget RentedServer { get; } = new("guides/edit-a-rented-server.md", "a-rented-game-server");

    /// <summary>The world map.</summary>
    public static HelpTarget Map { get; } = new("map.md");

    /// <summary>The World page: the world's bosses, modifiers and day.</summary>
    public static HelpTarget WorldSettings { get; } = new("world-settings.md");

    /// <summary>The map's changes to every search result ticked.</summary>
    public static HelpTarget BulkEdits { get; } = new("map.md", "change-many-results-at-once");

    /// <summary>The map's object density.</summary>
    public static HelpTarget Density { get; } = new("map.md", "object-density");

    /// <summary>The world map's Generate: zones the game has not made yet.</summary>
    public static HelpTarget Generate { get; } = new("map.md", "generate-zones");

    /// <summary>The Bookmarks panel, and the map's list of them.</summary>
    public static HelpTarget Bookmarks { get; } = new("map.md", "bookmarks");

    /// <summary>A new world: a seed's world before it exists.</summary>
    public static HelpTarget NewWorld { get; } = new("new-world.md");

    /// <summary>Draw a world: a master map painted, and the world it makes.</summary>
    public static HelpTarget DrawWorld { get; } = new("draw-world.md");

    /// <summary>The 3D editor's window: the top bar, the rail, the camera.</summary>
    public static HelpTarget Editor { get; } = new("editor-basics.md");

    /// <summary>The History panel.</summary>
    public static HelpTarget History { get; } = new("editor-basics.md", "history");

    /// <summary>The View panel.</summary>
    public static HelpTarget ViewPanel { get; } = new("editor-basics.md", "view-panel");

    /// <summary>The help card (the mouse and the keys).</summary>
    public static HelpTarget Controls { get; } = new("help/shortcuts.md");

    /// <summary>The Inspector: an object's data.</summary>
    public static HelpTarget Inspector { get; } = new("select.md", "inspector");

    /// <summary>The Inspector on several objects.</summary>
    public static HelpTarget InspectorMany { get; } = new("select.md", "several-objects-at-once");

    /// <summary>The Mask card.</summary>
    public static HelpTarget Mask { get; } = new("masks.md");

    /// <summary>No limit, the switch under the Mask: ground past the game's 8 m.</summary>
    public static HelpTarget NoLimit { get; } = new("concepts/ground-limits.md", "no-limit");

    /// <summary>The Workshop and its plot.</summary>
    public static HelpTarget Workshop { get; } = new("workshop.md");

    /// <summary>The Workshop's Export 3D model.</summary>
    public static HelpTarget Export { get; } = new("workshop.md", "export-a-3d-model");

    /// <summary>The Build tool: its dock and the building bar.</summary>
    public static HelpTarget Build { get; } = new("build.md");

    /// <summary>The building bar (Build, Select and Paste).</summary>
    public static HelpTarget BuildingBar { get; } = new("build.md", "the-building-bar");

    /// <summary>The Blueprints panel (pasting a blueprint into a world).</summary>
    public static HelpTarget Blueprints { get; } = new("workshop.md", "blueprints-panel");

    /// <summary>Live mode: Apply live, Auto, Reload.</summary>
    public static HelpTarget Live { get; } = new("live-mode.md");

    /// <summary>Settings.</summary>
    public static HelpTarget Settings { get; } = new("editor-basics.md", "settings");

    /// <summary>Work kept against a crash, offered when its world is opened again.</summary>
    public static HelpTarget Recovery { get; } = new("concepts/saving-and-history.md", "after-a-crash");

    /// <summary>The copies made before a world's first save (Settings, World backups).</summary>
    public static HelpTarget Backups { get; } = new("concepts/saving-and-history.md", "backups");

    /// <summary>A dungeon inspected from its entrance: its layout and what is inside.</summary>
    public static HelpTarget LookInside { get; } = new("dungeons.md", "look-inside-a-dungeon");

    /// <summary>A tool's page (a brush's part of the sculpt and paint page).</summary>
    /// <param name="mode">The tool.</param>
    /// <param name="brush">The brush, for <c>ToolMode.Brush</c>.</param>
    public static HelpTarget Tool(ToolMode mode, BrushTool? brush = null) => mode switch
    {
        ToolMode.Brush when brush is { } b && ToolPanel.IsPaint(b) => new("terrain.md", "paint-brush"),
        ToolMode.Brush => new("terrain.md", "sculpt-brushes"),
        ToolMode.Select => new("select.md"),
        ToolMode.Measure => new("measure.md"),
        ToolMode.Landform => new("landform.md"),
        ToolMode.Path => new("path.md"),
        ToolMode.Area => new("area.md"),
        ToolMode.Paste => new("area.md", "copy-and-paste"),
        ToolMode.Place => new("place.md"),
        ToolMode.Script => new("scripting.md"),
        ToolMode.Blueprints => Blueprints,
        ToolMode.Dungeon => new("dungeons.md"),
        ToolMode.Mod => new("editor-basics.md", "the-tool-rail"),
        _ => new("editor-basics.md", "camera"),
    };

    /// <summary>Every place above, each tool's included (HelpTopicsTests).</summary>
    public static IEnumerable<HelpTarget> All =>
        [StartPage, RentedServer, Map, BulkEdits, Density, Generate, Bookmarks, WorldSettings, NewWorld, DrawWorld, Editor, History, ViewPanel, Controls, Inspector, InspectorMany, Mask, NoLimit, Workshop, Export, Build, BuildingBar, Blueprints, Live, Settings, Recovery, Backups, LookInside,
            .. Enum.GetValues<ToolMode>().Select(m => Tool(m)), .. Enum.GetValues<BrushTool>().Select(b => Tool(ToolMode.Brush, b))];
}
