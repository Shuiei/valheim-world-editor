using Markdig.Syntax;
using WorldEditor.Tests;
using Xunit;

namespace TerrainEditor.Desktop.Tests;

/// <summary>The headings' ids, as GitHub gives them: a link's "#anchor" finds the same heading in the Help and on GitHub.</summary>
public class HelpAnchorsTests
{
    private static List<string?> Ids(string markdown) =>
        [.. Markdig.Markdown.Parse(markdown, HelpDocs.Pipeline).Descendants<HeadingBlock>().Select(HelpText.Id)];

    [Fact]
    public void AThaiHeadingKeepsItsVowelAndToneMarks()
    {
        // GitHub's id of these headings (its page for docs/th/new-world.md).
        Assert.Equal(["การตั้งค่า", "เล่นโลกที่วาด"], Ids("## การตั้งค่า\n\n## เล่นโลกที่วาด"));
    }

    [Fact]
    public void PunctuationGoesSpacesAreHyphensAndLettersAreLowerCase()
    {
        Assert.Equal(["walk--fly", "réglages-du-monde-", "step-2-the_end", "jouer-un-monde-dessiné"],
            Ids("## Walk & fly\n\n## Réglages du monde !\n\n## Step 2: the_end\n\n## Jouer un monde dessiné"));
    }

    [Fact]
    public void AHeadingSaidAgainIsNumbered()
    {
        Assert.Equal(["tips", "tips-1", "tips-2"], Ids("## Tips\n\n## Tips\n\n### Tips"));
    }

    [Fact]
    public void ARepeatSkipsANumberAnEarlierHeadingTook()
    {
        Assert.Equal(["a-1", "a", "a-2"], Ids("## A 1\n\n## A\n\n## A"));
    }

    [Fact]
    public void EveryThaiPagesLinkFindsItsHeading()
    {
        string docs = Path.GetFullPath(Path.Combine(Fixtures.Root, "..", "..", "..", "docs"));
        var ids = Directory.GetFiles(Path.Combine(docs, "th"), "*.md", SearchOption.AllDirectories)
            .Concat(Directory.GetFiles(docs, "*.md", SearchOption.AllDirectories))
            .Distinct()
            .ToDictionary(Path.GetFullPath, f => Ids(File.ReadAllText(f)).ToHashSet());
        var broken = new List<string>();
        foreach (string file in Directory.GetFiles(Path.Combine(docs, "th"), "*.md", SearchOption.AllDirectories))
        {
            foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(File.ReadAllText(file), @"\]\(([^)\s#]*)#([^)\s]+)\)"))
            {
                string target = m.Groups[1].Value.Length == 0 ? file : Path.GetFullPath(Path.Combine(Path.GetDirectoryName(file)!, m.Groups[1].Value));
                if (ids.TryGetValue(Path.GetFullPath(target), out var there) && !there.Contains(Uri.UnescapeDataString(m.Groups[2].Value)))
                {
                    broken.Add($"{Path.GetRelativePath(docs, file)}: {m.Value}");
                }
            }
        }
        Assert.True(broken.Count == 0, "Links to no heading: " + string.Join("; ", broken));
    }
}
