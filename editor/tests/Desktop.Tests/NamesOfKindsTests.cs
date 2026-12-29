using TerrainEditor.App;
using Xunit;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// What kinds of things are called, and that a kind there is not is an error rather than an empty name: mountains, the
/// Build panel's tabs, Claude's walls; the steps to the game's folder on each system; ids of headings, pages with no
/// heading, and what is wrong with a formula.
/// </summary>
public class NamesOfKindsTests
{
    [Fact]
    public void EveryMountainHasItsNameAndHelpAndNoOtherKindHas()
    {
        Assert.Equal(["peak", "ridge", "range", "mesa", "volcano", "hills"], Mountain.Presets.Select(p => p.Kind.ToString().ToLowerInvariant()));
        Assert.All(Mountain.Presets, p =>
        {
            string kind = p.Kind.ToString().ToLowerInvariant();
            Assert.Equal((Lang.T("mountain.preset." + kind), Lang.T("mountain.help." + kind)), (p.Shown, p.Help));
        });
        var none = Mountain.Presets[0] with { Kind = (MountainKind)99 };
        Assert.Contains("99", Assert.Throws<InvalidOperationException>(() => none.Shown).Message);
        Assert.Contains("99", Assert.Throws<InvalidOperationException>(() => none.Help).Message);
    }

    [Fact]
    public void EveryTabOfTheBuildPanelHasItsName()
    {
        string[] keys = ["building", "heavyBuilding", "furniture", "crafting", "misc", "more", "plants", "feasts", "mods"];
        Assert.Equal(keys.Select(k => Lang.T("build.tabs." + k)), BuildPanel.Tabs.Select(BuildPanel.TabName));
        Assert.Throws<ArgumentOutOfRangeException>(() => BuildPanel.TabName(99));
    }

    [Theory]
    [InlineData("Wood", "woodwall")]
    [InlineData("stone", "stone_wall_2x1")]
    public void ClaudesWallsAreOfWoodOrStone(string material, string prefab)
    {
        var walls = ClaudeBuilder.Walls(-4, -3, 4, 3, 30, 2, material, []);
        Assert.NotEmpty(walls);
        Assert.All(walls, p => Assert.Equal(prefab, p.Prefab));
        Assert.Throws<ArgumentException>(() => ClaudeBuilder.Walls(-4, -3, 4, 3, 30, 2, "mud", []));
    }

    [Theory]
    [InlineData(true, false, "look.step2", "look.step3Windows")]
    [InlineData(false, true, "look.step2Mac", "look.step3Mac")]
    [InlineData(false, false, "look.step2", "look.step3Linux")]
    public void TheStepsToTheGamesFolderAreTheSystems(bool windows, bool mac, string second, string third) =>
        Assert.Equal(string.Join("\n", Lang.T("look.step1"), Lang.T(second), Lang.T(third), Lang.T("look.step4")), GameLookBanner.SetupSteps(windows, mac));

    [Theory]
    [InlineData("Up and down!", "up-and-down")]
    [InlineData("snake_case-word", "snake_case-word")]
    [InlineData("a‿b", "a‿b")]
    [InlineData("中文 5² ⅷ", "中文-5²-ⅷ")]
    [InlineData("ʰ e\u0301 \u0915\u0903", "ʰ-e\u0301-\u0915\u0903")]
    [InlineData("(𝐀)", "𝐀")]
    public void AHeadingsIdKeepsLettersMarksNumbersAndJoiners(string heading, string id) => Assert.Equal(id, HelpAnchors.Slug(heading));

    [Fact]
    public void APagesTitleIsItsFirstHeadingOrItsFilesName()
    {
        Assert.Equal("The map", HelpDocs.Title(Markdig.Markdown.Parse("Before.\n\n## The *map*\n\n# Later", HelpDocs.Pipeline), "fr/map.md"));
        Assert.Equal("map", HelpDocs.Title(Markdig.Markdown.Parse("No heading.", HelpDocs.Pipeline), "fr/map.md"));
    }

    [Fact]
    public void WhatIsWrongWithAFormulaIsSaid()
    {
        static string Wrong(string formula) => Assert.Throws<FormatException>(() => Formula.Compile(formula, ["d"])).Message;
        Assert.Equal(Lang.T("shape.error.expectedAtEnd", ")"), Wrong("(1 + d"));
        Assert.Equal(Lang.T("shape.error.expectedBefore", ")", "2.5"), Wrong("(1 2.5)"));
        Assert.Equal(Lang.T("shape.error.outOfPlace", "d"), Wrong("1 d"));
        Assert.Equal(Lang.T("shape.error.outOfPlace", ")"), Wrong("1)"));
        Assert.Equal(Lang.T("shape.error.notUnderstood", "$ 2"), Wrong("1 + $ 2"));
        Assert.Equal("", new Formula.Tok().ToString());
    }
}
