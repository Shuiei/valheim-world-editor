using System.Numerics;
using System.Text.Json.Nodes;
using TerrainEditor.App;

namespace TerrainEditor.Desktop;

public static partial class Workshop
{
    /// <summary>
    /// The ground of the blueprint open on the plot, held while its building is changed there and put back in the file
    /// when it is saved: the plot itself is flat and shows none of it. Held with it, where the building's pieces stood
    /// on it, to tell when they no longer do.
    /// </summary>
    internal sealed class HeldGround
    {
        /// <summary>An object of the blueprint as it was opened.</summary>
        /// <param name="Name">Its prefab name.</param>
        /// <param name="At">
        /// Its place from the anchor; a building piece's is moved along its own turn (<see cref="Turned"/>), so that a
        /// piece turned where it stands is told too.
        /// </param>
        /// <param name="Follow">Its height is from the ground under it (a tree); else it is a building piece.</param>
        internal readonly record struct Spot(string Name, Vector3 At, bool Follow);

        /// <summary>A building piece's place moved this far along its own axes (no axis or half turn gives the same place).</summary>
        private static readonly Vector3 Turned = new(0.3f, 0.5f, 0.8f);

        /// <summary>How far an object may be from where it was and still count as standing there, in metres.</summary>
        private const float Tolerance = 0.01f;

        /// <summary>The ground.</summary>
        internal BlueprintGround Ground { get; }

        /// <summary>The building's pieces and what follows the ground, as opened.</summary>
        internal IReadOnlyList<Spot> Spots { get; }

        /// <summary>A ground and what stood on it.</summary>
        internal HeldGround(BlueprintGround ground, IReadOnlyList<Spot> spots) => (Ground, Spots) = (ground, spots);

        /// <summary>A blueprint's ground, null when it has none.</summary>
        /// <param name="parsed">The blueprint, as read.</param>
        internal static HeldGround? Of(BlueprintFormats.Parsed parsed) => parsed.Ground is not { } ground ? null
            : new HeldGround(ground, [.. parsed.Pieces.Where(p => p.Follow || Buildable(p.Name)).Select(p => SpotOf(p.Name, p.Position, p.Euler, p.Follow))]);

        /// <summary>An object's spot.</summary>
        private static Spot SpotOf(string name, Vector3 at, Vector3 euler, bool follow) =>
            new(name, follow ? at : at + Vector3.Transform(Turned, BlueprintFormats.FromEuler(euler)), follow);

        /// <summary>
        /// Puts the ground in the building's copy, and marks the objects still standing where they followed it.
        /// </summary>
        /// <param name="clip">The copy (<see cref="Building"/>); changed.</param>
        /// <returns>Whether the building was moved off it: fewer than half of its pieces are where they stood.</returns>
        internal bool Into(JsonObject clip)
        {
            Ground.IntoClip(clip);
            var following = Spots.Where(s => s.Follow).Select(s => s.Name).ToHashSet();
            var here = (clip["objects"] as JsonArray ?? []).OfType<JsonObject>()
                .SelectMany(o => SpotsOf(o, following).Select(s => (Spot: s, Object: o)))
                .ToLookup(x => (x.Spot.Name, x.Spot.Follow), x => (x.Spot.At, x.Object));
            foreach (var s in Spots.Where(s => s.Follow))
            {
                if (Near(here[(s.Name, true)], s.At) is { } still)
                {
                    still["follow"] = true;
                }
            }
            var pieces = Spots.Where(s => !s.Follow).ToList();
            return pieces.Count(s => Near(here[(s.Name, false)], s.At) != null) * 2 < pieces.Count;
        }

        /// <summary>An object of the copy as a piece's spot, and as a following one's too when some of its kind followed the ground.</summary>
        private static IEnumerable<Spot> SpotsOf(JsonObject o, HashSet<string> following)
        {
            string name = (string?)o["name"] ?? "";
            var at = new Vector3(Homestead.F(o["dx"]), Homestead.F(o["dy"]), Homestead.F(o["dz"]));
            var euler = new Vector3(Homestead.F(o["rx"]), Homestead.F(o["ry"]), Homestead.F(o["rz"]));
            yield return SpotOf(name, at, euler, follow: false);
            if (following.Contains(name))
            {
                yield return SpotOf(name, at, euler, follow: true);
            }
        }

        /// <summary>The object standing at a place, null when none does.</summary>
        private static JsonObject? Near(IEnumerable<(Vector3 At, JsonObject Object)> list, Vector3 at) =>
            list.FirstOrDefault(o => Vector3.DistanceSquared(o.At, at) < Tolerance * Tolerance).Object;
    }
}
