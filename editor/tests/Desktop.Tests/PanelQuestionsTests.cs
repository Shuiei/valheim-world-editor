using System.Numerics;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using TerrainEditor.App;
using Xunit;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// What the panels ask of the window when their buttons are clicked and tell it when a value changes, each panel on its
/// own: with nobody listening the panel's own part is done all the same, and then each question asked and told once.
/// </summary>
public class PanelQuestionsTests
{
    /// <summary>The buttons under a control, in order.</summary>
    private static List<Button> Buttons(Control c) => [.. c.GetLogicalDescendants().OfType<Button>()];

    // The library's rows in both places: a blueprint of Homestead's and an older one of the editor's (with ground, from
    // a world), each button asking for its own blueprint.
    [AvaloniaTheory]
    [InlineData("World", "place Gate|open Gate|details Gate|export Gate|delete Gate|place Old|homestead Old|export Old|delete Old|place Bare|homestead Bare|export Bare|delete Bare")]
    [InlineData("Workshop", "place Gate|open Gate|details Gate|export Gate|delete Gate|homestead Old|export Old|delete Old|homestead Bare|export Bare|delete Bare")]
    public void TheLibrarysButtonsAskForTheirBlueprint(string place, string expected)
    {
        using var r = new BlueprintsPanelRun();
        r.Keep("Gate", "woodwall", "wood_floor");
        var clip = BlueprintsPanelRun.Clip("Old", "woodwall");
        r.B.Store.Save("Old", "OtherWorld", null, CopyFormat.ToJson(clip));
        var bare = CopyFormat.ToJson(clip);
        bare["rel"] = new System.Text.Json.Nodes.JsonArray();
        r.B.Store.Save("Bare", null, null, bare);
        var library = new BlueprintLibrary(Enum.Parse<BlueprintLibrary.Places>(place), 300) { Folder = () => r.Homestead, Older = () => r.B.Store };
        library.Render();
        foreach (var b in Buttons(library.List))
        {
            SharedButtons.Click(b);
        }
        var asked = new List<string>();
        library.PlaceAsked += i => asked.Add("place " + i.Name);
        library.OpenAsked += i => asked.Add("open " + i.Name);
        library.DetailsAsked += i => asked.Add("details " + i.Name);
        library.ExportAsked += i => asked.Add("export " + i.Name);
        library.DeleteAsked += i => asked.Add("delete " + i.Name);
        library.ToHomesteadAsked += i => asked.Add("homestead " + i.Name);
        foreach (var b in Buttons(library.List))
        {
            SharedButtons.Click(b);
        }
        Assert.Equal(expected.Split('|').Order(), asked.Order());
        string texts = SharedInspectorRun.Texts(library.List);
        Assert.Contains("from OtherWorld", texts);
        Assert.Contains("ground", texts);
    }

    [AvaloniaFact]
    public void AnEmptyLibrarySaysWhatToDoWhereItIs()
    {
        using var r = new BlueprintsPanelRun();
        static string Said(BlueprintLibrary library)
        {
            library.Render();
            return Assert.IsType<TextBlock>(Assert.Single(library.List.Children)).Text!;
        }
        // No folder of older blueprints at all (the default), or an empty one.
        Assert.Equal(Lang.T("blueprints.empty"), Said(new(BlueprintLibrary.Places.World, 300) { Folder = () => r.Homestead }));
        Assert.Equal(Lang.T("build.libraryEmpty"), Said(new(BlueprintLibrary.Places.Workshop, 300) { Folder = () => r.Homestead, Older = () => r.B.Store }));
        r.B.Store.Save("Old", null, null, CopyFormat.ToJson(BlueprintsPanelRun.Clip("Old", "woodwall")));
        var library = new BlueprintLibrary(BlueprintLibrary.Places.World, 300) { Folder = () => r.Homestead, Older = () => r.B.Store };
        library.Search.Text = "castle";
        Assert.Equal(Lang.T("blueprints.noMatch"), Said(library));
        library.Search.Text = "old";
        Assert.Equal(2, library.List.Children.Count);
    }

    [AvaloniaFact]
    public void ThePicturePanelTellsEachChange()
    {
        var p = new StampPanel();
        var loaded = new Stamps.Stamp("pic:1", "Mine", new float[Stamps.BuiltIn[0].Data.Length], Loaded: true);
        void Change(double radius, double turn, decimal height)
        {
            p.RadiusSlider.Value = radius;
            p.TurnSlider.Value = turn;
            p.HeightBox.Value = height;
            SharedButtons.Click(p.LoadButton);
            // A built-in picture is not one to forget; one of the player's is.
            p.PresetBox.SelectedIndex = 0;
            SharedButtons.Click(p.ForgetButton);
            p.Choose(loaded);
            SharedButtons.Click(p.ForgetButton);
        }
        p.Fill([.. Stamps.BuiltIn, loaded]);
        Assert.False(p.ForgetButton.IsVisible);
        Change(20, 30, 5);
        Assert.Equal((20f, 30f, 5f, "Mine"), (p.Brush.Radius, p.Brush.Turn, p.Height, p.Brush.StampLabel));
        Assert.True(p.ForgetButton.IsVisible);
        int changes = 0;
        var asked = new List<string>();
        p.Changed += () => changes++;
        p.LoadAsked += () => asked.Add("load");
        p.ForgetAsked += s => asked.Add("forget " + s.Label);
        Change(30, 60, 6);
        Assert.Equal(["load", "forget Mine"], asked);
        // The radius, the turn, the height, and the picture chosen twice.
        Assert.Equal(5, changes);

        // Its preview is the picture as high as asked; with no picture chosen, there is none.
        Assert.NotNull(p.Ghost().Shape);
        Assert.Equal(Lang.T("landform.undo", "Mine"), p.Label);
        p.PresetBox.SelectedIndex = -1;
        Assert.Null(p.Stamp);
        Assert.Null(p.Ghost().Shape);
        Assert.Equal((Lang.T("landform.undo", ""), ""), (p.Label, p.Brush.StampLabel));
        Assert.False(p.ForgetButton.IsVisible);
        p.HeightBox.Value = null;
        Assert.Equal(0, p.Height);
    }

    [AvaloniaFact]
    public void TheMaskPanelKeepsItsBiomesAndTellsNoLimit()
    {
        var mask = new Mask();
        var p = new MaskPanel(mask);
        var (biome, button) = p.BiomeButtons.First();
        button.IsChecked = true;
        Assert.Contains(biome, mask.Biomes);
        button.IsChecked = false;
        Assert.DoesNotContain(biome, mask.Biomes);

        p.NoLimitBox.IsChecked = true;
        var told = new List<bool>();
        p.NoLimitChanged += told.Add;
        p.NoLimitBox.IsChecked = false;
        p.NoLimitBox.IsChecked = true;
        Assert.Equal([false, true], told);
    }

    [AvaloniaFact]
    public void TheMeasureIsFixedBetweenTwoPointsAndCleared()
    {
        var m = new MeasureTool();
        static float Slope(float x, float z) => 30 + x;
        void Measure()
        {
            Assert.Equal(Lang.T("measure.hint.first"), m.Describe(Slope, 30).Hint);
            m.Down(new Vector3(0, 30, 0));
            m.Move(new Vector3(3, 33, 4));
            Assert.Equal(Lang.T("measure.hint.fix"), m.Describe(Slope, 30).Hint);
            m.Down(new Vector3(3, 33, 4));
            var (hint, rows) = m.Describe(Slope, 30);
            Assert.Equal(Lang.T("measure.hint.again"), hint);
            Assert.Equal(Lang.T("measure.value.metres", 5f), rows[0].Item2);
            m.Clear();
            Assert.Equal((null, null, false), (m.A, m.B, m.Fixed));
        }
        Measure();
        int changes = 0;
        m.Changed += () => changes++;
        Measure();
        Assert.Equal(4, changes);
    }

    [AvaloniaFact]
    public void ClosingAPanelOrResettingItTellsTheWindow()
    {
        var materials = new MaterialsPanel();
        var close = Buttons(materials.Card).Single(b => Tips.KeyOf(b) == "card.close");
        var bar = new BuildingBar();
        var paste = new PastePanel(new PasteTool());
        var dungeon = new DungeonPanel(new GlView(), new ViewCut(new GlView(), new PlaceTool()));
        var brush = new Brush();
        void ClickAll()
        {
            materials.Card.IsVisible = true;
            SharedButtons.Click(close);
            Assert.False(materials.Card.IsVisible);
            SharedButtons.Click(bar.LiftReset);
            SharedButtons.Click(paste.DoneButton);
            SharedButtons.Click(dungeon.BuildHere);
            brush.NotifySettings();
        }
        ClickAll();
        var told = new List<string>();
        materials.Closed += () => told.Add("closed");
        bar.LiftResetAsked += () => told.Add("lift");
        paste.Done += () => told.Add("pasted");
        dungeon.BuildAsked += () => told.Add("build");
        brush.SettingsChanged += () => told.Add("brush");
        ClickAll();
        Assert.Equal(["closed", "lift", "pasted", "build", "brush"], told);
    }

    [AvaloniaFact]
    public void TheMountainPanelTellsEachChangeOnce()
    {
        var p = new MountainPanel();
        // Rolled by hand from here on: the values given are kept.
        p.HeightSlider.Value = 41;
        p.SeedBox.Value = 7;
        p.Randomize();
        int changes = 0;
        p.Changed += () => changes++;
        p.HeightSlider.Value = p.HeightSlider.Value == 40 ? 41 : 40;
        Assert.Equal(1, changes);
        p.SeedBox.Value = p.SeedBox.Value == 8 ? 9 : 8;
        Assert.Equal(2, changes);
        p.Randomize();
        Assert.Equal(3, changes);
        Assert.Equal((p.Preset.Kind, (float)p.HeightSlider.Value, (int)p.SeedBox.Value!), (p.Spec.Kind, p.Spec.Height, p.Spec.Seed));
    }

    [AvaloniaFact]
    public void TheFormulaPanelTellsEachChange()
    {
        var p = new ShapePanel();
        void Change(double radius, decimal? height)
        {
            p.RadiusSlider.Value = radius;
            p.HeightBox.Value = height;
        }
        Change(20, 6);
        Assert.Equal((20f, 6f), (p.Radius, p.Height));
        int changes = 0;
        p.Changed += () => changes++;
        Change(30, null);
        Assert.Equal((30f, 0f, 2), (p.Radius, p.Height, changes));
        // No formula: a mistake, said, and no shape.
        p.FormulaBox.Text = null;
        Assert.NotEqual("", p.ErrorText.Text);
        Assert.Null(p.Shape(() => new Noise(1)));
        p.FormulaBox.Text = "2";
        Assert.Equal(2, p.Shape(() => new Noise(1))!(0, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => ShapePanel.NameOf("pyramid"));
    }

    [AvaloniaFact]
    public void ThePathPanelExplainsItsActionsAndAsksToApply()
    {
        var view = new GlView();
        var p = new PathPanel(view, new Brush());
        List<string> Shown() => [.. p.Card.GetLogicalDescendants().OfType<TextBlock>().Where(t => t.IsVisible).Select(t => t.Text ?? "")];
        foreach (var act in Enum.GetValues<PathTool.Action>())
        {
            p.ActionBox.SelectedIndex = Array.IndexOf(Enum.GetValues<PathTool.Action>(), act);
            Assert.Equal(act, view.Path.Act);
            Assert.Equal(act == PathTool.Action.Smooth, Shown().Contains(Lang.T("path.hint.smooth")));
            Assert.Equal(act == PathTool.Action.Restore, Shown().Contains(Lang.T("path.hint.restore")));
        }
        SharedButtons.Click(p.ApplyButton);
        SharedButtons.Click(p.NewPatternButton);
        var told = new List<string>();
        p.ApplyAsked += () => told.Add("apply");
        p.Message += m => told.Add(m.Shown);
        SharedButtons.Click(p.ApplyButton);
        SharedButtons.Click(p.NewPatternButton);
        Assert.Equal(["apply", Lang.T("brush.msg.newPattern")], told);
        // The ramp's ends typed are the player's own; an empty box is 0.
        p.StartBox.Value = 33;
        Assert.Equal((33f, true), (view.Path.Start, view.Path.RampEdited));
        p.StartBox.Value = null;
        Assert.Equal(0, view.Path.Start);
    }

    [AvaloniaFact]
    public void TheEyedroppersKindIsChosenOrSaidNotToBe()
    {
        var p = new SelectPanel(new GlView().SelectTool) { SelectedIds = () => [], NameOf = null };
        int unknown = Save.StableHash.Of("vwe_no_such_kind");
        p.ReplaceKinds.AddRange([1, 2]);
        p.ReplaceBox.ItemsSource = new List<string> { "One", "Two" };
        p.UsePicked(2);
        Assert.Equal(1, p.ReplaceBox.SelectedIndex);
        SharedButtons.Click(p.ReplacePickButton);
        var said = new List<string>();
        p.Message += m => said.Add(m.English);
        p.UsePicked(1);
        // Not in the list: by its name when it has one, else its number.
        p.UsePicked(unknown);
        p.NameOf = _ => "A thing";
        p.UsePicked(unknown);
        Assert.Equal(0, p.ReplaceBox.SelectedIndex);
        Assert.Equal(
        [
            Said.Of("select.msg.replaceWith", Said.Raw("One")).English,
            Said.Of("select.msg.cannotPlace", Said.Raw(unknown.ToString(System.Globalization.CultureInfo.InvariantCulture))).English,
            Said.Of("select.msg.cannotPlace", Said.Raw("A thing")).English,
        ], said);
        // Its button asks for a kind picked in the view, to go where the eyedropper's goes.
        Action<int>? use = null;
        p.PickKindAsked += (_, then) => use = then;
        SharedButtons.Click(p.ReplacePickButton);
        use!(2);
        Assert.Equal(1, p.ReplaceBox.SelectedIndex);
    }

    [AvaloniaFact]
    public async Task TheGeneratorsButtonsAskOnlyWithADungeonMade()
    {
        bool ready = false;
        var p = new DungeonGenPanel { GameDataReady = () => ready };
        var asked = new List<string>();
        void Listen()
        {
            p.PlaceAsked += (_, _) => asked.Add("place");
            p.WorkshopAsked += s => asked.Add("workshop " + s.Made);
            p.PlotAsked += (_, _, add) => asked.Add(add ? "add" : "open");
            p.DungeonAsked += () => asked.Add("dungeon");
            p.EntranceAsked += () => asked.Add("entrance");
            p.PlacedChanged += yes => asked.Add("placed " + yes);
        }
        void ClickAll()
        {
            p.Placed(true);
            foreach (var b in new[] { p.Place, p.OpenOnPlot, p.AddToPlot, p.ToWorkshop, p.ToDungeon, p.ToEntrance })
            {
                SharedButtons.Click(b);
            }
        }
        // None made yet: nothing to place, and it has not failed.
        ClickAll();
        Assert.False(p.Failed);
        ready = true;
        await TestWindows.Until(() => p.Place.IsEnabled);
        ClickAll();
        Listen();
        ClickAll();
        Assert.Equal(["placed True", "place", "open", "add", "workshop Pieces", "dungeon", "entrance"], asked);

        // Made again when asked.
        p.Remake();
        Assert.False(p.Place.IsEnabled);
        await TestWindows.Until(() => p.Place.IsEnabled);
        Assert.False(p.Failed);
    }

    [AvaloniaFact]
    public void TheGeneratorsSettingsAreReadFromItsControls()
    {
        var p = new DungeonGenPanel { GameDataReady = () => false };
        List<string> Shown() => [.. p.View.GetLogicalDescendants().OfType<TextBlock>().Select(t => t.Text ?? "")];
        p.Boss.SelectedIndex = 0;
        p.Walls.SelectedIndex = 0;
        p.Seed.Text = " 42 ";
        p.Name.Text = "  ";
        var s = p.Settings();
        Assert.Equal((null, null, 42, null), (s.Boss, s.Walls, s.Seed, s.Name));
        p.Boss.SelectedIndex = 1;
        Assert.Equal("", p.Settings().Boss);
        p.Boss.SelectedIndex = 2;
        p.Walls.SelectedIndex = 1;
        p.Biome.SelectedIndex = -1;
        p.Name.Text = " Deep ";
        p.Seed.Text = "none";
        s = p.Settings();
        Assert.Equal(((string)p.Boss.SelectedItem!, (string)p.Walls.SelectedItem!, "Black Forest", 0, "Deep"), (s.Boss, s.Walls, s.Biome, s.Seed, s.Name));
        foreach (var slider in new[] { p.Monsters, p.Loot, p.Loops })
        {
            slider.Value = 0;
        }
        string[] none = [Lang.T("dungeon.label.monstersNone"), Lang.T("dungeon.label.lootNone"), Lang.T("dungeon.label.waysNone")];
        Assert.All(none, t => Assert.Contains(t, Shown()));
        p.Monsters.Value = p.Monsters.Maximum;
        p.Loot.Value = p.Loot.Maximum;
        p.Loops.Value = p.Loops.Maximum;
        Assert.All(none, t => Assert.DoesNotContain(t, Shown()));
        s = p.Settings();
        Assert.Contains(Lang.T("dungeon.label.monsters", s.Monsters), Shown());
        Assert.Contains(Lang.T("dungeon.label.loot", s.Loot), Shown());
        Assert.Contains(Lang.T("dungeon.label.ways", s.Loops), Shown());
        Dispatcher.UIThread.RunJobs();
    }
}
