using System.Numerics;
using TerrainEditor.Save;

namespace TerrainEditor.Editing;

public static partial class Uplift
{
    /// <summary>
    /// Fits the disc heights of one block to the ground asked for: discs are placed where the ground is still off (on the
    /// grid, and by the cover, the better kept), their heights are solved by least squares, and the round whose real ground
    /// misses least is kept.
    /// </summary>
    internal sealed class BlockFit
    {
        /// <summary>The block worked on.</summary>
        private readonly Block _block;

        /// <summary>The ground asked for and the lift per point.</summary>
        private readonly BlockTargets _targets;

        /// <summary>The points where the ground may be changed by a disc.</summary>
        private readonly bool[] _region;

        /// <summary>The ground the discs make.</summary>
        private readonly BlockGround _ground;

        /// <summary>A block to fit, with what it keeps and the points a disc may change.</summary>
        /// <param name="block">The block.</param>
        /// <param name="terrain">The terrain service.</param>
        /// <param name="targets">The ground asked for and the lift.</param>
        /// <param name="keep">The objects that stay.</param>
        /// <param name="region">The points a disc may change.</param>
        public BlockFit(Block block, ValheimGen.TerrainService terrain, BlockTargets targets, List<PlacedObject> keep, bool[] region)
        {
            _block = block;
            _targets = targets;
            _region = region;
            _ground = new BlockGround(block, terrain, keep);
        }

        /// <summary>Fits the discs and returns them with the ground they make (the bare ground when there are none).</summary>
        /// <returns>The discs' positions and heights, and the ground.</returns>
        public (List<Vector3> Final, float[] Ground) Run()
        {
            float[] bare = _ground.Make([]);
            List<int> need = [.. _block.Points.Where(p => _region[p] && _targets.Open[p] && MathF.Abs(_targets.Want[p] - bare[p]) > Need)];
            if (need.Count == 0)
            {
                return ([], bare);
            }
            // Discs on the grid suit sharp walls, discs placed by the cover smooth ground: the cover is kept when it needs
            // fewer discs and leaves no more beyond the edits' reach than the grid.
            var grid = Fit(need, false);
            var cover = Fit(need, true);
            var final = Better(grid, cover) ? cover.Discs : grid.Discs;
            return (final, final.Count > 0 ? _ground.Make(final) : bare);
        }

        /// <summary>Whether the cover's discs are kept over the grid's: fewer, and missing no more beyond the edits' reach.</summary>
        /// <param name="grid">The grid's discs and what they leave beyond the edits' reach.</param>
        /// <param name="cover">The cover's.</param>
        internal static bool Better((List<Vector3> Discs, double Beyond) grid, (List<Vector3> Discs, double Beyond) cover) =>
            cover.Discs.Count < grid.Discs.Count && cover.Beyond <= grid.Beyond * 1.05 + 1;

        /// <summary>How much the ground misses beyond what the edits make up well (squared metres, summed).</summary>
        private double Beyond(float[] ground)
        {
            double m = 0;
            foreach (int p in _block.Points)
            {
                if (_region[p] || _targets.Lift[p] != 0)
                {
                    float r = MathF.Abs(_targets.Want[p] - ground[p]) - EditStore.MaxLevel;
                    m += r > 0 ? r * r : 0;
                }
            }
            return m;
        }

        /// <summary>Places discs (on the grid or by the cover) and fits their heights, the best round kept.</summary>
        private (List<Vector3> Discs, double Beyond) Fit(List<int> need, bool cover)
        {
            var nodes = new DiscNodes(_block, _targets, _region, cover);
            var heights = new DiscHeights(_block, _targets, _region, nodes);
            nodes.Place(need);

            // The game's order changes with the heights, which the fit does not see: each round's discs are
            // checked against the real ground, and the best kept.
            List<Vector3>? best = null;
            double bestMiss = double.MaxValue;
            for (int round = 0; round < Rounds && nodes.Count > 0; round++)
            {
                var discs = nodes.Discs();
                float[] ground = _ground.Make(discs);
                heights.Fit(discs, ground);
                ground = _ground.Make(nodes.Discs());
                double miss = heights.Miss(ground);
                if (miss < bestMiss)
                {
                    bestMiss = miss;
                    best = nodes.Discs();
                }
                if (round < Rounds - 1)
                {
                    // Still too far off out of the discs' reach (at a disc's blended edge): one more disc there.
                    int before = nodes.Count;
                    nodes.AddWhereMissing(ground);
                    if (nodes.Count == before && round >= 2)
                    {
                        break;
                    }
                }
            }
            var final = best ?? nodes.Discs();
            return (final, Beyond(_ground.Make(final)));
        }
    }
}
