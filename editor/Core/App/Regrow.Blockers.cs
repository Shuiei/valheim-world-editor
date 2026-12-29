using System.Numerics;
using TerrainEditor.Editing;

namespace TerrainEditor.App;

// What stands in the way of the vegetation: the game's own check from above (ZoneSystem.IsBlocked).
public static partial class Regrow
{
    /// <summary>
    /// The solid things standing in the world as seen from above, which the game lets nothing grow on or under
    /// (ZoneSystem.IsBlocked, a ray straight down): what stood there before, the locations' objects, and each thing grown
    /// so far.
    /// </summary>
    public sealed class Blockers
    {
        /// <summary>The side of a cell of the index, metres.</summary>
        private const float Cell = 8f;

        /// <summary>An object of a smaller scale than this has no size, and blocks nothing.</summary>
        private const float NoSize = 1e-6f;

        /// <summary>The colliders reaching into each cell.</summary>
        private readonly Dictionary<(int X, int Z), List<Standing>> _cells = [];

        /// <summary>Adds an object that stands in the world; one with no solid collider blocks nothing.</summary>
        /// <param name="prefab">Its prefab.</param>
        /// <param name="at">Where it stands.</param>
        /// <param name="rotation">How it is turned.</param>
        /// <param name="scale">Its scale (what it grows by; a building piece's is 1).</param>
        public void Add(string prefab, Vector3 at, Quaternion rotation, float scale = 1f)
        {
            if (MathF.Abs(scale) < NoSize)
            {
                return;
            }
            foreach (var shape in Solids.Of(prefab))
            {
                var standing = new Standing(shape, at, rotation, scale);
                var (x0, z0) = CellOf(standing.Min);
                var (x1, z1) = CellOf(standing.Max);
                for (int z = z0; z <= z1; z++)
                {
                    for (int x = x0; x <= x1; x++)
                    {
                        (_cells.TryGetValue((x, z), out var list) ? list : _cells[(x, z)] = []).Add(standing);
                    }
                }
            }
        }

        /// <summary>Whether something solid is straight above or below a point of the ground.</summary>
        /// <param name="x">The point's x, metres.</param>
        /// <param name="z">The point's z, metres.</param>
        public bool Covers(float x, float z)
        {
            var at = new Vector2(x, z);
            return _cells.TryGetValue(CellOf(at), out var list) && list.Exists(s => s.Covers(at));
        }

        /// <summary>The index's cell holding a point.</summary>
        private static (int X, int Z) CellOf(Vector2 p) => ((int)MathF.Floor(p.X / Cell), (int)MathF.Floor(p.Y / Cell));
    }

    /// <summary>One collider where it stands in the world.</summary>
    private sealed class Standing
    {
        /// <summary>How far above the collider the ray down starts, metres.</summary>
        private const float Above = 10f;

        /// <summary>The collider, in its prefab's frame.</summary>
        private readonly Hammer.Shape _shape;
        /// <summary>Where its object stands.</summary>
        private readonly Vector3 _at;
        /// <summary>The way back from the object's turn.</summary>
        private readonly Quaternion _back;
        /// <summary>Its object's scale.</summary>
        private readonly float _scale;
        /// <summary>The height the ray down starts at.</summary>
        private readonly float _top;

        /// <summary>Its smallest x and z in the world.</summary>
        public Vector2 Min { get; }

        /// <summary>Its largest x and z in the world.</summary>
        public Vector2 Max { get; }

        /// <summary>A collider of an object standing at a place, of a scale other than 0.</summary>
        public Standing(Hammer.Shape shape, Vector3 at, Quaternion rotation, float scale)
        {
            (_shape, _at, _back, _scale) = (shape, at, Quaternion.Inverse(rotation), scale);
            var (points, radius) = Hammer.Hull(shape);
            Vector3 lo = new(float.MaxValue), hi = new(float.MinValue);
            foreach (var p in points)
            {
                var world = Vector3.Transform(p * scale, rotation) + at;
                (lo, hi) = (Vector3.Min(lo, world), Vector3.Max(hi, world));
            }
            float wide = radius * MathF.Abs(scale);
            (Min, Max, _top) = (new Vector2(lo.X - wide, lo.Z - wide), new Vector2(hi.X + wide, hi.Z + wide), hi.Y + wide + Above);
        }

        /// <summary>Whether the ray straight down through a point (x, z) meets it.</summary>
        public bool Covers(Vector2 p) =>
            p.X >= Min.X && p.Y >= Min.Y && p.X <= Max.X && p.Y <= Max.Y
            && Hammer.RayShape(Vector3.Transform(new Vector3(p.X, _top, p.Y) - _at, _back) / _scale, Vector3.Transform(-Vector3.UnitY, _back), _shape) != null;
    }
}
