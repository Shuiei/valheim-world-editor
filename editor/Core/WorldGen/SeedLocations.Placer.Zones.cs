using Rnd = ValheimGen.UnityEngine.Random;

namespace ValheimGen;

public static partial class SeedLocations
{
    internal sealed partial class Placer
    {
        /// <summary>
        /// The zone a world point is in.
        /// </summary>
        internal static (int X, int Y) ZoneOf((float X, float Z) p) =>
            ((int)MathF.Floor((float)((p.X + 32.0) / 64.0)), (int)MathF.Floor((float)((p.Z + 32.0) / 64.0)));

        /// <summary>
        /// A zone whose corner lies within reach of the middle (and inside the world: the rules' radius, the game's
        /// 10000 m); with <paramref name="around"/>, within reach of that zone instead (a drawn world's start). Null when
        /// no zone that reach can pick lies inside the world (a start drawn near a corner of the map, the reach small).
        /// </summary>
        internal (int X, int Y)? ZoneNearMiddle(float reach, (int X, int Y) around = default)
        {
            int n = (int)reach / 64;
            float radius = _gen.Rules.Radius;
            // The pick nearest the middle: Range(-n, n) gives -n to n - 1 (n when n is 0).
            float nx = Math.Clamp(0, around.X - n, around.X + Math.Max(n - 1, -n)) * 64f;
            float ny = Math.Clamp(0, around.Y - n, around.Y + Math.Max(n - 1, -n)) * 64f;
            if (MathF.Sqrt(nx * nx + ny * ny) >= radius)
            {
                return null;
            }
            while (true)
            {
                var zone = (X: around.X + Rnd.Range(-n, n), Y: around.Y + Rnd.Range(-n, n));
                float cx = zone.X * 64f, cy = zone.Y * 64f;
                if (MathF.Sqrt(cx * cx + cy * cy) < radius)
                {
                    return zone;
                }
            }
        }
    }
}
