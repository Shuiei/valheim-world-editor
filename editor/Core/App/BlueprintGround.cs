using System.Globalization;
using System.Text.Json.Nodes;

namespace TerrainEditor.App;

/// <summary>
/// The ground a blueprint keeps: the clipboard's own (its "w", "h", "rel", "wt" and "pnt" lists, in their units), written
/// in the blueprint's file as one header line of the editor's: "#EditorGround:version;width;depth;data", the data packed
/// (BlueprintGround.Packing.cs). Homestead and PlanBuild pass over a header line they do not know, whatever its length,
/// and build without it. The grid is centred on the blueprint's anchor and its heights are from the anchor's, as the
/// pieces' places are.
/// </summary>
public sealed partial class BlueprintGround
{
    /// <summary>What the line starts with.</summary>
    public const string Header = "#EditorGround:";

    /// <summary>The line's layout; a newer one is not read.</summary>
    public const int Version = 1;

    /// <summary>The clipboard's height where a copy has no ground.</summary>
    public const int None = -32768;

    /// <summary>The most points a side holds: the largest ground of a clip (<see cref="BlueprintFormats.MaxGround"/>).</summary>
    internal const int MaxSide = BlueprintFormats.MaxGround + 1;

    /// <summary>The furthest a point may be from the anchor's height, in centimetres (10 km: more than any ground).</summary>
    internal const int MaxHeight = 1_000_000;

    /// <summary>The grid's width in points (one a metre).</summary>
    public required int W { get; init; }

    /// <summary>The grid's depth in points.</summary>
    public required int H { get; init; }

    /// <summary>Each point's height from the anchor's, in centimetres, row by row; <see cref="None"/>: no ground there.</summary>
    public required int[] Rel { get; init; }

    /// <summary>Each point's weight, 0 to 255 (the soft edge).</summary>
    public required int[] Wt { get; init; }

    /// <summary>Each point's paint, four values a point, 0 to 255; below 0: not painted.</summary>
    public required int[] Pnt { get; init; }

    /// <summary>
    /// A clip's ground; null when it has none, or when a blueprint cannot hold it (larger than <see cref="MaxSide"/>, a
    /// height past <see cref="MaxHeight"/>, lists that do not match its size).
    /// </summary>
    /// <param name="clip">The copy, in the clipboard format.</param>
    public static BlueprintGround? FromClip(JsonObject clip)
    {
        int w = Whole(clip["w"]), h = Whole(clip["h"]);
        if (w is < 1 or > MaxSide || h is < 1 or > MaxSide
            || clip["rel"] is not JsonArray rel || clip["wt"] is not JsonArray wt || clip["pnt"] is not JsonArray pnt
            || rel.Count != w * h || wt.Count != w * h || pnt.Count != w * h * 4)
        {
            return null;
        }
        int[] heights = [.. rel.Select(v => v == null ? None : Whole(v))];
        if (Array.TrueForAll(heights, v => v == None) || Array.Exists(heights, v => v != None && Math.Abs((long)v) > MaxHeight))
        {
            return null;
        }
        return new BlueprintGround { W = w, H = h, Rel = heights, Wt = [.. wt.Select(Whole)], Pnt = [.. pnt.Select(Whole)] };
    }

    /// <summary>Puts this ground in a clip, in place of its own.</summary>
    /// <param name="clip">The copy, in the clipboard format.</param>
    public void IntoClip(JsonObject clip)
    {
        clip["w"] = W;
        clip["h"] = H;
        clip["rel"] = List(Rel);
        clip["wt"] = List(Wt);
        clip["pnt"] = List(Pnt);
        static JsonArray List(int[] values) => new([.. values.Select(v => (JsonNode)v)]);
    }

    /// <summary>The rectangle of the points that have ground, in metres from the grid's middle.</summary>
    internal (float X0, float X1, float Z0, float Z1) Extent()
    {
        int x0 = W, x1 = 0, z0 = H, z1 = 0;
        for (int i = 0; i < Rel.Length; i++)
        {
            if (Rel[i] != None)
            {
                (x0, x1, z0, z1) = (Math.Min(x0, i % W), Math.Max(x1, i % W), Math.Min(z0, i / W), Math.Max(z1, i / W));
            }
        }
        float mx = (W - 1) / 2f, mz = (H - 1) / 2f;
        return (x0 - mx, x1 - mx, z0 - mz, z1 - mz);
    }

    /// <summary>A clip's number as a whole one (0 when missing).</summary>
    private static int Whole(JsonNode? n) => (int)MathF.Round(Homestead.F(n));

    /// <summary>
    /// Whether a line is one <see cref="Read"/> takes, by its start alone (its version and size): for a list of
    /// blueprints, which does not unpack each one's ground.
    /// </summary>
    /// <param name="line">The line, trimmed.</param>
    internal static bool IsGround(string line) => line.StartsWith(Header, StringComparison.Ordinal) && Sizes(line, out _, out _, out _) == null;

    /// <summary>Reads a line's version and size.</summary>
    /// <param name="line">The line, starting with <see cref="Header"/>.</param>
    /// <param name="w">The grid's width.</param>
    /// <param name="h">The grid's depth.</param>
    /// <param name="data">Where its data starts in the line.</param>
    /// <returns>Null when they can be read, else what is wrong with them.</returns>
    private static string? Sizes(string line, out int w, out int h, out int data)
    {
        w = h = data = 0;
        Span<int> numbers = stackalloc int[3];
        int at = Header.Length;
        for (int k = 0; k < numbers.Length; k++)
        {
            int end = line.IndexOf(';', at);
            if (end < 0 || !int.TryParse(line.AsSpan(at, end - at), NumberStyles.None, CultureInfo.InvariantCulture, out numbers[k]))
            {
                return "its size is not readable";
            }
            if (k == 0 && numbers[0] != Version)
            {
                return $"it is of version {numbers[0]}, and this editor reads version {Version}";
            }
            at = end + 1;
        }
        (w, h, data) = (numbers[1], numbers[2], at);
        return w is < 1 or > MaxSide || h is < 1 or > MaxSide ? $"its size ({w} × {h}) is not one a blueprint can have" : null;
    }
}
