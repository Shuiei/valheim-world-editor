using AssetsTools.NET;
using Dict = TerrainEditor.App.CatalogueJson.Dict;
using V3 = (double X, double Y, double Z);

namespace TerrainEditor.App;

public static partial class GameCatalogues
{
    /// <summary>
    /// The side of a prefab that is its front, where its scripts tell it: the way who sits on it looks, the side a
    /// machine puts out what it made, the side a sign is written on. As PieceFronts.Use takes them: read at the
    /// editor's start (GameData).
    /// </summary>
    internal sealed class FrontScan : IStartScan
    {
        /// <summary>The script a seat has; the way its point faces is the way who sits there looks.</summary>
        private const string Seat = "Chair";

        /// <summary>
        /// The scripts that tell a front, with the field that holds their point: a seat's, or the one on the side a machine
        /// puts things out or a sign shows its text.
        /// </summary>
        private static readonly Dictionary<string, string> Points = new(StringComparer.Ordinal)
        {
            [Seat] = "m_attachPoint",
            ["Smelter"] = "m_outputPoint",
            ["CookingStation"] = "m_spawnPoint",
            ["Fermenter"] = "m_outputPoint",
            ["SapCollector"] = "m_spawnPoint",
            ["Sign"] = "m_textWidget",
        };

        /// <summary>How far a point must be from the middle of its prefab to be on a side of it, in metres (a beehive's is straight above).</summary>
        private const double Off = 0.05;

        /// <summary>The front of each prefab by name, in whole degrees (see PieceFronts).</summary>
        public Dict Entries { get; } = new();

        /// <summary>The "piece-fronts" JSON.</summary>
        public string Json() => CatalogueJson.Write(Entries, new CatalogueJson.Style(",", Indent: 0));

        /// <summary>
        /// From each script with such a point up its parents to the prefab; a prefab is kept when it is a build piece or
        /// networked, under the first of a name, as every scan takes it.
        /// </summary>
        public void Read(Bundle b, Game game)
        {
            var found = new Dictionary<long, List<(bool Seat, double Yaw)>>();
            foreach (var (f, info) in b.Objects)
            {
                if (info.TypeId == MonoBehaviourType && game.ScriptClass(b, f, info) is { } script && Points.TryGetValue(script, out string? field)
                    && b.Field(f, info.PathId) is { } m && Num(Get(m, "m_Enabled", 1L)) == 1 && Has(m, field)
                    && Chain.Up(b, m["m_GameObject.m_PathID"].AsLong) is var (root, _, active, _) && active
                    && Yaw(b, m[field]["m_PathID"].AsLong, root, script == Seat) is { } yaw)
                {
                    (found.TryGetValue(root, out var list) ? list : found[root] = []).Add((script == Seat, yaw));
                }
            }
            foreach (var (root, sides) in found)
            {
                if (b.Field(root) is { } go && Whole(b, game, go) && Front(sides) is { } front)
                {
                    Entries.TryAdd(go["m_Name"].AsString, (long)front);
                }
            }
        }

        /// <summary>Whether a prefab is one that is placed (a build piece or a networked object), not a location or a room.</summary>
        private static bool Whole(Bundle b, Game game, AssetTypeValueField go)
        {
            var kinds = b.ComponentIds(go).Where(c => c.Type == MonoBehaviourType).Select(c => game.ScriptClass(b, c.Pid)).ToHashSet();
            return (kinds.Contains("Piece") || kinds.Contains("ZNetView")) && !kinds.Contains("Location") && !kinds.Contains("Room");
        }

        /// <summary>
        /// The way a point tells, in the prefab's frame (degrees clockwise from its +z, seen from above): the way it faces,
        /// for a seat, else the side of the prefab it is on. Null when there is no point, it is of another prefab, or it is
        /// on no side (straight above, or facing up).
        /// </summary>
        private static double? Yaw(Bundle b, long point, long root, bool seat)
        {
            if (point == 0 || b.Field(point) is not { } part || Chain.Up(b, part["m_GameObject.m_PathID"].AsLong) is not { } up || up.Root != root)
            {
                return null;
            }
            var (p, r, s) = (default(V3), Quat.Root, (V3)(1.0, 1.0, 1.0));
            foreach (var tr in up.Chain)
            {
                (p, r, s) = ChildFrame(tr, p, r, s);
            }
            var (x, _, z) = seat ? r.Rotate(0, 0, 1) : p;
            return Math.Sqrt(x * x + z * z) > Off ? Math.Atan2(x, z) * 180 / Math.PI : null;
        }

        /// <summary>
        /// The one front the points of a prefab tell: its seats' when it has some, else its machines'. A side of the
        /// prefab (a quarter turn) when they are about that way. Null when they face different ways (a corner bench, a
        /// bath) or between two sides.
        /// </summary>
        /// <param name="points">Each point's way (degrees), and whether it is a seat's.</param>
        internal static int? Front(IReadOnlyList<(bool Seat, double Yaw)> points)
        {
            bool seats = points.Any(p => p.Seat);
            var sides = points.Where(p => p.Seat == seats).Select(p => (Side: (int)Math.Round(p.Yaw / 90) * 90, p.Yaw)).ToList();
            // A seat looks just where it faces; a machine's opening may be off the middle of its side.
            double near = seats ? 15 : 35;
            return sides.TrueForAll(s => Math.Abs(s.Yaw - s.Side) <= near) && sides.Select(s => (s.Side + 360) % 360).Distinct().ToList() is [int one] ? one : null;
        }
    }
}
