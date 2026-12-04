using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using TerrainEditor.App;

namespace TerrainEditor.Desktop;

/// <summary>
/// The checks beside the drawing: what the drawing alone tells (MasterMapChecks.OfMap), worked out again a moment
/// after each change; and what the world made of it tells (MasterMapChecks.OfWorld), once the World view has laid out
/// its places and then its dungeons.
/// </summary>
public sealed partial class DrawWorldPage
{
    /// <summary>The checks' lines, under their heading in the World card.</summary>
    internal StackPanel Checks { get; } = new() { Spacing = 4 };

    /// <summary>The drawing's checks and the world's, as last worked out (null: not yet, or out of date).</summary>
    private List<Said>? _mapChecks, _worldChecks;

    /// <summary>Works the drawing's checks out again 400 ms after the last change.</summary>
    private DispatcherTimer? _checkWait;

    /// <summary>Cancels the dungeons being laid out for the world's checks.</summary>
    private CancellationTokenSource? _dungeons;

    /// <summary>Counts the drawing's changes: a check of an older drawing that ends late is not shown.</summary>
    private int _drawingCount;

    /// <summary>Where the world's checks are: not run for this drawing, running, done, or failed.</summary>
    private enum WorldCheck
    {
        NotRun,
        Running,
        Done,
        Failed,
    }

    /// <summary>Where the world's checks are for the drawing (NotRun until the World view makes its world).</summary>
    private WorldCheck _world;

    /// <summary>The latest checks worked out, for tests to wait on.</summary>
    internal Task CheckPending { get; private set; } = Task.CompletedTask;

    /// <summary>The drawing changed: its checks worked out again soon, the world's dropped until the World view is made again.</summary>
    private void ScheduleChecks()
    {
        // The World view's world is out of date with its checks: it is made again, with them, when next shown.
        _worldChecks = null;
        _shownStamp = null;
        _world = WorldCheck.NotRun;
        _dungeons?.Cancel();
        _drawingCount++;
        if (_checkWait == null)
        {
            _checkWait = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
            _checkWait.Tick += (_, _) =>
            {
                _checkWait.Stop();
                var map = Canvas.Map.Copy();
                int drawing = _drawingCount;
                CheckPending = Task.Run(() => (Said: MasterMapChecks.OfMap(map), High: MasterMapChecks.HighGround(map))).ContinueWith(t => Dispatcher.UIThread.Post(() =>
                {
                    if (t.IsFaulted)
                    {
                        Log.Caught(t.Exception!.GetBaseException(), "checking a master map");
                        return;
                    }
                    // The page left (its canvas disposed) or the drawing changed since: nothing to show.
                    if (_disposed || drawing != _drawingCount)
                    {
                        return;
                    }
                    _mapChecks = t.Result.Said;
                    Canvas.ShowHigh(t.Result.High);
                    ShowChecks();
                }), TaskScheduler.Default);
            };
        }
        _checkWait.Stop();
        _checkWait.Start();
    }

    /// <summary>
    /// The world's checks, once its preview is made: its dungeons and Fuling villages laid out on from its places (a few
    /// seconds), then what the game cannot lay out, or lays out few of.
    /// </summary>
    private void CheckWorld(SeedPreview.Preview p)
    {
        _dungeons?.Cancel();
        _worldChecks = null;
        if (p.Layout is not { } layout || !ValheimGen.SeedLocations.Available)
        {
            // No places laid out (the game's files not read): the world's checks cannot run.
            _world = WorldCheck.NotRun;
            ShowChecks();
            return;
        }
        var cancel = _dungeons = new CancellationTokenSource();
        var map = Canvas.Map.Copy();
        var (stretch, radius) = (_modRules.Stretch, _modRules.Radius);
        var marked = map.Marked.Keys.Select(m => MasterMap.Markers[(int)m].Prefab);
        var prefabs = SeedPreview.Dungeons.SelectMany(d => d.Prefabs).Append(MasterMapChecks.FulingVillage).Concat(marked).ToHashSet();
        _world = WorldCheck.Running;
        ShowChecks();
        CheckPending = Task.Run(() =>
        {
            var placed = layout.PlaceKinds(prefabs, cancel.Token);
            var counts = placed.GroupBy(x => x.Rule.Prefab).Select(g => (g.Key, g.Count())).ToList();
            // Checked against the rules the layout used: the world's own (Expand World's) when it has them.
            var where = placed.Select(x => (x.Rule.Prefab, x.X, x.Z)).ToList();
            return MasterMapChecks.OfMarkers(map, where, stretch, radius).Concat(MasterMapChecks.OfWorld(counts, layout.Rules)).ToList();
        }, cancel.Token).ContinueWith(t => Dispatcher.UIThread.Post(() =>
        {
            if (cancel.IsCancellationRequested)
            {
                return;
            }
            if (t.IsFaulted)
            {
                Log.Caught(t.Exception!.GetBaseException(), "laying out a drawn world's dungeons");
                _world = WorldCheck.Failed;
                ShowChecks();
                return;
            }
            _world = WorldCheck.Done;
            _worldChecks = t.Result;
            ShowChecks();
        }), TaskScheduler.Default);
    }

    /// <summary>
    /// The checks' lines: each warning, then where the world's checks are; that nothing is missing only once they are
    /// done and found nothing either.
    /// </summary>
    private void ShowChecks()
    {
        Checks.Children.Clear();
        var all = (_mapChecks ?? []).Concat(_worldChecks ?? []).ToList();
        foreach (var s in all)
        {
            Checks.Children.Add(new TextBlock { Text = "• " + s.Shown, FontSize = 12, Foreground = Ui.Warn, TextWrapping = TextWrapping.Wrap });
        }
        string? state = _world switch
        {
            WorldCheck.Running => "drawWorld.msg.checkingDungeons",
            WorldCheck.NotRun => "drawWorld.msg.worldNotChecked",
            WorldCheck.Failed => "drawWorld.msg.worldCheckFailed",
            _ => null,
        };
        if (state != null)
        {
            Checks.Children.Add(Ui.Hint(Lang.T(state)));
            return;
        }
        if (all.Count == 0)
        {
            Checks.Children.Add(new TextBlock { Text = Lang.T("drawWorld.msg.checksOk"), FontSize = 12, Foreground = Ui.Ok, TextWrapping = TextWrapping.Wrap });
        }
    }
}
