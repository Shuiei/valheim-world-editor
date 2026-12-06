using DrawnWorlds;

namespace TerrainEditor.App;

public sealed partial class MasterMap
{
    /// <summary>A place's name on the map: where it is written (a cell) and what it says.</summary>
    /// <param name="Column">The cell's column.</param>
    /// <param name="Row">The cell's row.</param>
    /// <param name="Text">The name (<see cref="DrawnLand.IsName"/>).</param>
    /// <param name="Icon">The icon beside it on the game's map.</param>
    public sealed record PlaceName(int Column, int Row, string Text, NameIcon Icon = NameIcon.None);

    /// <summary>The icon a name shows beside it on the game's map, in the order of <see cref="DrawnLand.NameIconPins"/>.</summary>
    public enum NameIcon
    {
        /// <summary>None: the name alone.</summary>
        None,
        /// <summary>The game's fire pin.</summary>
        Fire,
        /// <summary>The game's house pin.</summary>
        House,
        /// <summary>The game's hammer pin.</summary>
        Hammer,
        /// <summary>The game's dot pin.</summary>
        Dot,
        /// <summary>The game's portal pin.</summary>
        Portal,
    }

    /// <summary>
    /// The places named, in the order they were put. They change no land: a world made from the map shows them on the
    /// game's map, with the DrawnWorlds mod. Never changed in place (a new list replaces it), so copies share it.
    /// </summary>
    public IReadOnlyList<PlaceName> Names { get; set; } = [];

    /// <summary>
    /// A text made a name: its spaces at either end and any control character taken out, cut to
    /// <see cref="DrawnLand.MaxNameLength"/> characters; null when nothing is left.
    /// </summary>
    public static string? AsName(string? text)
    {
        string kept = new string([.. (text ?? "").Where(c => !char.IsControl(c))]).Trim();
        if (kept.Length > DrawnLand.MaxNameLength)
        {
            kept = kept[..DrawnLand.MaxNameLength].TrimEnd();
            // A pair of UTF-16 characters (an emoji, a rare script) cut in half is no text.
            if (char.IsHighSurrogate(kept[^1]))
            {
                kept = kept[..^1].TrimEnd();
            }
        }
        return kept.Length > 0 ? kept : null;
    }

    /// <summary>
    /// A short stamp of the names (FNV-1a, 64 bits, as hex): with <see cref="Stamp"/>, whether the drawing changed. Kept
    /// apart from <see cref="Stamp"/>, as names make no other world.
    /// </summary>
    public string NamesStamp()
    {
        ulong h = 14695981039346656037UL;
        foreach (var (column, row, text, icon) in Names)
        {
            h = (h ^ (ulong)column) * 1099511628211UL;
            h = (h ^ (ulong)row) * 1099511628211UL;
            h = (h ^ (ulong)icon) * 1099511628211UL;
            foreach (char c in text)
            {
                h = (h ^ c) * 1099511628211UL;
            }
            // Apart from the next name: "a" "bc" is not "ab" "c".
            h = (h ^ 0xFFFF) * 1099511628211UL;
        }
        return h.ToString("x16", System.Globalization.CultureInfo.InvariantCulture);
    }

    /// <summary>The names as a world file keeps them (<see cref="DrawnLand.Encode"/>).</summary>
    internal (int Column, int Row, int Icon, string Text)[] NamesForFile() => [.. Names.Select(n => (n.Column, n.Row, (int)n.Icon, n.Text))];

    /// <summary>The names a world file kept.</summary>
    internal void NameFromFile((int Column, int Row, int Icon, string Text)[] names) => Names = [.. names.Select(n => new PlaceName(n.Column, n.Row, n.Text, (NameIcon)n.Icon))];
}
