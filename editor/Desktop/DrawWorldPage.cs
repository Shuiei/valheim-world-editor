using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using TerrainEditor.App;

namespace TerrainEditor.Desktop;

/// <summary>
/// Draw a world (the start page's "A new world"): a master map drawn here with the legend's kinds only (each biome, the
/// rivers, lakes, sea and deep sea) and a start point, saved and opened as a PNG picture; and the world it makes, seen
/// from above as the editor's generator makes it (the drawing's land and biomes, the game's own shapes, rivers, lakes
/// and places on them).
/// </summary>
public sealed partial class DrawWorldPage : IDisposable
{
    /// <summary>The page.</summary>
    public Control View { get; }

    /// <summary>The Start button: back to the start page.</summary>
    public event Action? BackRequested;

    /// <summary>The map being drawn.</summary>
    internal MasterMapCanvas Canvas { get; } = new();

    /// <summary>The world the drawing makes, seen from above (the World view).</summary>
    internal SeedMap Preview { get; } = new();

    /// <summary>The maps as they were before each change, the latest last (Undo); and the changes undone (Redo).</summary>
    private readonly List<MasterMap> _undo = [], _redo = [];

    /// <summary>How many changes Undo keeps (a map is 4 MB).</summary>
    private const int UndoSteps = 30;

    /// <summary>The picture last opened or saved, or null.</summary>
    private string? _file;

    /// <summary>Whether the drawing changed since it was last opened, saved or made new.</summary>
    internal bool Unsaved { get; private set; }

    /// <summary>The drawing's stamp the World view shows, or null when it shows none.</summary>
    private string? _shownStamp;

    /// <summary>Cancels the world being made for the World view.</summary>
    private CancellationTokenSource? _making;

    /// <summary>Counts the drawings started (New, Open): a save that ends after another is started leaves it alone.</summary>
    private int _session;

    /// <summary>Whether a save is being written: another waits for it (one file, one write at a time).</summary>
    private bool _saving;

    /// <summary>Whether the page was left (Dispose): a file read that ends after it touches nothing.</summary>
    private bool _disposed;

    /// <summary>The map as it was when a stroke or a start move began, until it ends (Undo keeps it if it changed).</summary>
    private MasterMap? _before;

    /// <summary>The latest world made for the World view, for tests to wait on.</summary>
    internal Task Pending { get; private set; } = Task.CompletedTask;

    /// <summary>A stamp of all a drawing keeps: its land (<see cref="MasterMap.Stamp"/>) and its zones.</summary>
    private static string Drawing(MasterMap map) => map.Stamp() + "/" + map.ZonesStamp();

    /// <summary>Asks for a new zone's name, icon and colour, adds it and chooses it to paint.</summary>
    internal async Task NewZone()
    {
        if (TopLevel.GetTopLevel(Canvas) is not Window owner)
        {
            return;
        }
        if (Canvas.Map.Zones.Count >= DrawnWorlds.DrawnLand.MaxZones)
        {
            Note(Lang.T("drawWorld.zone.tooMany", DrawnWorlds.DrawnLand.MaxZones), warn: true);
            return;
        }
        int colour = MasterMap.ZoneColours[Canvas.Map.Zones.Count % MasterMap.ZoneColours.Count].Colour;
        var map = Canvas.Map;
        if (await Dialogs.AskZone(owner, null, colour) is not { Text: { } text } answer || _disposed || !ReferenceEquals(map, Canvas.Map))
        {
            return;
        }
        ChangeZones(m => m.Zones = [.. m.Zones, new MasterMap.Zone(text, answer.Icon, answer.Colour)]);
        ChooseZone(Canvas.Map.Zones.Count, MasterMapCanvas.Tool.ZoneBrush);
    }

    /// <summary>Asks for the chosen zone's name, icon and colour again, or takes it away.</summary>
    internal async Task EditZone()
    {
        int index = Canvas.Zoning - 1;
        var map = Canvas.Map;
        if (TopLevel.GetTopLevel(Canvas) is not Window owner || index < 0 || index >= map.Zones.Count)
        {
            return;
        }
        var zone = map.Zones[index];
        if (await Dialogs.AskZone(owner, zone, zone.Colour) is not { } answer || _disposed || !ReferenceEquals(map, Canvas.Map) || index >= Canvas.Map.Zones.Count)
        {
            return;
        }
        if (answer.Text is not { } text)
        {
            ChangeZones(m => m.RemoveZone(index));
            ChooseZone(Math.Min(index + 1, Canvas.Map.Zones.Count), Canvas.Using);
            return;
        }
        ChangeZones(m => m.Zones = [.. m.Zones.Select((z, i) => i == index ? new MasterMap.Zone(text, answer.Icon, answer.Colour) : z)]);
    }

    /// <summary>Changes the zones' list as one undoable step, and shows it.</summary>
    private void ChangeZones(Action<MasterMap> change)
    {
        var before = Canvas.Map.Copy();
        change(Canvas.Map);
        KeepForUndo(before);
        Unsaved = true;
        FitButtons();
        Canvas.ShowZones();
        ShowZoneList();
    }

    /// <summary>Builds the page, with a blank sea to draw on.</summary>
    /// <param name="roots">The world folders Create offers (tests); null for the game's own.</param>
    public DrawWorldPage(IReadOnlyList<string>? roots = null)
    {
        WireCreate(roots);
        Canvas.Changing += () => _before = Canvas.Map.Copy();
        Canvas.Changed += () =>
        {
            // A press that changed nothing (a cell painted its own kind, the start put where it was) keeps no step.
            if (_before is not { } before || Drawing(before) == Drawing(Canvas.Map))
            {
                _before = null;
                return;
            }
            _before = null;
            KeepForUndo(before);
            Unsaved = true;
            FitButtons();
            ShowCounts();
        };
        Canvas.Hovered += (x, z) => Readout.Text = $"{x:0}, {z:0}";
        Preview.Hovered += (x, z) => Readout.Text = $"{x:0}, {z:0}";
        View = BuildPage();
        ShowCounts();
        FitButtons();
    }

    /// <summary>Stops the world being made and frees the pictures.</summary>
    public void Dispose()
    {
        _disposed = true;
        _making?.Cancel();
        _dungeons?.Cancel();
        _checkWait?.Stop();
        Canvas.Dispose();
        Preview.Dispose();
    }

    /// <summary>Keeps the map as it is (or as it was, <paramref name="before"/>) for Undo; Redo is dropped.</summary>
    private void KeepForUndo(MasterMap? before = null)
    {
        _undo.Add(before ?? Canvas.Map.Copy());
        if (_undo.Count > UndoSteps)
        {
            _undo.RemoveAt(0);
        }
        _redo.Clear();
    }

    /// <summary>The drawing as it was before the last change.</summary>
    internal void Undo()
    {
        if (_undo.Count == 0)
        {
            return;
        }
        _redo.Add(Canvas.Map);
        Canvas.Show(_undo[^1]);
        _undo.RemoveAt(_undo.Count - 1);
        Unsaved = true;
        FitButtons();
        ShowCounts();
    }

    /// <summary>The change last undone, made again.</summary>
    internal void Redo()
    {
        if (_redo.Count == 0)
        {
            return;
        }
        _undo.Add(Canvas.Map);
        Canvas.Show(_redo[^1]);
        _redo.RemoveAt(_redo.Count - 1);
        Unsaved = true;
        FitButtons();
        ShowCounts();
    }

    /// <summary>Starts again on a blank sea (Undo brings the drawing back).</summary>
    private void NewMap()
    {
        KeepForUndo();
        Canvas.Show(new MasterMap());
        _session++;
        _file = null;
        Unsaved = false;
        Note(null);
        FitButtons();
        ShowCounts();
    }

    /// <summary>Opens a PNG picture as the drawing (Undo brings the one before back); says what the reading noticed.</summary>
    private async Task OpenPicture()
    {
        if (TopLevel.GetTopLevel(View)?.StorageProvider is not { } storage)
        {
            return;
        }
        string? path = await Pickers.File(storage, Lang.T("masterMap.title.open"), PngType);
        if (path == null)
        {
            return;
        }
        await OpenPicture(path);
    }

    /// <summary>Opens a PNG picture as the drawing, from a path (tests, the Open button).</summary>
    /// <returns>Whether it is the drawing now (false: the page says why, or was left meanwhile).</returns>
    internal async Task<bool> OpenPicture(string path)
    {
        MasterMap.Reading read;
        try
        {
            byte[] bytes = await File.ReadAllBytesAsync(path);
            read = await Task.Run(() => MasterMap.Read(bytes));
            // The heights saved beside it, when there are some.
            string heights = HeightsPath(path);
            if (File.Exists(heights))
            {
                byte[] kept = await File.ReadAllBytesAsync(heights);
                read.Map.Heights = await Task.Run(() => MasterMap.ReadHeights(kept));
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            Log.Caught(ex, "opening a master map");
            if (!_disposed)
            {
                Note(Lang.T("masterMap.error.open", Path.GetFileName(path), ex.Message), warn: true);
            }
            return false;
        }
        if (_disposed)
        {
            return false;
        }
        KeepForUndo();
        Canvas.Show(read.Map);
        Canvas.Fit();
        _session++;
        _file = path;
        Unsaved = false;
        RefreshWorld();
        var notes = new List<string> { Lang.T("masterMap.msg.opened", Path.GetFileName(path)) };
        if (read.Unknown > 0 && read.FirstUnknown is { } first)
        {
            notes.Add(Lang.T("masterMap.msg.unknownColours", read.Unknown, first.Column, first.Row));
        }
        Note(string.Join(" ", notes), warn: notes.Count > 1);
        FitButtons();
        ShowCounts();
        return true;
    }

    /// <summary>Saves the drawing as a PNG picture, where the player chooses.</summary>
    private async Task SavePicture()
    {
        if (TopLevel.GetTopLevel(View)?.StorageProvider is not { } storage)
        {
            return;
        }
        var file = await storage.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = Lang.T("masterMap.title.save"),
            SuggestedFileName = _file != null ? Path.GetFileName(_file) : "master-map.png",
            DefaultExtension = "png",
            FileTypeChoices = [PngType],
        });
        if (file?.Path is not { IsFile: true } uri)
        {
            return;
        }
        await SavePicture(uri.LocalPath);
    }

    /// <summary>Saves the drawing as a PNG picture at a path (tests, the Save button).</summary>
    internal async Task SavePicture(string path)
    {
        if (_saving)
        {
            Note(Lang.T("masterMap.msg.saving"), warn: true);
            return;
        }
        var map = Canvas.Map.Copy();
        string saved = Drawing(map);
        int session = _session;
        _saving = true;
        try
        {
            // Saved as a pair: a drawing without heights removes the old ones, which would not match its colours.
            await Task.Run(() => SafeFile.WritePair(path, map.ToPng(), HeightsPath(path), map.Heights != null ? map.HeightsPng() : null));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Caught(ex, "saving a master map");
            Note(Lang.T("masterMap.error.save", Path.GetFileName(path), ex.Message), warn: true);
            return;
        }
        finally
        {
            _saving = false;
        }
        if (_disposed || session != _session)
        {
            // Another drawing was started meanwhile: this save is of the one before, and says nothing of it.
            return;
        }
        _file = path;
        // A change made while the file was written is not in it.
        Unsaved = Drawing(Canvas.Map) != saved;
        Note(Lang.T("masterMap.msg.saved", Path.GetFileName(path)));
    }

    /// <summary>Where a master map's heights are saved beside it: its name with "-heights" before ".png".</summary>
    internal static string HeightsPath(string path) =>
        Path.Combine(Path.GetDirectoryName(path) ?? "", Path.GetFileNameWithoutExtension(path) + "-heights.png");

    /// <summary>
    /// Opens a heightmap as a new drawing (Undo brings the one before back): its heights kept, each cell the kind the
    /// game would give it at that height, for the seed in the seed box.
    /// </summary>
    private async Task OpenHeightmap()
    {
        if (TopLevel.GetTopLevel(View)?.StorageProvider is not { } storage)
        {
            return;
        }
        string? path = await Pickers.File(storage, Lang.T("masterMap.title.heightmap"), PngType);
        if (path != null)
        {
            await OpenHeightmap(path);
        }
    }

    /// <summary>Opens a heightmap as a new drawing, from a path (tests, the button).</summary>
    internal async Task OpenHeightmap(string path)
    {
        float sea = (float)(SeaLevel.Value ?? 10m) / 100f;
        string seed = SeedName;
        MasterMap map;
        Loading.IsVisible = true;
        try
        {
            byte[] bytes = await File.ReadAllBytesAsync(path);
            map = await Task.Run(() => MasterMap.FromHeightmap(bytes, sea, seed));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            Log.Caught(ex, "opening a heightmap");
            if (!_disposed)
            {
                Note(Lang.T("masterMap.error.open", Path.GetFileName(path), ex.Message), warn: true);
            }
            return;
        }
        finally
        {
            Loading.IsVisible = false;
        }
        if (_disposed)
        {
            return;
        }
        KeepForUndo();
        Canvas.Show(map);
        Canvas.Fit();
        _session++;
        _file = null;
        Unsaved = true;
        RefreshWorld();
        Note(Lang.T("masterMap.msg.heightmap", Path.GetFileName(path)));
        FitButtons();
        ShowCounts();
    }

    /// <summary>The kind of file a master map is saved as.</summary>
    private static readonly FilePickerFileType PngType = new(Lang.T("masterMap.fileType")) { Patterns = ["*.png"], MimeTypes = ["image/png"] };

    /// <summary>
    /// Shows the World view: the world the drawing makes, made again when the drawing changed since (a couple of
    /// seconds), with the start, the bosses' altars and the traders' spots marked.
    /// </summary>
    internal void ShowWorld()
    {
        Canvas.IsVisible = false;
        Preview.IsVisible = true;
        ToolsCard.IsEnabled = false;
        PictureButtons.IsEnabled = false;
        var map = Canvas.Map.Copy();
        string stamp = map.Stamp() + "/" + SeedName;
        _making?.Cancel();
        if (stamp == _shownStamp)
        {
            // The world shown is this drawing's: one still being made for another drawing is not wanted.
            Loading.IsVisible = false;
            return;
        }
        var cancel = _making = new CancellationTokenSource();
        Loading.IsVisible = true;
        string seed = SeedName;
        // The game's own location rules first (read once, the first time in a few seconds): without them the World
        // view would lay out no places, whenever the New world page has not read them yet.
        var gameRules = GameLocations.UseGameRules(GameLook.Bundles);
        Pending = Task.Run(async () =>
        {
            await gameRules.ConfigureAwait(false);
            // Over the rules the installed mods give a new world (Expand World: its world size, its locations), as the game
            // with them makes it.
            var mods = WorldGenerators.ForDrawnWorld(AppSettings.Load());
            _modRules = mods;
            var rules = MasterMapWorlds.Rules(map, mods);
            return SeedPreview.Make(seed, 512, parallel: true, landmarks: ValheimGen.SeedLocations.Available, rules: rules, cancel: cancel.Token);
        }, cancel.Token).ContinueWith(t =>
        {
            Dispatcher.UIThread.Post(() =>
            {
                if (cancel.IsCancellationRequested)
                {
                    return;
                }
                Loading.IsVisible = false;
                if (t.IsFaulted)
                {
                    var ex = t.Exception!.GetBaseException();
                    Log.Caught(ex, "making a drawn world's preview");
                    Note(Lang.T("masterMap.error.preview", ex.Message), warn: true);
                    return;
                }
                if (Canvas.Map.Stamp() + "/" + SeedName != stamp)
                {
                    // The drawing changed while its world was made: this one is out of date, and checks nothing.
                    return;
                }
                var p = t.Result;
                _shownStamp = stamp;
                Preview.Show(p);
                Preview.Dots = Landmarks(p);
                ShowWorldFacts(p);
                CheckWorld(p);
            });
        }, TaskScheduler.Default);
    }

    /// <summary>The rules the installed mods gave the World view last made (the game's own when none change it).</summary>
    private ValheimGen.WorldRules _modRules = ValheimGen.WorldRules.Vanilla;

    /// <summary>The World view made again when it shows (the drawing was replaced under it, a file opened late).</summary>
    private void RefreshWorld()
    {
        if (Preview.IsVisible)
        {
            ShowWorld();
        }
    }

    /// <summary>Back to the drawing.</summary>
    internal void ShowDrawing()
    {
        Preview.IsVisible = false;
        Canvas.IsVisible = true;
        ToolsCard.IsEnabled = true;
        PictureButtons.IsEnabled = true;
    }

    /// <summary>The seed the world's small things come from (the seed box's, or a fixed one when it is empty).</summary>
    private string SeedName => SeedBox.Text?.Trim() is { Length: > 0 and <= 10 } s ? s : "Drawn";

    /// <summary>The marks of the preview's places: the start red, the bosses' altars purple, the traders yellow.</summary>
    private static List<(float X, float Z, IBrush Fill)> Landmarks(SeedPreview.Preview p)
    {
        var marks = new List<(float, float, IBrush)>();
        foreach (var m in p.Landmarks ?? [])
        {
            marks.Add((m.X, m.Z, m.Kind switch { "start" => StartMark, "boss" => BossMark, _ => TraderMark }));
        }
        return marks;
    }

    private static readonly IBrush StartMark = new SolidColorBrush(Color.FromRgb(230, 60, 60));
    private static readonly IBrush BossMark = new SolidColorBrush(Color.FromRgb(170, 90, 230));
    private static readonly IBrush TraderMark = new SolidColorBrush(Color.FromRgb(240, 200, 60));

    /// <summary>Undo, Redo and Save lit when they can do something.</summary>
    private void FitButtons()
    {
        UndoButton.IsEnabled = _undo.Count > 0;
        RedoButton.IsEnabled = _redo.Count > 0;
    }

    /// <summary>The line under the tools (null: none); in the warning colour when it warns.</summary>
    private void Note(string? text, bool warn = false)
    {
        NoteText.Text = text ?? "";
        NoteText.IsVisible = text != null;
        NoteText.Foreground = warn ? Ui.Warn : Ui.Muted;
    }
}
