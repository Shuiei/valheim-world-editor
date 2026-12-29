using System.Numerics;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.LogicalTree;
using TerrainEditor.App;
using ValheimWorldEditor.Sdk;
using Xunit;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// The card of a mod's own tool: each kind of control with its value and unit, a change remembered and told, and what is
/// remembered shown again. Runs alone (the extensions are shared).
/// </summary>
[Collection("DataDir")]
public sealed class ModToolPanelTests : IDisposable
{
    /// <summary>Puts no extension back in use.</summary>
    public void Dispose() => ModExtensions.Forget();

    /// <summary>A tool with these controls, doing nothing.</summary>
    private sealed class Dials(params ToolControl[] controls) : IWorldEditorExtension, IEditorTool
    {
        public ToolInfo Info { get; } = new("dials", "Dials", "Turns dials.");

        public IReadOnlyList<ToolControl> Controls => controls;

        public void Register(IExtensionRegistry registry) => registry.AddTool(this);

        public void OnChosen(IToolContext ctx)
        {
        }

        public void OnLeft(IToolContext ctx)
        {
        }

        public void OnPointer(IToolContext ctx, PointerInput input)
        {
        }

        public bool OnKey(IToolContext ctx, string key, KeyModifiers mods) => false;

        public void OnControl(IToolContext ctx, string id)
        {
        }
    }

    /// <summary>The tool with these controls as a running extension's.</summary>
    private static ModExtensions.Tool Tool(params ToolControl[] controls)
    {
        ModExtensions.UseForTests(("Dials", new Dials(controls)));
        return Assert.Single(ModExtensions.Tools);
    }

    /// <summary>A size (no step, no unit), a choice of three materials, a switch that is on, and a button.</summary>
    private static ModExtensions.Tool EachKind() => Tool(
        new SliderControl("size", "Size", 0, 10, 2.5f) { Help = "How big." },
        new ChoiceControl("material", "Material", ["Wood", "Stone", "Iron"]),
        new ToggleControl("roof", "Roof", true),
        new ButtonControl("go", "Go"),
        new TextControl("note", "Nothing yet."));

    /// <summary>The card's only control of a type (just that type: a switch is a button too).</summary>
    private static T Only<T>(ModToolPanel p) where T : Control => Assert.Single(p.Card.GetLogicalDescendants().OfType<T>(), c => c.GetType() == typeof(T));

    [AvaloniaFact]
    public void ControlsStartAtTheToolsValues()
    {
        var p = new ModToolPanel(null);
        p.Show(EachKind());

        Assert.Equal((2.5f, 0, true), (p.Number("size"), p.Choice("material"), p.IsOn("roof")));
        Assert.Equal((0f, 0, false), (p.Number("none"), p.Choice("none"), p.IsOn("none")));
        Assert.Equal((2.5, 0, true), (Only<Slider>(p).Value, Only<ComboBox>(p).SelectedIndex, Only<CheckBox>(p).IsChecked));
        // The control's help is its row's tip.
        Assert.Equal("How big.", ToolTip.GetTip((Control)Only<Slider>(p).Parent!));
        p.SetText("note", "One dial turned.");
        p.SetText("none", "Nowhere.");
        var texts = p.Card.GetLogicalDescendants().OfType<TextBlock>().Select(t => t.Text).ToList();
        Assert.Contains("One dial turned.", texts);
        Assert.DoesNotContain("Nowhere.", texts);
        Assert.Contains("From the mod Dials.", texts);
    }

    [AvaloniaFact]
    public void AChangeIsToldAndRememberedForTheTool()
    {
        var tool = EachKind();
        var prefs = Prefs.InMemory();
        var p = new ModToolPanel(prefs);
        p.Show(tool);
        // Nobody listening yet: the values change all the same.
        Only<Slider>(p).Value = 4;
        Only<ComboBox>(p).SelectedIndex = 1;
        Only<CheckBox>(p).IsChecked = false;
        SharedButtons.Click(Only<Button>(p));
        Assert.Equal((4f, 1, false), (p.Number("size"), p.Choice("material"), p.IsOn("roof")));

        var told = new List<string>();
        p.Changed += told.Add;
        Only<Slider>(p).Value = 7;
        Only<ComboBox>(p).SelectedIndex = 2;
        SharedButtons.Click(Only<Button>(p));
        Assert.Equal(["size", "material", "go"], told);

        // Another card for the same tool: what was chosen last.
        var again = new ModToolPanel(prefs);
        again.Show(tool);
        Assert.Equal((7f, 2, false), (again.Number("size"), again.Choice("material"), again.IsOn("roof")));
    }

    [AvaloniaFact]
    public void WithoutPreferencesAChangeIsOnlyTheCards()
    {
        var tool = EachKind();
        var p = new ModToolPanel(null);
        p.Show(tool);
        var told = new List<string>();
        p.Changed += told.Add;
        Only<Slider>(p).Value = 7;
        Only<ComboBox>(p).SelectedIndex = 2;
        Only<CheckBox>(p).IsChecked = false;
        Assert.Equal(["size", "material", "roof"], told);
        Assert.Equal((7f, 2, false), (p.Number("size"), p.Choice("material"), p.IsOn("roof")));
        // The same tool shown again: the card is left as it is.
        var slider = Only<Slider>(p);
        p.Show(tool);
        Assert.Same(slider, Only<Slider>(p));

        var other = new ModToolPanel(null);
        other.Show(tool);
        Assert.Equal((2.5f, 0, true), (other.Number("size"), other.Choice("material"), other.IsOn("roof")));
    }

    // Whole numbers for a step of one or more, or a wide range without a step; else two decimals at most.
    [AvaloniaTheory]
    [InlineData(0, 10, 0, null, 2.25f, "2.25")]
    [InlineData(0, 100, 0, "m", 12.4f, "12 m")]
    [InlineData(0, 100, 0.5f, null, 12.5f, "12.5")]
    [InlineData(1, 9, 1, "posts", 3, "3 posts")]
    public void ASlidersValueIsShownToItsStepWithItsUnit(float min, float max, float step, string? unit, float value, string shown)
    {
        var p = new ModToolPanel(null);
        p.Show(Tool(new SliderControl("size", "Size", min, max, value) { Step = step, Unit = unit }));
        var slider = Only<Slider>(p);
        Assert.Equal(step > 0, slider.IsSnapToTickEnabled);
        Assert.Contains(shown, ((Grid)slider.Parent!).Children.OfType<TextBlock>().Select(t => t.Text));
    }

    [AvaloniaFact]
    public void WithoutAnAreaAToolSeesTheSeaAndChangesNothing()
    {
        var said = new List<string>();
        var p = new ModToolPanel(null);
        var ctx = new ModToolContext(new GlView(), p, s => said.Add(s.Shown));
        Assert.Equal(ValheimGen.WorldRules.Vanilla.WaterLevel, ctx.Area.GroundHeight(3, 4));
        Assert.Empty(ctx.Area.ObjectsOf("Beech1"));
        ctx.Preview([]);
        ctx.Commit("Nothing", new ToolEdit().Add("Beech1", Vector3.Zero, Vector3.Zero));
        Assert.Empty(said);
        ctx.Status("Ready.");
        ctx.Status(null!);
        Assert.Equal(["Ready.", ""], said);

        p.Show(EachKind());
        Assert.Equal((2.5f, 0, true), (ctx.Number("size"), ctx.Choice("material"), ctx.IsOn("roof")));
        ctx.SetText("note", null!);
        Assert.Contains(p.Card.GetLogicalDescendants().OfType<TextBlock>(), t => t.Text == "");
        Assert.DoesNotContain(p.Card.GetLogicalDescendants().OfType<TextBlock>(), t => t.Text == "Nothing yet.");
    }

    [AvaloniaFact]
    public void AnEditWithoutANameIsNamedAfterTheToolAndWhatItLeftOutIsSaid()
    {
        var s = TestScenes.Flat(1);
        var view = new BareGlView(s).V;
        var said = new List<string>();
        var p = new ModToolPanel(null);
        var ctx = new ModToolContext(view, p, t => said.Add(t.Shown));
        Assert.Equal(30, ctx.Area.GroundHeight(0, 0));
        ctx.Preview(null!);
        ctx.Commit("Nothing", null!);
        Assert.Empty(s.UndoList);

        // No card yet, so no name either.
        ctx.Commit(" ", new ToolEdit().Add("Beech1", new Vector3(6, 30, 6), Vector3.Zero));
        p.Show(EachKind());
        ctx.Commit(" ", new ToolEdit().Add("Beech1", new Vector3(7, 30, 7), Vector3.Zero));
        ctx.Commit("A beech", new ToolEdit().Add("Beech1", new Vector3(8, 30, 8), Vector3.Zero));
        Assert.Equal(["", "Dials", "A beech"], s.UndoList.Select(c => c.Label));
        Assert.Empty(said);

        var stranger = new ObjectView("Beech1", default, default, new Save.ZdoData());
        ctx.Commit("Mixed", new ToolEdit().Remove(stranger).StopEvent(3).StopEvent(4));
        Assert.Equal(
            [
                "1 object(s) the tool named are not in this area any more: left as they are.",
                "2 persistent event change(s) left out: events are edited in a saved world, not in live mode.",
            ],
            said);
    }
}
