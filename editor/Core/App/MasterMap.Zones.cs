using DrawnWorlds;

namespace TerrainEditor.App;

public sealed partial class MasterMap
{
    /// <summary>
    /// A zone: an area painted over the map, with its name, an icon and the colour of its outline. A player sees it on
    /// the game's map (with the DrawnWorlds mod) once they have been in it: its name, and its outline where they explored.
    /// </summary>
    /// <param name="Text">The name (<see cref="DrawnLand.IsName"/>).</param>
    /// <param name="Icon">The icon beside the name on the game's map.</param>
    /// <param name="Colour">The outline's colour, 0xRRGGBB.</param>
    public sealed record Zone(string Text, NameIcon Icon, int Colour);

    /// <summary>The icon a zone's name shows beside it on the game's map, in the order of <see cref="DrawnLand.NameIconPins"/>.</summary>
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

    /// <summary>The colours a zone's outline may take: their text key and 0xRRGGBB.</summary>
    public static readonly IReadOnlyList<(string Key, int Colour)> ZoneColours =
    [
        ("drawWorld.zone.colour.red", 0xE53935),
        ("drawWorld.zone.colour.orange", 0xFB8C00),
        ("drawWorld.zone.colour.yellow", 0xFDD835),
        ("drawWorld.zone.colour.green", 0x43A047),
        ("drawWorld.zone.colour.cyan", 0x00ACC1),
        ("drawWorld.zone.colour.blue", 0x1E88E5),
        ("drawWorld.zone.colour.purple", 0x8E24AA),
        ("drawWorld.zone.colour.pink", 0xEC407A),
        ("drawWorld.zone.colour.white", 0xFFFFFF),
        ("drawWorld.zone.colour.black", 0x101010),
    ];

    /// <summary>The zones, numbered 1 up in <see cref="ZoneCells"/> by their place here. Never changed in place.</summary>
    public IReadOnlyList<Zone> Zones { get; set; } = [];

    /// <summary>
    /// Each cell's zone, row by row as <see cref="Cells"/>: its number in <see cref="Zones"/> (1 up), 0 for none; null
    /// while no cell has one. Painted in place, copied with the map.
    /// </summary>
    public byte[]? ZoneCells { get; private set; }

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

    /// <summary>The zone at a cell (1 up), or 0.</summary>
    public int ZoneAt(int column, int row) => ZoneCells?[row * Size + column] ?? 0;

    /// <summary>Paints a disc of cells into a zone (1 up), or out of any (0).</summary>
    /// <returns>The cells changed, as a rectangle, or null when none was.</returns>
    public (int X, int Y, int W, int H)? ZoneDisc(int column, int row, float radius, int zone)
    {
        if (zone == 0 && ZoneCells == null)
        {
            return null;
        }
        byte[] zones = ZoneCells ??= new byte[Size * Size];
        int r = (int)Math.Ceiling(radius);
        int x0 = Math.Max(0, column - r), x1 = Math.Min(Size - 1, column + r);
        int y0 = Math.Max(0, row - r), y1 = Math.Min(Size - 1, row + r);
        float r2 = (radius + 0.5f) * (radius + 0.5f);
        bool changed = false;
        for (int y = y0; y <= y1; y++)
        {
            for (int x = x0; x <= x1; x++)
            {
                int dx = x - column, dy = y - row;
                if (dx * dx + dy * dy <= r2 && zones[y * Size + x] != zone)
                {
                    zones[y * Size + x] = (byte)zone;
                    changed = true;
                }
            }
        }
        return changed ? (x0, y0, x1 - x0 + 1, y1 - y0 + 1) : null;
    }

    /// <summary>
    /// Puts into a zone (or out of any, 0) the connected cells of the ground kind at a cell (sideways and up and down): a
    /// whole island, a whole patch of a biome.
    /// </summary>
    /// <returns>The cells changed, as a rectangle, or null when none was.</returns>
    public (int X, int Y, int W, int H)? ZoneFill(int column, int row, int zone)
    {
        if (zone == 0 && ZoneCells == null)
        {
            return null;
        }
        byte[] zones = ZoneCells ??= new byte[Size * Size];
        byte kind = Cells[row * Size + column];
        bool[] seen = new bool[Size * Size];
        var todo = new Stack<int>();
        todo.Push(row * Size + column);
        seen[row * Size + column] = true;
        int x0 = column, x1 = column, y0 = row, y1 = row;
        bool changed = false;
        while (todo.Count > 0)
        {
            int i = todo.Pop();
            int x = i % Size, y = i / Size;
            if (zones[i] != zone)
            {
                zones[i] = (byte)zone;
                changed = true;
                x0 = Math.Min(x0, x);
                x1 = Math.Max(x1, x);
                y0 = Math.Min(y0, y);
                y1 = Math.Max(y1, y);
            }
            foreach (int n in (ReadOnlySpan<int>)[x > 0 ? i - 1 : -1, x < Size - 1 ? i + 1 : -1, y > 0 ? i - Size : -1, y < Size - 1 ? i + Size : -1])
            {
                if (n >= 0 && !seen[n] && Cells[n] == kind)
                {
                    seen[n] = true;
                    todo.Push(n);
                }
            }
        }
        return changed ? (x0, y0, x1 - x0 + 1, y1 - y0 + 1) : null;
    }

    /// <summary>Takes a zone away: its cells are in none, the zones after it move down one.</summary>
    public void RemoveZone(int index)
    {
        Zones = [.. Zones.Where((_, i) => i != index)];
        if (ZoneCells is not { } zones)
        {
            return;
        }
        int gone = index + 1;
        for (int i = 0; i < zones.Length; i++)
        {
            if (zones[i] == gone)
            {
                zones[i] = 0;
            }
            else if (zones[i] > gone)
            {
                zones[i]--;
            }
        }
    }

    /// <summary>
    /// Where each zone's name is written: the cell of the zone nearest its middle (so a ring-shaped zone's name is still
    /// on it); null for a zone with no cell.
    /// </summary>
    public (int Column, int Row)?[] ZoneLabels()
    {
        var labels = new (int, int)?[Zones.Count];
        if (ZoneCells is not { } zones || Zones.Count == 0)
        {
            return labels;
        }
        long[] sx = new long[Zones.Count + 1], sy = new long[Zones.Count + 1], n = new long[Zones.Count + 1];
        for (int i = 0; i < zones.Length; i++)
        {
            int z = zones[i];
            if (z > 0)
            {
                sx[z] += i % Size;
                sy[z] += i / Size;
                n[z]++;
            }
        }
        double[] best = new double[Zones.Count + 1];
        Array.Fill(best, double.MaxValue);
        for (int i = 0; i < zones.Length; i++)
        {
            int z = zones[i];
            if (z == 0)
            {
                continue;
            }
            double dx = i % Size - (double)sx[z] / n[z], dy = i / Size - (double)sy[z] / n[z];
            double d = dx * dx + dy * dy;
            if (d < best[z])
            {
                best[z] = d;
                labels[z - 1] = (i % Size, i / Size);
            }
        }
        return labels;
    }

    /// <summary>
    /// A short stamp of the zones and their cells (FNV-1a, 64 bits, as hex): with <see cref="Stamp"/>, whether the
    /// drawing changed. Kept apart from <see cref="Stamp"/>, as zones make no other world.
    /// </summary>
    public string ZonesStamp()
    {
        ulong h = 14695981039346656037UL;
        foreach (var (text, icon, colour) in Zones)
        {
            h = (h ^ (ulong)icon) * 1099511628211UL;
            h = (h ^ (ulong)colour) * 1099511628211UL;
            foreach (char c in text)
            {
                h = (h ^ c) * 1099511628211UL;
            }
            // Apart from the next name: "a" "bc" is not "ab" "c".
            h = (h ^ 0xFFFF) * 1099511628211UL;
        }
        if (ZoneCells is { } zones && Zones.Count > 0)
        {
            foreach (byte z in zones)
            {
                h = (h ^ z) * 1099511628211UL;
            }
        }
        return h.ToString("x16", System.Globalization.CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// The zones as a world file keeps them (<see cref="DrawnLand.Encode"/>): only those with cells, numbered again
    /// from 1, and the cells so numbered; empty and null when none has a cell.
    /// </summary>
    internal ((int Icon, int Colour, int Column, int Row, string Text)[] Zones, byte[]? Cells) ZonesForFile()
    {
        var labels = ZoneLabels();
        byte[] renumber = new byte[Zones.Count + 1];
        var kept = new List<(int, int, int, int, string)>();
        for (int i = 0; i < Zones.Count; i++)
        {
            if (labels[i] is var (column, row))
            {
                kept.Add(((int)Zones[i].Icon, Zones[i].Colour, column, row, Zones[i].Text));
                renumber[i + 1] = (byte)kept.Count;
            }
        }
        if (kept.Count == 0)
        {
            return ([], null);
        }
        byte[] cells = new byte[Size * Size];
        for (int i = 0; i < cells.Length; i++)
        {
            cells[i] = renumber[ZoneCells![i]];
        }
        return ([.. kept], cells);
    }

    /// <summary>The zones a world file or a picture kept.</summary>
    internal void ZonesFromFile((int Icon, int Colour, int Column, int Row, string Text)[] zones, byte[]? cells)
    {
        Zones = [.. zones.Select(z => new Zone(z.Text, (NameIcon)z.Icon, z.Colour))];
        ZoneCells = zones.Length > 0 ? cells : null;
    }
}
