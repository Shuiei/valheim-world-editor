
namespace TerrainEditor.Desktop;

/// <summary>
/// --driver: the editor driven by another program (the visual tests), one command per line on its
/// input, one answer per line on its output ("@@ ok &lt;json&gt;" or "@@ error &lt;message&gt;"), so a single
/// editor serves many tests. Commands:
/// </summary>
/// <remarks>
/// <code>
///    gamedata &lt;folder&gt;              the game's data from the tests' copies (editor/tests/fixtures): where
///                                   there is no Valheim (CI), so that worlds open
///    world &lt;folder&gt;                 open a world (its map)
///    area &lt;zx&gt; &lt;zz&gt; &lt;size&gt;          open an area in the 3D editor
///    map                            back to the map
///    stroke &lt;tool&gt; &lt;x&gt; &lt;z&gt; &lt;steps&gt;  a brush stroke at world x, z (tool: raise, lower, smooth...)
///    picture &lt;file.png&gt;             a picture of the view shown (3D or map), once it is drawn
///    shot &lt;file.png&gt;                a picture of the whole window, panels and view (documentation)
///    look &lt;game|seethrough&gt; &lt;on|off&gt;, look res &lt;sharp|balanced|fast&gt;, look hour &lt;0..24&gt;
///                                   the View panel's Look switches
///    camera &lt;x&gt; &lt;z&gt; &lt;yaw°&gt; &lt;pitch°&gt; &lt;distance&gt; [y]  the 3D view's camera on world x, z (at height y:
///                                               inside a dungeon)
///    camera reset                   the camera's mode, turn, tilt and distance as the editor starts with them
///    click &lt;text&gt;                   the visible button, switch or box labelled so, or whose words
///                                   begin so (windows and dialogs); a piece's tile in the Build dock by its
///                                   prefab name too; a fold by its header, opened or closed
///    choose &lt;text&gt;                  the entry so named in whichever visible list (drop-down or list box) has it
///    type &lt;hint&gt;|&lt;text&gt;             the visible text box whose placeholder contains hint gets text
///    set &lt;label&gt;|&lt;value&gt;            the slider, text box(es: a,b) or list beside the label so worded
///    where &lt;label&gt;                  {"x", "y"}: the middle, in the window, of the slider, box or list beside the label
///    clipped                        the one-line texts shown that are wider than their room (a translation too long)
///    panel &lt;view|history|bookmarks|help|none&gt;
///                                   the right-hand panel shown
///    message [text]                 the status bar's message (none: cleared)
///    note close                     the note on the locations near the area closed (as its × does)
///    wait &lt;ms&gt;                      a pause (a brush stroke works frame by frame while held)
///    bench &lt;seconds&gt;                the 3D camera turns on its own; the frame rates come back
///    mouse &lt;down|move|up&gt; &lt;x&gt; &lt;z&gt; [left|right|middle] [shift|ctrl|alt ...]
///                                   the mouse at world x, z over the 3D view (real pointer events)
///    wheel &lt;x&gt; &lt;z&gt; &lt;steps&gt;          the wheel there (positive: zoom in)
///    key &lt;name&gt; [shift|ctrl|alt ...] [ms] a key pressed in the window (Avalonia key names: E, Escape, Enter, D1...),
///                                   held for so many ms (walking)
///    mapview &lt;x&gt; &lt;z&gt; &lt;m per pixel&gt;  the map looking there
///    mappick &lt;zone x&gt; &lt;zone z&gt;      the map's zone picked (as a click on it)
///    maphover &lt;x&gt; &lt;z&gt;               the mouse over a world point of the map: {"cursor": the line it shows}
///    search &lt;text&gt;                  the map's search (objects by kind)
///    hit &lt;n&gt;                        the search's result n (from 0) picked, as a click in its list
///    zones                          the map's zone filter: show the matching zones
///    workshop [file.blueprint]      the Workshop opened (on that blueprint); how long it took
///    export &lt;cm&gt; [rooms] &lt;file.glb|.3mf|.stl&gt; the Workshop's building written as a 3D model (printed, its longest
///                                   side so many cm; rooms: its rooms kept empty)
///    export &lt;file&gt;                  where the Export dialog writes next, in place of asking
///    docs &lt;page[#anchor]&gt;            the Help window on that place of the documentation ("map.md#controls")
///    docs search &lt;words&gt;            the Help window's search: {"hits": what it found}
///    docs shot &lt;file.png&gt;            a picture of the Help window
///    docs close                     the Help window closed
///    helpfiles &lt;release&gt; &lt;lang&gt; [ms] the translated Help as a release offers it: its files from the folder
///                                   release in place of GitHub (each piece ms late), kept in the folder lang in place
///                                   of the one next to the program; the start page is made anew, with its offer
///    newversion &lt;version&gt; [folder]   the start page made anew, as if GitHub said that version of the editor is the latest;
///                                   Update now takes its package from the folder
///    update &lt;folder&gt;                this version's package, from the folder, put in place of this editor's own files
///    drawing &lt;file.png&gt;             the Draw a world page with that master map opened as its drawing
///    state                          what is shown, the objects, what is pending, frames drawn
///    quit
/// </code>
/// Also spirv (SPIRV-Cross loads), mouse3 (a point in the air), inspect &lt;prefab&gt; and check &lt;label&gt;|on|off.
/// </remarks>
public static partial class Driver
{
    /// <summary>
    /// How long a picture may wait for the view to be ready: the world map's first build on a slow computer (CI's
    /// two cores) takes more than a minute. VWE_PICTURE_WAIT (seconds) gives longer: the tests under coverage, which
    /// measures this app too.
    /// </summary>
    private static readonly TimeSpan PictureWait = TimeSpan.FromSeconds(
        int.TryParse(Environment.GetEnvironmentVariable("VWE_PICTURE_WAIT"), out int s) && s > 0 ? s : 180);

    /// <summary>The View panel's 3D resolution choices, in their list's order.</summary>
    private static readonly string[] Resolutions = ["sharp", "balanced", "fast"];

    /// <summary>The handler of one command: the window and the command's words and arguments.</summary>
    private delegate Task<string> Handler(Call call);

    /// <summary>
    /// One command as given: the window, the command's words (the first is the command) and its arguments.
    /// </summary>
    internal sealed record Call(MainWindow W, string[] A, string[] Args)
    {
        /// <summary>The argument at this position as a number (invariant culture).</summary>
        public float F(int i) => float.Parse(Args[i], System.Globalization.CultureInfo.InvariantCulture);
    }

    /// <summary>Each command's handler, by its name (the table's order follows the class summary).</summary>
    private static readonly Dictionary<string, Handler> Commands = new()
    {
        ["spirv"] = CmdSpirv,
        ["gamedata"] = CmdGamedata,
        ["world"] = CmdWorld,
        ["area"] = CmdArea,
        ["map"] = CmdMap,
        ["stroke"] = CmdStroke,
        ["mouse"] = CmdMouse,
        ["mouse3"] = CmdMouse3,
        ["wheel"] = CmdWheel,
        ["key"] = CmdKey,
        ["mapview"] = CmdMapview,
        ["mappick"] = CmdMappick,
        ["maphover"] = CmdMaphover,
        ["search"] = CmdSearch,
        ["hit"] = CmdHit,
        ["zones"] = CmdZones,
        ["picture"] = CmdPicture,
        ["shot"] = CmdShot,
        ["look"] = CmdLook,
        ["type"] = CmdType,
        ["set"] = CmdSet,
        ["where"] = CmdWhere,
        ["clipped"] = CmdClipped,
        ["panel"] = CmdPanel,
        ["message"] = CmdMessage,
        ["note"] = CmdNote,
        ["wait"] = CmdWait,
        ["inspect"] = CmdInspect,
        ["camera"] = CmdCamera,
        ["click"] = CmdClick,
        ["check"] = CmdCheck,
        ["choose"] = CmdChoose,
        ["bench"] = CmdBench,
        ["workshop"] = CmdWorkshop,
        ["bounds"] = CmdBounds,
        ["export"] = CmdExport,
        ["docs"] = CmdDocs,
        ["helpfiles"] = CmdHelpFiles,
        ["newversion"] = CmdNewVersion,
        ["update"] = CmdUpdate,
        ["drawing"] = CmdDrawing,
        ["state"] = CmdState,
        ["quit"] = CmdState,
    };

    /// <summary>Runs one command; its answer's JSON (usually <see cref="State"/>). Throws for an unknown or failed command.</summary>
    internal static async Task<string> Run(MainWindow w, string cmd)
    {
        string[] a = cmd.Split(' ', 2);
        string[] args = a.Length > 1 ? a[1].Split(' ') : [];
        if (!Commands.TryGetValue(a[0], out var handler))
        {
            throw new InvalidOperationException("unknown command " + a[0]);
        }
        return await handler(new Call(w, a, args));
    }

    /// <summary>A command's argument split at its first '|' (type, set, check).</summary>
    /// <param name="a">The command and its argument.</param>
    /// <param name="usage">How the command is written, for the message.</param>
    /// <exception cref="InvalidOperationException">There is no argument or it has no '|'.</exception>
    internal static (string Before, string After) Bar(string[] a, string usage)
    {
        int bar = a.Length > 1 ? a[1].IndexOf('|') : -1;
        return bar >= 0 ? (a[1][..bar], a[1][(bar + 1)..]) : throw new InvalidOperationException("usage: " + usage);
    }
}
