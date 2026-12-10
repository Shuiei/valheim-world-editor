using System.Numerics;

namespace TerrainEditor.Editing;

public static partial class Uplift
{
    internal sealed partial class DiscNodes
    {
        /// <summary>
        /// Places discs over the points, highest (or lowest) first: each still uncovered point gets the disc, among those
        /// that reach it, that covers the most uncovered points within the height band of twice the need below (above) it,
        /// less those it would level that are out of the band. Both orders are tried and the one with fewer discs kept.
        /// </summary>
        /// <param name="points">The points that need a disc.</param>
        public void Cover(List<int> points)
        {
            List<(int X, int Z, float H)> down = CoverOrder(points, true);
            List<(int X, int Z, float H)> up = CoverOrder(points, false);
            foreach (var (x, z, h) in up.Count < down.Count ? up : down)
            {
                _heights.TryAdd((x, z), h);
            }
        }

        private List<(int X, int Z, float H)> CoverOrder(List<int> points, bool topFirst)
        {
            float[] want = _targets.Want;
            bool[] need = new bool[_block.N], covered = new bool[_block.N];
            foreach (int p in points)
            {
                need[p] = true;
            }
            var order = points.OrderBy(p => topFirst ? -want[p] : want[p]);
            List<(int X, int Z, float H)> placed = [];
            int r = (int)DiscRadius;
            foreach (int s in order)
            {
                if (covered[s])
                {
                    continue;
                }
                float lo = topFirst ? want[s] - 2 * Need : want[s], hi = topFirst ? want[s] : want[s] + 2 * Need;
                (int sx, int sz) = _block.World(s);
                int bestScore = int.MinValue, bx = 0, bz = 0;
                for (int cz = sz - r; cz <= sz + r; cz++)
                {
                    for (int cx = sx - r; cx <= sx + r; cx++)
                    {
                        if ((cx - sx) * (cx - sx) + (cz - sz) * (cz - sz) > DiscRadius * DiscRadius || _heights.ContainsKey((cx, cz))
                            || _block.At(new Vector3(cx, 0, cz)) is not int c || !_targets.Open[c])
                        {
                            continue;
                        }
                        int hits = 0, bad = 0;
                        _block.Disc(new Vector3(cx, 0, cz), DiscRadius, q =>
                        {
                            bool inBand = want[q] >= lo && want[q] <= hi;
                            if (inBand && need[q] && !covered[q])
                            {
                                hits++;
                            }
                            else if (!inBand && !covered[q])
                            {
                                bad++;
                            }
                        });
                        int score = hits - 3 * bad;
                        if (score > bestScore)
                        {
                            (bestScore, bx, bz) = (score, cx, cz);
                        }
                    }
                }
                if (bestScore == int.MinValue)
                {
                    covered[s] = true;
                    continue;
                }
                float min = float.MaxValue, max = float.MinValue;
                _block.Disc(new Vector3(bx, 0, bz), DiscRadius, q =>
                {
                    if (want[q] >= lo && want[q] <= hi && need[q] && !covered[q])
                    {
                        covered[q] = true;
                        min = MathF.Min(min, want[q]);
                        max = MathF.Max(max, want[q]);
                    }
                });
                covered[s] = true;
                placed.Add((bx, bz, min <= max ? (min + max) / 2 : want[s]));
            }
            return placed;
        }
    }
}
