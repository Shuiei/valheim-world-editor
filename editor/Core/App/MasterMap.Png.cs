using DrawnWorlds;
using TerrainEditor.Save;

namespace TerrainEditor.App;

public sealed partial class MasterMap
{
    /// <summary>
    /// The fewest pixels across a picture opened as a master map or a heightmap may have: each is then about 78 m of the
    /// world (8 cells); a smaller one would turn into blocks too coarse for a coast or a river.
    /// </summary>
    public const int SmallestPicture = 256;

    /// <summary>Refuses a picture that is not square, or has fewer than <see cref="SmallestPicture"/> pixels across.</summary>
    /// <exception cref="InvalidDataException">Not square, or too small, with why for the player.</exception>
    internal static void CheckPicture(int width, int height)
    {
        if (width != height)
        {
            throw new InvalidDataException(Lang.T("masterMap.error.notSquare", width, height));
        }
        if (width < SmallestPicture)
        {
            throw new InvalidDataException(Lang.T("masterMap.error.tooSmall", width, SmallestPicture));
        }
    }

    /// <summary>How far (in RGB, straight-line) a pixel's colour may be from the legend's to count as it.</summary>
    public const int Tolerance = 48;

    /// <summary>A start pixel, among a picture's pixels snapped to the legend's kinds (no kind is this high).</summary>
    private const byte StartMark = 255;

    /// <summary>The first marker's pixel among the snapped pixels; each marker's is this plus its number.</summary>
    private const byte MarkerMark = 200;

    /// <summary>Whether a snapped pixel is a start's or a marker's (not ground).</summary>
    private static bool IsMark(byte snapped) => snapped >= MarkerMark;

    /// <summary>A picture read as a master map, with what the reading noticed.</summary>
    /// <param name="Map">The map.</param>
    /// <param name="Unknown">Pixels of a colour too far from every colour of the legend (each taken as the nearest).</param>
    /// <param name="FirstUnknown">The first such pixel (column, row of the picture read), or null.</param>
    /// <param name="Starts">How many starts were drawn far apart when more than one was (only the first is kept), else 0.</param>
    /// <param name="Twice">The markers drawn more than once far apart (only the first of each is kept).</param>
    public sealed record Reading(MasterMap Map, int Unknown, (int Column, int Row)? FirstUnknown, int Starts, IReadOnlyList<Marker>? Twice = null);

    /// <summary>
    /// The master map a PNG picture draws: square, <see cref="SmallestPicture"/> pixels across or more (scaled to
    /// <see cref="Size"/> by the nearest pixel), each
    /// pixel the legend's kind nearest its colour, the start colour's pixels the start point (the ground under it the
    /// kind most of the pixels round it are).
    /// </summary>
    /// <param name="png">The PNG file's bytes.</param>
    /// <exception cref="InvalidDataException">Not a PNG the reader takes (see <see cref="Png.ReadRgb"/>), not square, or too small.</exception>
    public static Reading Read(byte[] png)
    {
        var img = Png.ReadRgb(png);
        CheckPicture(img.Width, img.Height);
        // Each pixel of the picture snapped once (the start's pixels StartMark).
        int n = img.Width;
        byte[] snapped = new byte[n * n];
        int unknown = 0;
        (int, int)? firstUnknown = null;
        for (int i = 0; i < n * n; i++)
        {
            byte r = img.Rgb[i * 3], g = img.Rgb[i * 3 + 1], b = img.Rgb[i * 3 + 2];
            if (Distance2(r, g, b, StartColour.R, StartColour.G, StartColour.B) <= Tolerance * Tolerance)
            {
                snapped[i] = StartMark;
                continue;
            }
            if (MarkerNear(r, g, b) is { } marker)
            {
                snapped[i] = (byte)(MarkerMark + (int)marker);
                continue;
            }
            var (kind, d2) = Nearest(r, g, b);
            snapped[i] = (byte)kind;
            if (d2 > Tolerance * Tolerance)
            {
                unknown++;
                firstUnknown ??= (i % n, i / n);
            }
        }
        byte[] markGround = GroundUnderMarks(snapped, n);
        byte[] cells = new byte[Size * Size];
        for (int row = 0; row < Size; row++)
        {
            int sy = (int)((long)row * n / Size);
            for (int col = 0; col < Size; col++)
            {
                int sx = (int)((long)col * n / Size);
                byte c = snapped[sy * n + sx];
                cells[row * Size + col] = IsMark(c) ? markGround[sy * n + sx] : c;
            }
        }
        // Start pixels that touch are one start (drawn bigger than a pixel); groups apart are several.
        var (groups, middle) = Groups(snapped, n, StartMark);
        (int, int)? start = middle is var (mx, my) ? CellOfPixel(mx, my, n) : null;
        // A map the editor saved names the kind under its start (ToPng): that cell's own, not its neighbours'.
        if (start is var (scol, srow) && KindIn(img.Text?.GetValueOrDefault(StartKindNote)) is { } under)
        {
            cells[srow * Size + scol] = under;
        }
        var map = new MasterMap(cells, start);
        var twice = new List<Marker>();
        var underMarkers = MarkerKinds(img.Text?.GetValueOrDefault(MarkerKindsNote));
        foreach (var m in Markers)
        {
            var (count, at) = Groups(snapped, n, (byte)(MarkerMark + (int)m.Marker));
            if (at is not var (ax, ay))
            {
                continue;
            }
            var cell = CellOfPixel(ax, ay, n);
            map.Marked[m.Marker] = cell;
            if (count > 1)
            {
                twice.Add(m.Marker);
            }
            if (underMarkers.TryGetValue(m.Marker, out byte kind))
            {
                cells[cell.Row * Size + cell.Column] = kind;
            }
        }
        map.StartsDrawn = groups > 1 ? groups : 0;
        map.MarkedTwice.UnionWith(twice);
        ZonesIn(map, img.Text?.GetValueOrDefault(ZonesNote), img.Text?.GetValueOrDefault(ZoneCellsNote));
        return new Reading(map, unknown, firstUnknown, groups > 1 ? groups : 0, twice);
    }

    /// <summary>The map's cell a pixel's middle falls in, for a picture <paramref name="n"/> pixels across.</summary>
    private static (int Column, int Row) CellOfPixel(double x, double y, int n) => ((int)((x + 0.5) * Size / n), (int)((y + 0.5) * Size / n));

    /// <summary>A kind of the legend written as its number, or null.</summary>
    private static byte? KindIn(string? text) =>
        byte.TryParse(text, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out byte k) && k < Legend.Count ? k : null;

    /// <summary>The marker a colour is (within <see cref="Tolerance"/> of its colour), or null.</summary>
    private static Marker? MarkerNear(byte r, byte g, byte b)
    {
        foreach (var m in Markers)
        {
            if (Distance2(r, g, b, m.R, m.G, m.B) <= Tolerance * Tolerance)
            {
                return m.Marker;
            }
        }
        return null;
    }

    /// <summary>
    /// The groups of touching pixels of a mark, a start's or a marker's (sideways, up and down or across a corner),
    /// counted up to 100 (plenty to say there are too many), and the middle of the first one (in the picture's pixels),
    /// or null when there is none.
    /// </summary>
    private static (int Groups, (double X, double Y)? First) Groups(byte[] snapped, int n, byte mark)
    {
        bool[] seen = new bool[snapped.Length];
        int groups = 0;
        (double, double)? first = null;
        var todo = new Stack<int>();
        for (int i = 0; i < snapped.Length && groups < 100; i++)
        {
            if (snapped[i] != mark || seen[i])
            {
                continue;
            }
            groups++;
            long sumX = 0, sumY = 0, count = 0;
            seen[i] = true;
            todo.Push(i);
            while (todo.Count > 0)
            {
                int p = todo.Pop();
                int x = p % n, y = p / n;
                (sumX, sumY, count) = (sumX + x, sumY + y, count + 1);
                for (int dy = -1; dy <= 1; dy++)
                {
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int nx = x + dx, ny = y + dy;
                        if (nx >= 0 && ny >= 0 && nx < n && ny < n && snapped[ny * n + nx] == mark && !seen[ny * n + nx])
                        {
                            seen[ny * n + nx] = true;
                            todo.Push(ny * n + nx);
                        }
                    }
                }
            }
            first ??= ((double)sumX / count, (double)sumY / count);
        }
        return (groups, first);
    }

    /// <summary>
    /// The ground under each start's or marker's pixel: for each group of such pixels that touch (across a corner too),
    /// the kind most of the pixels touching the group are, so a mark drawn big takes the ground round all of it; the
    /// Meadows for a group nothing else touches. One pass over the picture.
    /// </summary>
    private static byte[] GroundUnderMarks(byte[] snapped, int n)
    {
        byte[] under = new byte[snapped.Length];
        bool[] seen = new bool[snapped.Length];
        int[] votes = new int[Legend.Count];
        var group = new List<int>();
        var todo = new Stack<int>();
        for (int i = 0; i < snapped.Length; i++)
        {
            if (!IsMark(snapped[i]) || seen[i])
            {
                continue;
            }
            Array.Clear(votes);
            group.Clear();
            seen[i] = true;
            todo.Push(i);
            while (todo.Count > 0)
            {
                int p = todo.Pop();
                group.Add(p);
                int x = p % n, y = p / n;
                for (int dy = -1; dy <= 1; dy++)
                {
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int nx = x + dx, ny = y + dy;
                        if ((dx == 0 && dy == 0) || nx < 0 || ny < 0 || nx >= n || ny >= n)
                        {
                            continue;
                        }
                        int q = ny * n + nx;
                        if (!IsMark(snapped[q]))
                        {
                            // A ground pixel touching the group (counted once per mark pixel it touches).
                            votes[snapped[q]]++;
                        }
                        else if (!seen[q])
                        {
                            seen[q] = true;
                            todo.Push(q);
                        }
                    }
                }
            }
            int best = -1;
            for (int k = 0; k < votes.Length; k++)
            {
                if (votes[k] > 0 && (best < 0 || votes[k] > votes[best]))
                {
                    best = k;
                }
            }
            byte kind = best >= 0 ? (byte)best : (byte)Kind.Meadows;
            foreach (int p in group)
            {
                under[p] = kind;
            }
        }
        return under;
    }

    /// <summary>The legend's kind nearest a colour, and how far (squared) it is.</summary>
    public static (Kind Kind, int Distance2) Nearest(byte r, byte g, byte b)
    {
        Kind best = Kind.Meadows;
        int bestD = int.MaxValue;
        foreach (var e in Legend)
        {
            int d = Distance2(r, g, b, e.R, e.G, e.B);
            if (d < bestD)
            {
                (best, bestD) = (e.Kind, d);
            }
        }
        return (best, bestD);
    }

    /// <summary>The squared straight-line distance between two colours.</summary>
    private static int Distance2(int r, int g, int b, int r2, int g2, int b2) => (r - r2) * (r - r2) + (g - g2) * (g - g2) + (b - b2) * (b - b2);

    /// <summary>
    /// The map as an RGBA picture, each cell its kind's colour, the start's cell the start colour, each marker's cell its
    /// colour (<see cref="MarkCells"/>: marks sharing a cell apart).
    /// </summary>
    public byte[] Rgba()
    {
        byte[] rgba = new byte[Size * Size * 4];
        for (int i = 0; i < Cells.Length; i++)
        {
            var e = Legend[Cells[i]];
            rgba[i * 4] = e.R;
            rgba[i * 4 + 1] = e.G;
            rgba[i * 4 + 2] = e.B;
            rgba[i * 4 + 3] = 255;
        }
        var (start, markers) = MarkCells();
        if (start is { } s)
        {
            int i = s.Row * Size + s.Column;
            rgba[i * 4] = StartColour.R;
            rgba[i * 4 + 1] = StartColour.G;
            rgba[i * 4 + 2] = StartColour.B;
        }
        foreach (var (marker, (column, row)) in markers)
        {
            var m = Markers[(int)marker];
            int i = row * Size + column;
            rgba[i * 4] = m.R;
            rgba[i * 4 + 1] = m.G;
            rgba[i * 4 + 2] = m.B;
        }
        return rgba;
    }

    /// <summary>
    /// The cells a picture puts the start and the markers on: their own, but a mark on a cell an earlier one took (the
    /// start first, then the markers in order) on the nearest free cell round it, a cell away, so that no mark hides
    /// another in the picture.
    /// </summary>
    private ((int Column, int Row)? Start, List<(Marker Marker, (int Column, int Row) Cell)> Markers) MarkCells()
    {
        var taken = new HashSet<(int, int)>();
        if (Start is { } s)
        {
            taken.Add(s);
        }
        var markers = new List<(Marker, (int, int))>();
        foreach (var (marker, cell) in Marked)
        {
            var at = taken.Contains(cell) ? FreeCellRound(cell, taken) : cell;
            taken.Add(at);
            markers.Add((marker, at));
        }
        return (Start, markers);
    }

    /// <summary>The nearest cell round <paramref name="cell"/> that is in the map and not <paramref name="taken"/>.</summary>
    private static (int Column, int Row) FreeCellRound((int Column, int Row) cell, HashSet<(int, int)> taken)
    {
        for (int r = 1; r < Size; r++)
        {
            for (int dy = -r; dy <= r; dy++)
            {
                for (int dx = -r; dx <= r; dx++)
                {
                    var c = (cell.Column + dx, cell.Row + dy);
                    if ((Math.Abs(dx) == r || Math.Abs(dy) == r) && c.Item1 >= 0 && c.Item2 >= 0 && c.Item1 < Size && c.Item2 < Size && !taken.Contains(c))
                    {
                        return c;
                    }
                }
            }
        }
        throw new InvalidOperationException("No free cell left in the map for a mark.");
    }

    /// <summary>The tEXt note naming the kind under the start (its number in the legend), which its pixel hides.</summary>
    internal const string StartKindNote = "vwe-start-kind";

    /// <summary>
    /// The tEXt note naming the kind under each marker, which its pixel hides: "marker:kind" pairs, by their numbers,
    /// apart by commas ("0:1,7:1").
    /// </summary>
    internal const string MarkerKindsNote = "vwe-marker-kinds";

    /// <summary>The map as a PNG picture (<see cref="Read"/> reads it back the same, the kinds under the start and the markers in notes).</summary>
    public byte[] ToPng()
    {
        var notes = new Dictionary<string, string>();
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        var (start, markers) = MarkCells();
        if (start is { } s)
        {
            notes[StartKindNote] = Cells[s.Row * Size + s.Column].ToString(inv);
        }
        if (Zones.Count > 0)
        {
            notes[ZonesNote] = string.Join(",", Zones.Select(z => ((int)z.Icon).ToString(inv) + ":" + z.Colour.ToString("X6", inv) + ":"
                + Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(z.Text))));
            notes[ZoneCellsNote] = Convert.ToBase64String(DrawnLand.Pack(ZoneCells ?? new byte[Size * Size]));
        }
        if (markers.Count > 0)
        {
            notes[MarkerKindsNote] = string.Join(",", markers.Select(m => ((int)m.Marker).ToString(inv) + ":" + Cells[m.Cell.Row * Size + m.Cell.Column].ToString(inv)));
        }
        return Png.WriteRgba8(Size, Size, Rgba(), notes.Count > 0 ? notes : null);
    }

    /// <summary>
    /// The tEXt note keeping the zones, which a picture's colours cannot: "icon:RRGGBB:name" for each, apart by commas,
    /// the name's UTF-8 bytes in base64 (a tEXt note is Latin-1).
    /// </summary>
    internal const string ZonesNote = "vwe-zones";

    /// <summary>The tEXt note keeping each cell's zone: the bytes of <see cref="ZoneCells"/> deflated, in base64.</summary>
    internal const string ZoneCellsNote = "vwe-zone-cells";

    /// <summary>
    /// Gives a map the zones its picture's notes keep (<see cref="ZonesNote"/>, <see cref="ZoneCellsNote"/>). Notes it
    /// cannot read, whole, leave it without zones: a zone's cells mean nothing without the zones' list.
    /// </summary>
    private static void ZonesIn(MasterMap map, string? note, string? cellsNote)
    {
        var zones = new List<(int Icon, int Colour, int Column, int Row, string Text)>();
        foreach (string entry in (note ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            if (zones.Count >= DrawnLand.MaxZones || ZoneEntry(entry) is not { } zone)
            {
                return;
            }
            zones.Add(zone);
        }
        if (zones.Count > 0 && cellsNote != null && ZoneCellsIn(cellsNote, zones.Count) is { } cells)
        {
            map.ZonesFromFile([.. zones], cells);
        }
    }

    /// <summary>A zone as the zones' note keeps it (<c>icon:colour in hex:name in base64 UTF-8</c>), or null when it is not one.</summary>
    private static (int Icon, int Colour, int Column, int Row, string Text)? ZoneEntry(string entry)
    {
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        string[] parts = entry.Split(':');
        if (parts.Length != 3
            || !int.TryParse(parts[0], System.Globalization.NumberStyles.None, inv, out int icon) || icon >= DrawnLand.NameIconPins.Length
            || !int.TryParse(parts[1], System.Globalization.NumberStyles.AllowHexSpecifier, inv, out int colour) || colour is < 0 or > 0xFFFFFF)
        {
            return null;
        }
        byte[] bytes = new byte[parts[2].Length];
        if (!Convert.TryFromBase64String(parts[2], bytes, out int length))
        {
            return null;
        }
        string text = System.Text.Encoding.UTF8.GetString(bytes, 0, length);
        return DrawnLand.IsName(text) ? (icon, colour, 0, 0, text) : null;
    }

    /// <summary>Each cell's zone, as the zone cells' note keeps it, or null when it cannot be read or names a zone past the count.</summary>
    private static byte[]? ZoneCellsIn(string cellsNote, int count)
    {
        byte[] cells;
        try
        {
            cells = DrawnLand.Unpack(Convert.FromBase64String(cellsNote), Size * Size);
        }
        catch (Exception ex) when (ex is FormatException or InvalidDataException)
        {
            Log.Caught(ex, "reading a master map's zone cells");
            return null;
        }
        return Array.FindIndex(cells, c => c > count) < 0 ? cells : null;
    }

    /// <summary>The kinds under the markers a note names (<see cref="MarkerKindsNote"/>); a pair it cannot read is left out.</summary>
    private static Dictionary<Marker, byte> MarkerKinds(string? note)
    {
        var kinds = new Dictionary<Marker, byte>();
        foreach (string pair in (note ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            string[] parts = pair.Split(':');
            if (parts.Length == 2 && int.TryParse(parts[0], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int m)
                && m < Markers.Count && KindIn(parts[1]) is { } kind)
            {
                kinds[(Marker)m] = kind;
            }
        }
        return kinds;
    }
}
