using System.Globalization;
using System.Text;
using Markdig.Renderers.Html;
using Markdig.Syntax;

namespace TerrainEditor.Desktop;

/// <summary>
/// The headings' ids as GitHub gives them, so a link's "#anchor" finds the same heading in the Help as on GitHub:
/// the heading's text in lower case, only its letters, combining marks, digits, '_', '-' and spaces kept, each space
/// a '-'; a heading that says what an earlier one says gets "-1", "-2"... Markdig's own GitHub ids drop combining
/// marks, which leaves Thai ids unlike GitHub's ("การตงคา" for "การตั้งค่า").
/// </summary>
public static class HelpAnchors
{
    /// <summary>Gives each heading of a page its GitHub id (in place of any it has).</summary>
    /// <param name="document">The page, read.</param>
    public static void Give(MarkdownDocument document)
    {
        var used = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var heading in document.Descendants<HeadingBlock>())
        {
            string id = Slug(HelpText.Of(heading.Inline));
            if (used.TryGetValue(id, out int count))
            {
                // GitHub numbers repeats from 1, skipping any number an earlier heading's id already is.
                string numbered;
                do
                {
                    numbered = id + "-" + count.ToString(CultureInfo.InvariantCulture);
                    count++;
                }
                while (used.ContainsKey(numbered));
                used[id] = count;
                used[numbered] = 1;
                id = numbered;
            }
            else
            {
                used[id] = 1;
            }
            heading.GetAttributes().Id = id;
        }
    }

    /// <summary>A heading's text as GitHub makes it an id ("Walk &amp; fly" is "walk--fly").</summary>
    /// <param name="text">The heading's plain text (HelpText.Of).</param>
    public static string Slug(string text)
    {
        var sb = new StringBuilder(text.Length);
        foreach (var rune in text.Trim().ToLowerInvariant().EnumerateRunes())
        {
            if (rune.Value == ' ')
            {
                sb.Append('-');
                continue;
            }
            if (rune.Value is '-' or '_' || Kept(Rune.GetUnicodeCategory(rune)))
            {
                sb.Append(rune.ToString());
            }
        }
        return sb.ToString();
    }

    /// <summary>Whether GitHub keeps a character of this kind in an id: letters, marks and digits.</summary>
    private static bool Kept(UnicodeCategory category) => category switch
    {
        UnicodeCategory.UppercaseLetter or UnicodeCategory.LowercaseLetter or UnicodeCategory.TitlecaseLetter
            or UnicodeCategory.ModifierLetter or UnicodeCategory.OtherLetter => true,
        UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark or UnicodeCategory.EnclosingMark => true,
        UnicodeCategory.DecimalDigitNumber or UnicodeCategory.LetterNumber or UnicodeCategory.OtherNumber => true,
        UnicodeCategory.ConnectorPunctuation => true,
        _ => false,
    };
}
