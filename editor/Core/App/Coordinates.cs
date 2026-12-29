using System.Globalization;
using System.Text.RegularExpressions;

namespace TerrainEditor.App;

/// <summary>
/// World coordinates as people write them: read from what is typed or pasted (the map's Go to box), and written the way
/// the editor copies them.
/// </summary>
public static partial class Coordinates
{
    /// <summary>A place in the world.</summary>
    /// <param name="X">World x (east), in metres.</param>
    /// <param name="Y">The height, when it was given.</param>
    /// <param name="Z">World z (north), in metres.</param>
    public readonly record struct Place(float X, float? Y, float Z);

    /// <summary>The longest text read: a whole page pasted by mistake is no place.</summary>
    private const int Longest = 1000;

    /// <summary>What may stand round the numbers: (1, 2), [1, 2], {1, 2}, &lt;1, 2&gt;.</summary>
    private const string Brackets = "()[]{}<>";

    /// <summary>Brackets with a digit in them (the game's line has "(X,Y,Z)" before those with the numbers).</summary>
    [GeneratedRegex(@"[(\[{<]([^()\[\]{}<>]*[0-9][^()\[\]{}<>]*)[)\]}>]")]
    private static partial Regex InBrackets();

    /// <summary>A number's letter: "x 12", "x: 12", "X=12".</summary>
    [GeneratedRegex(@"(?<![\p{L}0-9])([xyzXYZ])\s*[:=]?\s*(?=[-+.]?[0-9])")]
    private static partial Regex Letter();

    /// <summary>What parts the numbers once there is more than commas: spaces, semicolons, a comma beside a space.</summary>
    [GeneratedRegex(@"\s*;\s*|\s*,\s+|\s+,\s*|\s+")]
    private static partial Regex Parting();

    /// <summary>A comma beside a space: it parts two numbers.</summary>
    [GeneratedRegex(@",\s|\s,")]
    private static partial Regex PartingComma();

    /// <summary>A number with a decimal comma ("12,5"); not "1,234", which may be a thousand and more.</summary>
    [GeneratedRegex(@"^[-+]?(?![1-9][0-9]{0,2},[0-9]{3}$)[0-9]*,[0-9]+$")]
    private static partial Regex DecimalComma();

    /// <summary>A number with a point or none: "12", "-12.5", ".5".</summary>
    [GeneratedRegex(@"^[-+]?([0-9]+(\.[0-9]*)?|\.[0-9]+)$")]
    private static partial Regex PlainNumber();

    /// <summary>
    /// Reads a place: "x, z" or "x y z" (the height in the middle), parted by commas, semicolons or spaces, in brackets
    /// or not, with or without the letters; and the line the game's pos command prints ("Player position (X,Y,Z): (12,
    /// 34, -56) , Zone: 0,-1, Center dist: 57"), of which only the brackets with the numbers count (the first that hold a place).
    /// </summary>
    /// <remarks>
    /// The same in every language, so that a place passed on reads alike for everyone. A comma alone parts numbers
    /// ("12,5" is x 12, z 5). With spaces or semicolons between the numbers, a comma inside one is a decimal comma
    /// ("12,5 30,2" is x 12.5, z 30.2). What can be read in two ways is not read: "12,5, 30", "1,234 5" (a decimal
    /// comma or thousands) and "10 500, 5" (a height or thousands).
    /// </remarks>
    /// <param name="text">What was typed or pasted.</param>
    /// <returns>The place; null when the text is not one.</returns>
    public static Place? Read(string? text)
    {
        if (text == null || text.Length > Longest)
        {
            return null;
        }
        string t = string.Concat(text.Select(PlainMinus));
        var brackets = InBrackets().Matches(t);
        return brackets.Count > 0
            ? brackets.Select(m => Bare(m.Groups[1].Value)).FirstOrDefault(p => p != null)
            : Bare(string.Concat(t.Where(c => !Brackets.Contains(c))));
    }

    /// <summary>The place a text without brackets is; null when it is not one.</summary>
    private static Place? Bare(string t)
    {
        string letters = "";
        t = Letter().Replace(t, m =>
        {
            letters += m.Groups[1].Value.ToLowerInvariant();
            return " ";
        }).Trim();
        if (Numbers(t) is not { } n || letters is not ("" or "xz" or "xyz") || (letters.Length > 0 && letters.Length != n.Length))
        {
            return null;
        }
        return n.Length == 2 ? new Place(n[0], null, n[1]) : new Place(n[0], n[1], n[2]);
    }

    /// <summary>A place as the editor copies it, "812, -260": whole metres, read again by <see cref="Read"/>.</summary>
    /// <param name="x">World x.</param>
    /// <param name="z">World z.</param>
    public static string Write(float x, float z) => string.Create(CultureInfo.InvariantCulture, $"{Whole(x)}, {Whole(z)}");

    /// <summary>Whether a place is outside a world: farther from its centre than its edge.</summary>
    /// <param name="x">World x.</param>
    /// <param name="z">World z.</param>
    /// <param name="edge">The world's edge, in metres from its centre (10,500 in the plain game).</param>
    public static bool IsOutside(float x, float z, float edge) => Math.Sqrt((double)x * x + (double)z * z) > edge;

    /// <summary>The nearest whole metre (never "-0").</summary>
    private static double Whole(float v) => Math.Round((double)v) + 0.0;

    /// <summary>The minus signs texts carry (the typographic ones, and the dashes typed for one) as the plain one.</summary>
    private static char PlainMinus(char c) => c is '\u2212' or '\u2010' or '\u2011' or '\u2012' or '\u2013' or '\uFE63' or '\uFF0D' ? '-' : c;

    /// <summary>The two or three numbers of a text without brackets or letters; null when it holds anything else.</summary>
    private static float[]? Numbers(string t)
    {
        bool parted = t.Any(c => c == ';' || char.IsWhiteSpace(c));
        string[] parts = parted ? Parting().Split(t) : t.Split(',');
        if (parts.Length is not (2 or 3))
        {
            return null;
        }
        // "12,5, 30": x 12.5 and z 30, or x 12, y 5 and z 30.
        if (parted && parts.Length == 2 && parts.Count(p => p.Contains(',')) == 1 && PartingComma().IsMatch(t))
        {
            return null;
        }
        // "10 500, -260": x 10500 with a space between its thousands, or x 10, y 500 and z -260.
        if (parted && parts.Length == 3 && Parting().Matches(t).Select(m => string.IsNullOrWhiteSpace(m.Value)).Distinct().Count() > 1)
        {
            return null;
        }
        float[] numbers = new float[parts.Length];
        for (int i = 0; i < parts.Length; i++)
        {
            string p = DecimalComma().IsMatch(parts[i]) ? parts[i].Replace(',', '.') : parts[i];
            if (!PlainNumber().IsMatch(p) || !float.TryParse(p, NumberStyles.Float, CultureInfo.InvariantCulture, out numbers[i]) || !float.IsFinite(numbers[i]))
            {
                return null;
            }
        }
        return numbers;
    }
}
