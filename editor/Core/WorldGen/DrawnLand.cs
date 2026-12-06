// Shared by the editor (ValheimWorldEditor.Core) and the game's mod (editor/plugin/DrawnWorlds), which compiles this
// very file: both must work out the same land from the same map, to the bit, or the ground the editor shows and edits
// would not be the ground the game makes. So it holds nothing of either (no Unity, no editor types), works in double
// (whose + - * / and square root give the same bits on .NET and on the game's Mono) and rounds to float only where it
// stores a value, and takes the game's noise as a function the caller gives (Unity's Mathf.PerlinNoise, which the
// editor matches).
using System.IO.Compression;
using System.Text;

namespace DrawnWorlds;

/// <summary>
/// The land a master map draws: each cell's kind of ground (the legend's order: Meadows 0, Black Forest 1, Swamp 2,
/// Mountain 3, Plains 4, Mistlands 5, Ashlands 6, Deep North 7, River 8, Lake 9, Sea 10, Deep sea 11), turned into
/// the continents' height (the game's GetBaseHeight, in its units: the sea's surface at 0.15) and the kind whose
/// biome each point is in. Distance fields over the cells give each kind its height (coasts rising from the sea,
/// foothills rising to the mountains, mountains higher the further in, the sea deeper the further out), then a light
/// blur; a river or a lake takes the kind of its banks for its biome.
/// </summary>
public sealed class DrawnLand
{
    /// <summary>Cells on a side of every master map.</summary>
    public const int Size = 2048;

    /// <summary>Half the square a map covers, metres (the game's world radius).</summary>
    public const double Half = 10000.0;

    /// <summary>The kinds the land reads.</summary>
    public const byte Meadows = 0, BlackForest = 1, Swamp = 2, Mountain = 3, Plains = 4, Mistlands = 5, AshLands = 6,
        DeepNorth = 7, River = 8, Lake = 9, Sea = 10, DeepSea = 11, Kinds = 12;

    /// <summary>The continents' height at the coast (just under the game's waterline, 0.15).</summary>
    private const double Coast = 0.13;

    /// <summary>The continents' height along a river or a lake (just over the game's waterline, 0.15).</summary>
    private const double Bank = 0.17;

    /// <summary>
    /// The lowest continents of land painted over a heightmap: enough over the waterline (0.15) that the game's hills and
    /// grain, which go down as well as up, never take it under the water.
    /// </summary>
    private const double PaintedLand = 0.21;

    /// <summary>
    /// The continents' height where the mountains begin (the game's Mountain threshold): land drawn of another kind
    /// over it, from a heightmap, is as high as the game's mountains without being Mountain.
    /// </summary>
    public const double MountainFoot = 0.4;

    /// <summary>Metres a cell.</summary>
    private const double Cell = 2.0 * Half / Size;

    /// <summary>The continents' height at each cell's middle.</summary>
    private readonly float[] _land;

    /// <summary>The kind whose biome each cell is in (a river's or a lake's: its banks').</summary>
    private readonly byte[] _biome;

    /// <summary>The noise the biomes' edges wander by (Unity's Mathf.PerlinNoise).</summary>
    private readonly Func<float, float, float> _noise;

    /// <summary>The land of a map's cells.</summary>
    /// <param name="cells"><see cref="Size"/> × <see cref="Size"/> kinds, row by row from the north, west first.</param>
    /// <param name="noise">Unity's Mathf.PerlinNoise (or the editor's copy of it).</param>
    public DrawnLand(byte[] cells, Func<float, float, float> noise)
        : this(cells, null, noise)
    {
    }

    /// <summary>
    /// The land of a map's cells, with the heights of a heightmap when there are some: each cell's continents are then
    /// the heightmap's, held to what its kind needs (painted land above the water, mountains at the game's mountain
    /// height or above, painted water below the land's own water).
    /// </summary>
    /// <param name="cells"><see cref="Size"/> × <see cref="Size"/> kinds, row by row from the north, west first.</param>
    /// <param name="heights">The continents at each cell (<see cref="HeightOf"/>), or null.</param>
    /// <param name="noise">Unity's Mathf.PerlinNoise (or the editor's copy of it).</param>
    public DrawnLand(byte[] cells, ushort[]? heights, Func<float, float, float> noise)
    {
        if (heights != null && heights.Length != Size * Size)
        {
            throw new ArgumentException("a master map's heights are " + Size + " × " + Size, nameof(heights));
        }
        if (cells.Length != Size * Size)
        {
            throw new ArgumentException("a master map has " + Size + " × " + Size + " cells", nameof(cells));
        }
        _noise = noise;
        int count = Size * Size;
        // Distances, in cells: from land to the nearest sea and to the nearest river or lake, from water to the nearest
        // land (and which), from the foot of the mountains and from inside them to their edge, and from the deep sea to
        // shallower water.
        float[] toSea = Distances(cells, k => k is Sea or DeepSea, out _);
        float[] toInland = Distances(cells, k => k is River or Lake, out _);
        float[] toLand = Distances(cells, k => k < River, out int[] nearestLand);
        float[] toMountain = Distances(cells, k => k == Mountain, out _);
        float[] toLowland = Distances(cells, k => k != Mountain, out _);
        float[] toShallow = Distances(cells, k => k != DeepSea, out _);
        float[] raw = new float[count];
        _biome = new byte[count];
        for (int i = 0; i < count; i++)
        {
            byte k = cells[i];
            double v;
            if (k == Mountain)
            {
                v = MountainFoot + 0.35 * Ease(toLowland[i] * Cell / 2000.0);
            }
            else if (k < River)
            {
                // Down to the sea over 500 m; along rivers and lakes only over the last 150 m, and to just above the
                // water (their banks stay dry, the land round them as high as it is elsewhere).
                v = Coast + (Inland(k) - Coast) * Ease(toSea[i] * Cell / 500.0);
                v = Math.Min(v, Bank + (v - Bank) * Ease(toInland[i] * Cell / 150.0));
                double foothills = 1.0 - Ease(toMountain[i] * Cell / 800.0);
                if (v < MountainFoot)
                {
                    v += (MountainFoot - v) * foothills * foothills;
                }
            }
            else if (k == Sea)
            {
                v = Coast + (-0.02 - Coast) * Ease(toLand[i] * Cell / 500.0);
            }
            else if (k == DeepSea)
            {
                double shallow = Coast + (-0.02 - Coast) * Ease(toLand[i] * Cell / 500.0);
                v = shallow + (-0.25 - shallow) * Ease(toShallow[i] * Cell / 1500.0);
            }
            else if (k == Lake)
            {
                v = 0.12 + (0.0 - 0.12) * Ease(toLand[i] * Cell / 200.0);
            }
            else
            {
                v = 0.03;
            }
            if (heights != null)
            {
                double h = ContinentOf(heights[i]);
                v = k == Mountain ? Math.Max(h, MountainFoot + 0.01)
                    : k < River ? Math.Max(h, PaintedLand)
                    : Math.Min(h, v);
            }
            raw[i] = (float)v;
            // A river or lake is in its banks' biome; with no land drawn at all, in the sea's.
            _biome[i] = k is River or Lake ? cells[nearestLand[i]] is var bank && bank < River ? bank : Sea : k;
        }
        // Softened (two passes of a 5-cell box, about 50 m), the rivers and lakes kept as deep as drawn.
        _land = Blur(Blur(raw, 2), 2);
        for (int i = 0; i < count; i++)
        {
            if (cells[i] is River or Lake && raw[i] < _land[i])
            {
                _land[i] = raw[i];
            }
        }
    }

    /// <summary>The continents' height a land kind rises to inland, past the coast.</summary>
    private static double Inland(byte kind) => kind switch
    {
        BlackForest => 0.30,
        Swamp => 0.16, // the game keeps its ground at the waterline whatever the continents
        Plains => 0.22, // flat
        Mistlands => 0.26, // its peaks rise from there
        AshLands => 0.22,
        DeepNorth => 0.16, // the game raises it by 0.1
        _ => 0.24,
    };

    /// <summary>The lowest and highest continents a height keeps (the game's sea floor to far above its peaks).</summary>
    private const double LowestHeight = -0.5, HighestHeight = 1.5;

    /// <summary>A continents' height kept as a heightmap's cell (16 bits from <see cref="LowestHeight"/> to <see cref="HighestHeight"/>).</summary>
    public static ushort HeightOf(double continent)
    {
        double t = (continent - LowestHeight) / (HighestHeight - LowestHeight);
        return (ushort)Math.Round(Math.Max(0.0, Math.Min(1.0, t)) * 65535.0);
    }

    /// <summary>The continents' height a heightmap's cell keeps.</summary>
    public static double ContinentOf(ushort height) => LowestHeight + height * ((HighestHeight - LowestHeight) / 65535.0);

    /// <summary>0 to 1, eased at both ends (smoothstep), held to 0..1.</summary>
    private static double Ease(double t)
    {
        t = t < 0.0 ? 0.0 : t > 1.0 ? 1.0 : t;
        return t * t * (3.0 - 2.0 * t);
    }

    /// <summary>
    /// The continents' height at a point (the game's GetBaseHeight inside the world; the caller sinks it past the
    /// edge): between the four nearest cells' middles. Past the picture (a world wider than the drawing reaches) the
    /// edge's height goes down to the deep sea over 1 km.
    /// </summary>
    /// <param name="x">World x (east).</param>
    /// <param name="z">World z (north).</param>
    public float Continent(float x, float z)
    {
        double fx = ((double)x + Half) / Cell - 0.5, fy = (Half - (double)z) / Cell - 0.5;
        fx = fx < 0.0 ? 0.0 : fx > Size - 1 ? Size - 1 : fx;
        fy = fy < 0.0 ? 0.0 : fy > Size - 1 ? Size - 1 : fy;
        int x0 = (int)fx, y0 = (int)fy;
        int x1 = x0 + 1 < Size ? x0 + 1 : x0, y1 = y0 + 1 < Size ? y0 + 1 : y0;
        double tx = fx - x0, ty = fy - y0;
        double a = _land[y0 * Size + x0], b = _land[y0 * Size + x1], c = _land[y1 * Size + x0], d = _land[y1 * Size + x1];
        double top = a + (b - a) * tx, bottom = c + (d - c) * tx;
        double h = top + (bottom - top) * ty;
        double ax = x < 0f ? -(double)x : x, az = z < 0f ? -(double)z : z;
        double past = (ax > az ? ax : az) - Half;
        if (past > 0.0)
        {
            h += (-0.25 - h) * Ease(past / 1000.0);
        }
        return (float)h;
    }

    /// <summary>
    /// The kind whose biome a point is in: its cell's, read a little off the point (by up to 12 m, by noise) so that
    /// the edges between biomes wander instead of following the cells' steps. Past the picture: the sea.
    /// </summary>
    /// <param name="x">World x (east).</param>
    /// <param name="z">World z (north).</param>
    public byte BiomeKind(float x, float z)
    {
        if (x > Half || x < -Half || z > Half || z < -Half)
        {
            return Sea;
        }
        double nx = _noise((float)((double)x * 0.02 + 731.0), (float)((double)z * 0.02 + 113.0));
        double nz = _noise((float)((double)x * 0.02 + 257.0), (float)((double)z * 0.02 + 919.0));
        double wx = (double)x + (nx - 0.5) * 24.0, wz = (double)z + (nz - 0.5) * 24.0;
        int col = (int)Math.Floor((wx + Half) / Cell), row = (int)Math.Floor((Half - wz) / Cell);
        col = col < 0 ? 0 : col >= Size ? Size - 1 : col;
        row = row < 0 ? 0 : row >= Size ? Size - 1 : row;
        return _biome[row * Size + col];
    }

    /// <summary>
    /// The straight-line distance (in cells) from each cell to the nearest cell that <paramref name="feature"/> holds
    /// for (0 on those), and which that cell is: the exact Euclidean distance transform, by columns then by rows
    /// (Felzenszwalb and Huttenlocher's lower envelope of parabolas). Far when no cell is a feature.
    /// </summary>
    private static float[] Distances(byte[] cells, Func<byte, bool> feature, out int[] nearest)
    {
        const double Far = 1e12;
        int n = Size, count = n * n;
        double[] d2 = new double[count];
        nearest = new int[count];
        bool[] isFeature = new bool[256];
        for (int k = 0; k < 256; k++)
        {
            isFeature[k] = feature((byte)k);
        }
        for (int i = 0; i < count; i++)
        {
            d2[i] = isFeature[cells[i]] ? 0.0 : Far;
            nearest[i] = i;
        }
        double[] f = new double[n], outD = new double[n], z = new double[n + 1];
        int[] fIdx = new int[n], outIdx = new int[n], v = new int[n];
        for (int x = 0; x < n; x++)
        {
            for (int y = 0; y < n; y++)
            {
                f[y] = d2[y * n + x];
                fIdx[y] = nearest[y * n + x];
            }
            Envelope(f, fIdx, n, outD, outIdx, v, z);
            for (int y = 0; y < n; y++)
            {
                d2[y * n + x] = outD[y];
                nearest[y * n + x] = outIdx[y];
            }
        }
        for (int y = 0; y < n; y++)
        {
            Array.Copy(d2, y * n, f, 0, n);
            Array.Copy(nearest, y * n, fIdx, 0, n);
            Envelope(f, fIdx, n, outD, outIdx, v, z);
            Array.Copy(outD, 0, d2, y * n, n);
            Array.Copy(outIdx, 0, nearest, y * n, n);
        }
        float[] d = new float[count];
        for (int i = 0; i < count; i++)
        {
            d[i] = d2[i] >= Far ? (float)Far : (float)Math.Sqrt(d2[i]);
        }
        return d;
    }

    /// <summary>One line of the distance transform: out[q] = min over p of (q - p)² + f[p], and the feature p carried.</summary>
    private static void Envelope(double[] f, int[] fIdx, int n, double[] outD, int[] outIdx, int[] v, double[] z)
    {
        const double Far = 1e12;
        int k = -1;
        for (int q = 0; q < n; q++)
        {
            if (f[q] >= Far)
            {
                continue;
            }
            double s = 0.0;
            while (k >= 0)
            {
                int p = v[k];
                s = (f[q] + (double)q * q - (f[p] + (double)p * p)) / (2.0 * (q - p));
                if (s > z[k])
                {
                    break;
                }
                k--;
            }
            k++;
            v[k] = q;
            z[k] = k == 0 ? double.NegativeInfinity : s;
            z[k + 1] = double.PositiveInfinity;
        }
        if (k < 0)
        {
            for (int q = 0; q < n; q++)
            {
                outD[q] = Far;
                outIdx[q] = fIdx[q];
            }
            return;
        }
        int j = 0;
        for (int q = 0; q < n; q++)
        {
            while (z[j + 1] < q)
            {
                j++;
            }
            int p = v[j];
            outD[q] = (double)(q - p) * (q - p) + f[p];
            outIdx[q] = fIdx[p];
        }
    }

    /// <summary>A box blur of radius <paramref name="r"/> cells, across then down (held at the picture's edges).</summary>
    private static float[] Blur(float[] src, int r)
    {
        int n = Size;
        float[] across = new float[src.Length], down = new float[src.Length];
        double w = 1.0 / (2 * r + 1);
        for (int y = 0; y < n; y++)
        {
            for (int x = 0; x < n; x++)
            {
                double sum = 0.0;
                for (int d = -r; d <= r; d++)
                {
                    int xx = x + d < 0 ? 0 : x + d >= n ? n - 1 : x + d;
                    sum += src[y * n + xx];
                }
                across[y * n + x] = (float)(sum * w);
            }
        }
        for (int y = 0; y < n; y++)
        {
            for (int x = 0; x < n; x++)
            {
                double sum = 0.0;
                for (int d = -r; d <= r; d++)
                {
                    int yy = y + d < 0 ? 0 : y + d >= n ? n - 1 : y + d;
                    sum += across[yy * n + x];
                }
                down[y * n + x] = (float)(sum * w);
            }
        }
        return down;
    }

    // ---- The map as a world file keeps it.

    /// <summary>
    /// The newest version of how a map is kept in a world file (<see cref="Encode"/>): 1 has no heights, 2 has heights,
    /// 3 has its heights or not and the places marked (written only when some are, so that a map without any stays
    /// readable by a mod of before them), 4 has those and the zones (written only when it has some).
    /// </summary>
    public const int FormatVersion = 4;

    /// <summary>The most zones a map keeps (a cell holds its zone's number, 1 up; 0 is none).</summary>
    public const int MaxZones = 100;

    /// <summary>
    /// The icons a zone's name may show beside it on the game's map: none (-1), then the game's own pin icons as the game numbers
    /// them (its Minimap.PinType): the fire, the house, the hammer, the dot and the portal. A file keeps a name's icon as
    /// its place here.
    /// </summary>
    public static readonly int[] NameIconPins = [-1, 0, 1, 2, 3, 6];

    /// <summary>The longest a name is, in characters.</summary>
    public const int MaxNameLength = 40;

    /// <summary>
    /// Whether a text can be a zone's name: 1 to <see cref="MaxNameLength"/> characters, no control character, no space
    /// at either end.
    /// </summary>
    public static bool IsName(string? text)
    {
        if (string.IsNullOrEmpty(text) || text!.Length > MaxNameLength || text.Trim().Length != text.Length)
        {
            return false;
        }
        foreach (char c in text)
        {
            if (char.IsControl(c))
            {
                return false;
            }
        }
        return true;
    }

    /// <summary>
    /// The places a map may mark, each to lay out once at its marker: the game's location kinds (prefabs), numbered in a
    /// world file by their place here. Bosses' altars, then traders.
    /// </summary>
    public static readonly string[] MarkerPrefabs =
    [
        "Eikthyrnir", "GDKing", "Bonemass", "Dragonqueen", "GoblinKing", "Mistlands_DvergrBossEntrance1", "FaderLocation",
        "Vendor_BlackForest", "Hildir_camp", "BogWitch_Camp",
    ];

    /// <summary>
    /// A map as a world file keeps it: the format's version, the side, the start cell (column, row; -1, -1 for none),
    /// the cells deflated (a drawing of large areas of one kind shrinks to a few dozen KB), then the heights deflated
    /// (two bytes a cell, low first): always in version 2, after a 1 (or a 0 for none) in version 3. Version 3 ends with
    /// the markers: their count, then each one's place in <see cref="MarkerPrefabs"/>, column and row. Version 4 has
    /// version 3's, then the zones: their count, then each one's icon (its place in <see cref="NameIconPins"/>), colour
    /// (0xRRGGBB), the cell its name is written at (column, row) and its name (its UTF-8 bytes after their count); then
    /// the cells' zones deflated (one byte a cell: its zone's number, 1 up, or 0 for none).
    /// </summary>
    /// <exception cref="ArgumentException">More than <see cref="MaxZones"/> zones, one of no name (<see cref="IsName"/>), icon or colour or named off the map, or zone cells not one map's or naming no zone.</exception>
    public static byte[] Encode(byte[] cells, int startColumn, int startRow, ushort[]? heights = null, (int Kind, int Column, int Row)[]? markers = null, (int Icon, int Colour, int Column, int Row, string Text)[]? zones = null, byte[]? zoneCells = null)
    {
        bool zoned = zones != null && zones.Length > 0;
        if (zoned)
        {
            CheckZones(zones!, zoneCells);
        }
        bool marked = zoned || (markers != null && markers.Length > 0);
        using var o = new MemoryStream();
        using var w = new BinaryWriter(o);
        w.Write(zoned ? 4 : marked ? 3 : heights == null ? 1 : 2);
        w.Write(Size);
        w.Write(startColumn);
        w.Write(startRow);
        WriteDeflated(w, cells);
        if (marked)
        {
            w.Write(heights == null ? 0 : 1);
        }
        if (heights != null)
        {
            WriteHeights(w, heights);
        }
        if (marked)
        {
            WriteMarkers(w, markers ?? []);
        }
        if (zoned)
        {
            WriteZones(w, zones!, zoneCells!);
        }
        w.Flush();
        return o.ToArray();
    }

    /// <summary>Refuses zones a drawn world cannot keep, or zone cells that are not one map's or name no zone.</summary>
    /// <exception cref="ArgumentException">Too many zones, one of no name, icon or colour or named off the map, or bad cells.</exception>
    private static void CheckZones((int Icon, int Colour, int Column, int Row, string Text)[] zones, byte[]? zoneCells)
    {
        if (zones.Length > MaxZones)
        {
            throw new ArgumentException("a drawn world keeps at most " + MaxZones + " zones", nameof(zones));
        }
        if (Array.FindIndex(zones, z => !IsZone(z.Icon, z.Colour, z.Column, z.Row, z.Text)) is int bad and >= 0)
        {
            throw new ArgumentException("zone " + bad + " has no name, icon or colour, or is named off the map", nameof(zones));
        }
        if (zoneCells == null || zoneCells.Length != Size * Size || Array.FindIndex(zoneCells, c => c > zones.Length) >= 0)
        {
            throw new ArgumentException("the zone cells are not one map's, or name a zone there is not", nameof(zoneCells));
        }
    }

    /// <summary>Whether a zone has a name, one of the icons, a colour (0xRRGGBB) and its name on the map.</summary>
    private static bool IsZone(int icon, int colour, int column, int row, string text) =>
        IsName(text) && OnMap(column, row) && icon >= 0 && icon < NameIconPins.Length && colour is >= 0 and <= 0xFFFFFF;

    /// <summary>Writes bytes deflated, after their deflated length.</summary>
    private static void WriteDeflated(BinaryWriter w, byte[] bytes)
    {
        byte[] packed = Deflate(bytes);
        w.Write(packed.Length);
        w.Write(packed);
    }

    /// <summary>Writes the heights, two bytes each (low first), deflated.</summary>
    private static void WriteHeights(BinaryWriter w, ushort[] heights)
    {
        byte[] bytes = new byte[heights.Length * 2];
        for (int i = 0; i < heights.Length; i++)
        {
            bytes[2 * i] = (byte)heights[i];
            bytes[2 * i + 1] = (byte)(heights[i] >> 8);
        }
        WriteDeflated(w, bytes);
    }

    /// <summary>Writes the markers' count, then each one's kind, column and row.</summary>
    private static void WriteMarkers(BinaryWriter w, (int Kind, int Column, int Row)[] markers)
    {
        w.Write(markers.Length);
        foreach (var (kind, column, row) in markers)
        {
            w.Write(kind);
            w.Write(column);
            w.Write(row);
        }
    }

    /// <summary>Writes the zones' count, each one's icon, colour, label cell and UTF-8 name, then the zone cells deflated.</summary>
    private static void WriteZones(BinaryWriter w, (int Icon, int Colour, int Column, int Row, string Text)[] zones, byte[] zoneCells)
    {
        w.Write(zones.Length);
        foreach (var (icon, colour, column, row, text) in zones)
        {
            w.Write(icon);
            w.Write(colour);
            w.Write(column);
            w.Write(row);
            byte[] bytes = Encoding.UTF8.GetBytes(text);
            w.Write(bytes.Length);
            w.Write(bytes);
        }
        WriteDeflated(w, zoneCells);
    }

    /// <summary>
    /// A map kept by <see cref="Encode"/>: its cells, its start cell (-1, -1 for none), its heights (or null) and its
    /// markers (none before version 3).
    /// </summary>
    /// <exception cref="InvalidDataException">A newer format, another size, a start or a marker off the map, a marker of no place or twice, data cut short or too long, or a cell that is no kind.</exception>
    public static byte[] Decode(byte[] kept, out int startColumn, out int startRow, out ushort[]? heights, out (int Kind, int Column, int Row)[] markers) =>
        Decode(kept, out startColumn, out startRow, out heights, out markers, out _, out _);

    /// <summary>The same, with the map's zones and each cell's zone (none, and null, before version 4).</summary>
    /// <exception cref="InvalidDataException">As the others, or too many zones, one of no name, icon or colour or named off the map, or a cell of a zone there is not.</exception>
    public static byte[] Decode(byte[] kept, out int startColumn, out int startRow, out ushort[]? heights, out (int Kind, int Column, int Row)[] markers, out (int Icon, int Colour, int Column, int Row, string Text)[] zones, out byte[]? zoneCells)
    {
        using var r = new BinaryReader(new MemoryStream(kept));
        int version = Header(r, kept.Length, out startColumn, out startRow);
        byte[] cells = Inflate(Packed(r), Size * Size);
        if (Array.FindIndex(cells, c => c >= Kinds) >= 0)
        {
            throw new InvalidDataException("the drawn world's map has a cell of no kind");
        }
        heights = HasHeights(r, version) ? Heights(r) : null;
        markers = version >= 3 ? Markers(r) : [];
        zones = version >= 4 ? Zones(r) : [];
        zoneCells = version >= 4 ? ZoneCells(r, zones.Length) : null;
        return cells;
    }

    /// <summary>
    /// Reads a kept map's header: its format (returned), its size and its start (-1, -1 for none), up to the cells.
    /// </summary>
    /// <exception cref="InvalidDataException">Cut short, a newer format, another size or a start off the map.</exception>
    private static int Header(BinaryReader r, int length, out int startColumn, out int startRow)
    {
        if (length < 4)
        {
            throw new InvalidDataException("the drawn world's map is cut short");
        }
        int version = r.ReadInt32();
        if (version is < 1 or > FormatVersion)
        {
            throw new InvalidDataException("the drawn world's map is of format " + version + ", this one reads up to " + FormatVersion + " (a newer editor made it)");
        }
        // The rest of the header: size, start column and row, the cells' packed length.
        if (length < 20)
        {
            throw new InvalidDataException("the drawn world's map is cut short");
        }
        if (r.ReadInt32() != Size)
        {
            throw new InvalidDataException("the drawn world's map is not " + Size + " cells across");
        }
        startColumn = r.ReadInt32();
        startRow = r.ReadInt32();
        if (!(startColumn == -1 && startRow == -1) && !OnMap(startColumn, startRow))
        {
            throw new InvalidDataException("the drawn world's map has its start at " + startColumn + ", " + startRow + ", off the map");
        }
        return version;
    }

    /// <summary>Whether heights come next: always in format 2, as a flag (0 or 1) from format 3, never in format 1.</summary>
    /// <exception cref="InvalidDataException">A flag that is neither.</exception>
    private static bool HasHeights(BinaryReader r, int version) => version == 2 || (version >= 3 && Int(r) switch
    {
        0 => false,
        1 => true,
        _ => throw new InvalidDataException("the drawn world's map is damaged"),
    });

    /// <summary>The heights that come next, deflated, two bytes each (low first).</summary>
    private static ushort[] Heights(BinaryReader r)
    {
        byte[] bytes = Inflate(Packed(r), Size * Size * 2);
        ushort[] heights = new ushort[Size * Size];
        for (int i = 0; i < heights.Length; i++)
        {
            heights[i] = (ushort)(bytes[2 * i] | (bytes[2 * i + 1] << 8));
        }
        return heights;
    }

    /// <summary>The zone cells that come next, deflated: each cell's zone, 0 for none.</summary>
    /// <exception cref="InvalidDataException">A cell of a zone past the count.</exception>
    private static byte[] ZoneCells(BinaryReader r, int count)
    {
        byte[] zoneCells = Inflate(Packed(r), Size * Size);
        if (Array.FindIndex(zoneCells, c => c > count) >= 0)
        {
            throw new InvalidDataException("the drawn world's map has a cell of a zone it does not have");
        }
        return zoneCells;
    }

    /// <summary>The same, for a caller that needs no markers.</summary>
    public static byte[] Decode(byte[] kept, out int startColumn, out int startRow, out ushort[]? heights) => Decode(kept, out startColumn, out startRow, out heights, out _);

    /// <summary>The same, for a caller that needs no heights.</summary>
    public static byte[] Decode(byte[] kept, out int startColumn, out int startRow) => Decode(kept, out startColumn, out startRow, out _, out _);

    /// <summary>Whether a cell is on the map.</summary>
    private static bool OnMap(int column, int row) => column >= 0 && column < Size && row >= 0 && row < Size;

    /// <summary>The next four bytes as a number.</summary>
    /// <exception cref="InvalidDataException">Fewer are left.</exception>
    private static int Int(BinaryReader r) => r.BaseStream.Length - r.BaseStream.Position >= 4
        ? r.ReadInt32()
        : throw new InvalidDataException("the drawn world's map is cut short");

    /// <summary>The markers that come next: their count, then each one's place, column and row.</summary>
    /// <exception cref="InvalidDataException">Cut short, a place that is none, a place twice, or a marker off the map.</exception>
    private static (int Kind, int Column, int Row)[] Markers(BinaryReader r)
    {
        int count = Int(r);
        if (count < 0 || count > MarkerPrefabs.Length)
        {
            throw new InvalidDataException("the drawn world's map is damaged");
        }
        var markers = new (int Kind, int Column, int Row)[count];
        bool[] seen = new bool[MarkerPrefabs.Length];
        for (int i = 0; i < count; i++)
        {
            int kind = Int(r), column = Int(r), row = Int(r);
            if (kind < 0 || kind >= MarkerPrefabs.Length || seen[kind])
            {
                throw new InvalidDataException("the drawn world's map marks a place of no kind, or one place twice");
            }
            if (!OnMap(column, row))
            {
                throw new InvalidDataException("the drawn world's map has a marker at " + column + ", " + row + ", off the map");
            }
            seen[kind] = true;
            markers[i] = (kind, column, row);
        }
        return markers;
    }

    /// <summary>The zones that come next: their count, then each one's icon, colour, name's cell and name.</summary>
    /// <exception cref="InvalidDataException">Cut short, too many or none, or one of no name, icon or colour or named off the map.</exception>
    private static (int Icon, int Colour, int Column, int Row, string Text)[] Zones(BinaryReader r)
    {
        int count = Int(r);
        if (count is < 1 or > MaxZones)
        {
            throw new InvalidDataException("the drawn world's map is damaged");
        }
        var zones = new (int Icon, int Colour, int Column, int Row, string Text)[count];
        for (int i = 0; i < count; i++)
        {
            int icon = Int(r), colour = Int(r), column = Int(r), row = Int(r);
            if (icon < 0 || icon >= NameIconPins.Length || colour is < 0 or > 0xFFFFFF)
            {
                throw new InvalidDataException("the drawn world's map has a zone of no icon or colour");
            }
            if (!OnMap(column, row))
            {
                throw new InvalidDataException("the drawn world's map names a zone at " + column + ", " + row + ", off the map");
            }
            zones[i] = (icon, colour, column, row, ZoneName(r));
        }
        return zones;
    }

    /// <summary>The zone's name that comes next: its UTF-8 length, then its bytes.</summary>
    /// <exception cref="InvalidDataException">Cut short, too long, or no name.</exception>
    private static string ZoneName(BinaryReader r)
    {
        int length = Int(r);
        // UTF-8 takes at most 4 bytes a character (a pair of UTF-16 ones).
        if (length < 1 || length > MaxNameLength * 4 || length > r.BaseStream.Length - r.BaseStream.Position)
        {
            throw new InvalidDataException("the drawn world's map is damaged");
        }
        string text = Encoding.UTF8.GetString(r.ReadBytes(length));
        return IsName(text) ? text : throw new InvalidDataException("the drawn world's map has a zone whose name is none");
    }

    /// <summary>Bytes deflated (a map's notes keep its zone cells so too).</summary>
    public static byte[] Pack(byte[] bytes) => Deflate(bytes);

    /// <summary>Bytes <see cref="Pack"/> deflated, exactly <paramref name="length"/> of them.</summary>
    /// <exception cref="InvalidDataException">Fewer, or more.</exception>
    public static byte[] Unpack(byte[] packed, int length) => Inflate(packed, length);

    /// <summary>The cell a world point (the drawing's, before any stretch) is in, or false off the map.</summary>
    public static bool CellAt(double x, double z, out int column, out int row)
    {
        column = (int)Math.Floor((x + Half) / Cell);
        row = (int)Math.Floor((Half - z) / Cell);
        return OnMap(column, row);
    }

    /// <summary>Bytes deflated.</summary>
    private static byte[] Deflate(byte[] bytes)
    {
        using var packed = new MemoryStream();
        using (var z = new DeflateStream(packed, CompressionLevel.Optimal, leaveOpen: true))
        {
            z.Write(bytes, 0, bytes.Length);
        }
        return packed.ToArray();
    }

    /// <summary>The deflated bytes that come next, after their count.</summary>
    /// <exception cref="InvalidDataException">A count that is negative or past the end (read before anything is made).</exception>
    private static byte[] Packed(BinaryReader r)
    {
        int length = r.ReadInt32();
        if (length < 0 || length > r.BaseStream.Length - r.BaseStream.Position)
        {
            throw new InvalidDataException("the drawn world's map is cut short");
        }
        return r.ReadBytes(length);
    }

    /// <summary>Deflated bytes back, exactly <paramref name="length"/> of them.</summary>
    /// <exception cref="InvalidDataException">Fewer, or more.</exception>
    private static byte[] Inflate(byte[] packed, int length)
    {
        byte[] bytes = new byte[length];
        using var z = new DeflateStream(new MemoryStream(packed), CompressionMode.Decompress);
        int got = 0, n;
        while (got < length && (n = z.Read(bytes, got, length - got)) > 0)
        {
            got += n;
        }
        if (got != length)
        {
            throw new InvalidDataException("the drawn world's map is cut short");
        }
        if (z.ReadByte() >= 0)
        {
            throw new InvalidDataException("the drawn world's map holds more cells than one map");
        }
        return bytes;
    }

    /// <summary>The middle of a cell in the world (x east, z north).</summary>
    public static void CenterOf(int column, int row, out float x, out float z)
    {
        x = (float)(-Half + (column + 0.5) * Cell);
        z = (float)(Half - (row + 0.5) * Cell);
    }
}
