using System.Numerics;
using System.Reflection;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using TerrainEditor.App;
using TerrainEditor.Save;
using Xunit;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// The window's tools and bars at their edges: the Landform tool's click for each kind, its pictures loaded and
/// forgotten; a script stopped, failing or Claude's refused; the keys that belong to one tool only; the right-hand
/// panels' buttons; the top bar short of room; and what does nothing without an area or a dungeon.
/// </summary>
[Collection("World files")]
public sealed class MainWindowToolEdgesTests
{
    /// <summary>A shown window editing a flat 2 × 2 zone area (ground at 30 m) with these objects.</summary>
    private static (MainWindow W, EditSession S) Open(params WorldScene.Thing[] things) => TestWindows.EditingFlat(things);

    /// <summary>A shown window with nothing open.</summary>
    private static MainWindow Empty()
    {
        var w = new MainWindow(load: false) { Width = 1600, Height = 1000 };
        w.Show();
        return w;
    }

    /// <summary>Presses a button.</summary>
    private static void Click(Button b) => b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

    /// <summary>Clicks the ground with the Landform tool at grid point 64, 64 of the area.</summary>
    private static void ClickLandform(MainWindow w) => PrivateInvoke.Call<object?>(typeof(MainWindow), "OnLandformClicked", w, 64f, 64f);

    /// <summary>Presses a key (with these modifiers) on the window; whether the window marked it handled.</summary>
    private static bool Handled(MainWindow w, Key key, KeyModifiers mods = KeyModifiers.None)
    {
        var e = new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = key, KeyModifiers = mods, Source = w };
        w.RaiseEvent(e);
        Dispatcher.UIThread.RunJobs();
        return e.Handled;
    }

    [AvaloniaFact]
    public void TheLandformToolsClickPutsTheKindChosen()
    {
        var (w, s) = Open();
        var panel = w.LandformPanel;
        panel.KindBox.SelectedIndex = (int)LandformKind.Mountain;
        panel.Mountain.RadiusSlider.Value = 30;
        panel.Mountain.GrowBox.IsChecked = false;
        ClickLandform(w);
        Assert.StartsWith("Placed a ", w.StatusMessage);
        Assert.Single(s.UndoList);

        // Higher than the game lets the ground go: said so.
        Assert.True(s.Undo());
        panel.KindBox.SelectedIndex = (int)LandformKind.Picture;
        panel.Picture.HeightBox.Value = 12;
        ClickLandform(w);
        Assert.Equal(Lang.T("landform.msg.pictureLimit"), w.StatusMessage);
        Assert.Single(s.UndoList);

        // No number anywhere in the circle: nothing to put, and why.
        panel.KindBox.SelectedIndex = (int)LandformKind.Formula;
        panel.Formula.FormulaBox.Text = "0 / 0";
        ClickLandform(w);
        Assert.StartsWith(Lang.T("shape.msg.nothing"), w.StatusMessage);
        Assert.NotEqual(Lang.T("shape.msg.nothing"), w.StatusMessage);
        Assert.Single(s.UndoList);
    }

    [AvaloniaFact]
    public void AMountainKindTheEditorDoesNotKnowIsAnError()
    {
        foreach (object[] call in new object[][] { ["MountainTooBig", (MountainKind)99, 120f], ["MountainPlaced", (MountainKind)99, 25f, Said.Empty] })
        {
            var thrown = Assert.Throws<TargetInvocationException>(() => PrivateInvoke.Call<Said>(typeof(MainWindow), (string)call[0], null, call[1..]));
            Assert.Equal("kind", Assert.IsType<ArgumentOutOfRangeException>(thrown.InnerException).ParamName);
        }
    }

    [AvaloniaFact]
    public void APictureLoadedForTheLandformToolIsItsChoiceOnly()
    {
        using var kept = new KeptStamps();
        var (w, _) = Open();
        var picture = w.LandformPanel.Picture;
        Directory.CreateDirectory(kept.Dir);
        string file = Path.Combine(kept.Dir, "Hill.png");
        using (var bmp = new SkiaSharp.SKBitmap(4, 4))
        {
            bmp.Erase(SkiaSharp.SKColors.White);
            bmp.SetPixel(0, 0, SkiaSharp.SKColors.Black);
            using var png = SkiaSharp.SKImage.FromBitmap(bmp).Encode(SkiaSharp.SKEncodedImageFormat.Png, 100);
            File.WriteAllBytes(file, png.ToArray());
        }
        int shape = w.Tools.ShapeBox.SelectedIndex;
        w.LoadStamp(file, forLandform: true);
        Assert.Equal("Hill", picture.Stamp?.Label);
        Assert.Equal(shape, w.Tools.ShapeBox.SelectedIndex);

        // No picture, and none there: said, the choice stays.
        string text = Path.Combine(kept.Dir, "notes.png");
        File.WriteAllText(text, "not a picture");
        foreach (string bad in new[] { text, Path.Combine(kept.Dir, "gone.png") })
        {
            w.StatusMessage = "";
            w.LoadStamp(bad, forLandform: true);
            Assert.Equal(Lang.T("brush.msg.unreadable"), w.StatusMessage);
            Assert.Equal("Hill", picture.Stamp?.Label);
        }

        // Only a loaded picture can be forgotten, not one of the editor's own.
        picture.Choose(Stamps.BuiltIn[0]);
        Click(picture.ForgetButton);
        Assert.Equal(Lang.T("brush.msg.notLoaded"), w.StatusMessage);
        Assert.Contains(w.Tools.StampList, s => s.Label == "Hill");
    }

    [AvaloniaFact]
    public async Task WithNoAreaOpenTheToolsDoNothing()
    {
        var w = Empty();
        w.StatusMessage = "as it was";
        await w.PutMountain(10, 10);
        w.PutShape(10, 10);
        w.Copy();
        w.Cut();
        w.Claim();
        w.PasteDungeon(BlueprintsPanelRun.Clip("Hut", "woodwall"), Vector2.Zero);
        w.PasteAt(Vector2.Zero);
        w.RemoveClicked(0);
        w.KindClicked(0);
        await w.Redo();
        await w.ResizeArea(3);
        Assert.True(await w.AllowEarlier([]));
        Assert.Equal("as it was", w.StatusMessage);
        Assert.Null(w.View.Paste.Clip);
        Assert.Null(w.SelectPanel.WorldName?.Invoke());
        Assert.Null(w.SelectPanel.Things?.Invoke());
    }

    [AvaloniaFact]
    public async Task WithNothingToDoTheAreaStaysAsItIs()
    {
        var (w, s) = Open();
        // No dungeon placed: nowhere to go.
        var at = w.View.Camera.Target;
        w.GoToDungeon();
        w.GoToEntrance();
        Assert.Equal(at, w.View.Camera.Target);
        // Nothing undone, nothing on the clipboard.
        await w.Redo();
        w.PasteAt(new Vector2(20, 20));
        Assert.Empty(s.UndoList);
        // The kinds to replace by are listed once for the same world.
        w.FillReplaceKinds();
        var kinds = w.SelectPanel.ReplaceKinds;
        w.FillReplaceKinds();
        Assert.Same(kinds, w.SelectPanel.ReplaceKinds);
    }

    [AvaloniaFact]
    public void AnObjectOfNoKnownKindIsNoPieceToBuildButCanBeRemoved()
    {
        var (w, s) = Open(new WorldScene.Thing(5, 12345, new Vector3(0, 30, 0), Vector3.Zero, 1, false));
        w.KindClicked(0);
        Assert.Equal(Lang.T("build.msg.notAPiece", "?"), w.StatusMessage);
        w.RemoveClicked(0);
        Assert.True(s.Scene.Things[0].Gone);
        Assert.Equal(Lang.T("build.msg.removed", Terrain.PieceCost.PieceName("?")), w.StatusMessage);
    }

    [AvaloniaFact]
    public async Task AScriptIsStoppedFromThePanel()
    {
        var (w, s) = Open();
        w.ScriptPanel.CodeBox.Text = "while (true) { }";
        var run = w.RunScript();
        Assert.False(w.ScriptPanel.RunButton.IsEnabled);
        Click(w.ScriptPanel.StopButton);
        await run;
        Assert.Equal(Lang.T("script.msg.stopped"), w.StatusMessage);
        Assert.Equal(Lang.T("script.msg.stoppedBelow"), w.ScriptPanel.Output.Text);
        Assert.True(w.ScriptPanel.RunButton.IsEnabled);
        Assert.Empty(s.UndoList);
    }

    [AvaloniaFact]
    public async Task AScriptsErrorIsShownWithItsLine()
    {
        var (w, s) = Open();
        var r = await w.RunScriptCode("int a = 0;\nthrow new InvalidOperationException(\"no such hill\");", "Script: test");
        Assert.False(r.Changed);
        Assert.Equal(Said.Of("script.msg.error"), r.Message);
        Assert.Contains("line 2: InvalidOperationException: no such hill", r.Output.English);
        Assert.Empty(s.UndoList);
    }

    // Run pressed by Claude asks the user as run_script does; with no script chosen the step has no script's name.
    [AvaloniaFact]
    public async Task AScriptClaudeRunsIsAskedAbout()
    {
        var (w, s) = Open();
        w.ScriptPanel.ScriptBox.SelectedIndex = -1;
        w.ScriptPanel.CodeBox.Text = "Ground.Raise(32, 32, 1);";
        var asked = new List<string>();
        bool allow = false;
        w.ConfirmClaudeScript = code => { asked.Add(code); return Task.FromResult(allow); };
        ClaudeTools.Acting.Value = true;
        try
        {
            await w.RunScript();
            Assert.Equal("Ground.Raise(32, 32, 1);", Assert.Single(asked));
            Assert.Equal(Lang.T("claude.script.refused"), w.StatusMessage);
            Assert.Empty(s.UndoList);
            allow = true;
            await w.RunScript();
        }
        finally
        {
            ClaudeTools.Acting.Value = false;
        }
        Assert.Equal(2, asked.Count);
        Assert.Equal(Lang.T("script.undo", Lang.T("script.unnamed")), Assert.Single(s.UndoList).Label);
    }

    [AvaloniaFact]
    public void TheAreasAndTheSelectionsKeysAreTheirsOnly()
    {
        var stone = new WorldScene.Thing(4, StableHash.Of("Runestone_Meadows"), new Vector3(0, 30, 0), Vector3.Zero, 1, false);
        var beech = new WorldScene.Thing(5, StableHash.Of("Beech1"), new Vector3(10, 30, 10), Vector3.Zero, 1, false);
        var (w, s) = Open(stone, beech);
        // Drawing a path: none of them is a key.
        w.Tools.ChooseMode(ToolMode.Path);
        bool? through = w.SelectPanel.ThroughBox.IsChecked;
        Assert.False(Handled(w, Key.C, KeyModifiers.Control));
        Assert.False(Handled(w, Key.X, KeyModifiers.Control));
        Assert.False(Handled(w, Key.I));
        Assert.False(Handled(w, Key.Z, KeyModifiers.Alt));
        Assert.False(Handled(w, Key.A, KeyModifiers.Alt));
        Assert.False(Handled(w, Key.Decimal));
        Assert.Equal(through, w.SelectPanel.ThroughBox.IsChecked);
        Assert.Null(w.View.Paste.Clip);

        w.Tools.ChooseSelect();
        // Nothing selected: I has nothing to open. Without Alt they are other keys, or none.
        Assert.False(Handled(w, Key.I));
        Assert.False(Handled(w, Key.Z));
        Assert.Equal(through, w.SelectPanel.ThroughBox.IsChecked);
        Assert.True(Handled(w, Key.Z, KeyModifiers.Alt));
        Assert.NotEqual(through, w.SelectPanel.ThroughBox.IsChecked);
        Assert.True(Handled(w, Key.Z, KeyModifiers.Alt));
        Assert.Equal(through == true, w.SelectPanel.ThroughBox.IsChecked == true);

        w.View.Select([1]);
        Assert.False(Handled(w, Key.A));
        Assert.Equal([1], w.View.Selected);
        Assert.True(Handled(w, Key.C, KeyModifiers.Control));
        Assert.Single(w.View.Paste.Clip!.Objects);
        Assert.True(Handled(w, Key.A, KeyModifiers.Alt));
        Assert.Empty(w.View.Selected);
        w.View.Select([0]);
        Assert.True(Handled(w, Key.I));
        Assert.Equal(Lang.T("select.msg.runestoneData"), w.StatusMessage);

        // Hidden with Ctrl + H, back with Alt + H.
        w.View.Select([1]);
        Assert.True(Handled(w, Key.H, KeyModifiers.Control));
        Assert.Empty(w.View.Selected);
        Assert.True(Handled(w, Key.H, KeyModifiers.Alt));
        Assert.True(w.Tools.SelectMode);

        // . of the number pad, and Shift + F, turn the view to the selection: said when there is none. F alone is another key.
        w.View.Select([]);
        foreach (var (key, mods) in new[] { (Key.Decimal, KeyModifiers.None), (Key.F, KeyModifiers.Shift) })
        {
            w.StatusMessage = "";
            Assert.True(Handled(w, key, mods));
            Assert.Equal(Lang.T("select.msg.frameFirst"), w.StatusMessage);
        }
        w.StatusMessage = "";
        Handled(w, Key.F);
        Assert.Equal("", w.StatusMessage);
        Assert.Empty(s.UndoList);
    }

    [AvaloniaFact]
    public void PageUpAndPageDownLiftWhatIsPasted()
    {
        var (w, _) = Open();
        w.View.Paste.Clip = BlueprintsPanelRun.Clip("Hut", "Beech1");
        w.StartPaste();
        Assert.Equal(ToolMode.Paste, w.Tools.Mode);
        decimal offset = w.PastePanel.OffsetBox.Value ?? 0;
        Assert.True(Handled(w, Key.PageUp));
        Assert.Equal(offset + 0.5m, w.PastePanel.OffsetBox.Value);
        Assert.True(Handled(w, Key.PageDown, KeyModifiers.Shift));
        Assert.Equal(offset + 0.4m, w.PastePanel.OffsetBox.Value);
    }

    [AvaloniaFact]
    public async Task TheTopBarsButtonsShowThePanelsAndTheMap()
    {
        using var r = new WorldWindowRun();
        await r.Open();
        var w = r.W;
        w.ShowRightPanel("history");
        Assert.True(w.History.Card.IsVisible);
        w.ShowRightPanel("help");
        Assert.True(w.HelpCard.IsVisible);
        Assert.False(w.History.Card.IsVisible);
        w.ShowRightPanel("view");
        Assert.True(w.ViewPanelCard.IsVisible);
        w.ShowRightPanel("none");
        Assert.False(w.ViewPanelCard.IsVisible || w.HelpCard.IsVisible || w.History.Card.IsVisible);

        Click(w.ViewButton);
        Assert.True(w.ViewPanelCard.IsVisible);
        Click(w.HelpButton);
        Assert.True(w.HelpCard.IsVisible);
        Assert.False(w.ViewPanelCard.IsVisible);
        Click(w.HelpButton);
        Assert.False(w.HelpCard.IsVisible);
        Click(w.ViewButton);
        Click(w.ViewButton);
        Assert.False(w.ViewPanelCard.IsVisible);

        Click(w.MapButton);
        Assert.True(w.MapShown);
        w.MapPage!.Stop();
    }

    [AvaloniaFact]
    public void TheTopBarDropsItsWordsWithoutRoomAndTakesThemBack()
    {
        var (w, _) = Open();
        void Fit(double left) => PrivateInvoke.Call<object?>(typeof(MainWindow), "FitTopBar", w, left, 0d);
        TextBlock Word() => w.HistoryButton.GetVisualDescendants().OfType<TextBlock>().Single(t => t.Text == Lang.T("history.title"));
        w.SetTopBarCompact(false);
        Fit(100);
        Assert.True(w.TopBarCompact);
        Assert.False(Word().IsVisible);
        // A button given new words meanwhile shows its icon only.
        Word().IsVisible = true;
        Fit(100);
        Assert.False(Word().IsVisible);
        // Room for the words and the names again.
        Fit(100000);
        Assert.False(w.TopBarCompact);
        Assert.True(Word().IsVisible);
    }

    [AvaloniaFact]
    public void AFlattenStrokeFromTheClicksHeightShowsThatHeight()
    {
        var (w, _) = Open();
        void Ended() => PrivateInvoke.Call<object?>(typeof(MainWindow), "OnStrokeEnded", w, Said.Raw("done"));
        w.Tools.Choose(BrushTool.Flatten);
        w.Tools.TargetFromClickBox.IsChecked = false;
        w.Tools.TargetBox.Value = 20;
        w.Tools.Brush.Target = 34.56f;
        Ended();
        Assert.Equal(20, w.Tools.TargetBox.Value);
        w.Tools.TargetFromClickBox.IsChecked = true;
        w.Tools.Brush.Target = 34.56f;
        Ended();
        Assert.Equal("done", w.StatusMessage);
        Assert.Equal(34.6m, w.Tools.TargetBox.Value!.Value, 2);
    }

    [AvaloniaFact]
    public async Task APlayerOutsideTheAreaIsNotGoneToWhileAPathIsDrawnAndNamesLeaveWithThem()
    {
        using var r = new WorldWindowRun();
        await r.OpenLive();
        await r.W.PollPlayers();
        r.W.View.Path.Points.Add(new Vector2(10, 10));
        await r.W.GoToPlayer("Bjorn");
        Assert.Equal(Lang.T("live.msg.cannotGo", "Bjorn", Said.Of("top.blocker.path").Shown), r.Said);
        Assert.Equal(0, r.W.View.Scene!.X0);

        var s = r.W.View.Scene;
        var ada = new Vector3(10 - s.Cx, 30, 20 + s.Cz);
        r.W.View.SetCamera(ada + new Vector3(-10, 3, 0), ada, 1.6f);
        r.W.PlaceLabels();
        Assert.Single(r.W.PlayerLabels.Children);
        // Turned away from them all: no name is left behind.
        r.W.View.SetCamera(ada + new Vector3(50, 3, 0), ada + new Vector3(60, 0, 0), 1.6f);
        r.W.PlaceLabels();
        Assert.Empty(r.W.PlayerLabels.Children);
    }

    // It can fail at every tick: asked again at the next one, with nothing said.
    [AvaloniaFact]
    public async Task AGameThatDoesNotAnswerIsAskedAgain()
    {
        using var r = new WorldWindowRun();
        await r.OpenLive();
        r.Game!.Fail["/watch"] = 500;
        r.W.StatusMessage = "";
        await r.W.FollowGame();
        Assert.Equal("", r.Said);
        r.Game.Fail["/watch"] = 404;
        await r.W.FollowGame();
        await TestWindows.Until(() => r.Said.StartsWith("The WorldEditorBridge plugin on the server is older than this editor", StringComparison.Ordinal));
    }
}
