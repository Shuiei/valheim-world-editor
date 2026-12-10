namespace ValheimGen;

public sealed partial class WorldGenerator
{
    // The rules' values for the poles: the Ashlands' and the Deep North's edge circles (the mods' "rings") and the gaps
    // along them. Expand World Size (1.48, without Expand World Data) lays each ring out from fractions of the world
    // radius (its swing the game's 100 m unless set to follow the radius), in double, over the stretch, and replaces the
    // game's literals with them only where a ring or the gap is not the game's (within a ten-thousandth): at the game's
    // radius every value is the literal to the bit.
    private sealed partial class RuleValues
    {
        /// <summary>The game's edge circles' radius (12000.0), middle (4000.0), swing (100.0) and gap (400.0).</summary>
        private const double GameRadius = 12000.0, GameOffset = 4000.0, GameWobble = 100.0, GameGap = 400.0;

        /// <summary>The game's swings round the world (20).</summary>
        private const double GameFrequency = 20.0;

        /// <summary>The gap's width, a fraction of the world radius (the game's 400 m at 10 000 m).</summary>
        private const double GapFraction = 0.04;

        /// <summary>A ring: its radius, its middle (metres south of the world's middle for the Deep North, north for the
        /// Ashlands), how far its edge swings, and how many swings it makes round the world.</summary>
        private readonly record struct Ring(double Radius, double Offset, double Wobble, double Frequency)
        {
            /// <summary>The game's own ring.</summary>
            public static readonly Ring Game = new(GameRadius, GameOffset, GameWobble, GameFrequency);

            /// <summary>Whether the mods take it for the game's (each value within a ten-thousandth).</summary>
            public bool IsGames => Same(Radius, GameRadius) && Same(Offset, GameOffset) && Same(Wobble, GameWobble) && Same(Frequency, GameFrequency);
        }

        /// <summary>The poles' values from the rules.</summary>
        private void SetPoles(WorldRules r)
        {
            Ring deepNorth = Ring.Game, ashlands = Ring.Game;
            double gap = GameGap;
            if (r.PoleRingsFollowRadius)
            {
                deepNorth = RingOf(r, r.DeepNorthRadius, r.DeepNorthOffset, r.DeepNorthWobble, r.DeepNorthWobbleFrequency);
                ashlands = RingOf(r, r.AshlandsRadius, r.AshlandsOffset, r.AshlandsWobble, r.AshlandsWobbleFrequency);
                gap = GapFraction * Exact(r.Radius) / r.Stretch;
            }
            bool deepNorthMoved = !deepNorth.IsGames, ashlandsMoved = !ashlands.IsGames, gapMoved = !Same(gap, GameGap);
            // The Ashlands' circle: the game's two static fields, set to the ring as floats.
            AshlandsMinDistance = (float)ashlands.Radius;
            AshlandsYOffset = (float)-ashlands.Offset;
            AshlandsWobble = ashlandsMoved ? ashlands.Wobble : GameWobble;
            AshlandsFrequency = FrequencyOf(ashlands);
            AshlandsGapWidth = ashlandsMoved || gapMoved ? gap : GameGap;
            // Size 1.48 boils the sea past an Ashlands edge it moved where the biome ends (Data leaves the game's formula).
            AshlandsSeaFollowsEdge = ashlandsMoved && !r.DataInstalled;
            // The Deep North's circle as IsDeepnorth has it (doubles), and as its gap has it (its middle a float).
            DeepNorthShift = deepNorthMoved ? deepNorth.Offset : GameOffset;
            DeepNorthRadius = deepNorthMoved ? deepNorth.Radius : GameRadius;
            DeepNorthWobble = deepNorthMoved ? deepNorth.Wobble : GameWobble;
            DeepNorthFrequency = FrequencyOf(deepNorth);
            bool deepNorthGap = deepNorthMoved || gapMoved;
            DeepNorthGapShift = deepNorthGap ? (float)deepNorth.Offset : (float)GameOffset;
            DeepNorthGapRadius = deepNorthGap ? deepNorth.Radius : GameRadius;
            DeepNorthGapWidth = deepNorthGap ? gap : GameGap;
        }

        /// <summary>
        /// A ring from its settings: each a fraction of the world radius, both taken as their decimal text, over the
        /// stretch; its middle on the other side when the poles are swapped; its swing the game's 100 m times the stretch,
        /// over it, unless it follows the radius; its swings rounded to a whole number.
        /// </summary>
        private static Ring RingOf(WorldRules r, float radius, float offset, float wobble, float frequency)
        {
            double world = Exact(r.Radius), stretch = r.Stretch;
            double middle = Exact(offset) * world;
            double swing = r.PoleWobbleFollowsRadius ? Exact(wobble) * world : GameWobble * stretch;
            return new Ring(Exact(radius) * world / stretch, (r.SwapPoles ? -middle : middle) / stretch, swing / stretch, Math.Round((double)frequency));
        }

        /// <summary>A float as the mods take it: its shortest decimal (seven digits), then a double.</summary>
        private static double Exact(float value) => (double)(decimal)value;

        /// <summary>Whether two values are the same to the mods (within a ten-thousandth).</summary>
        private static bool Same(double a, double b) => Math.Abs(a - b) < 0.0001;

        /// <summary>
        /// A ring's swings round the world: its own when not twenty, else the game's WorldAngle's (twenty, or Expand World
        /// Data's wiggle frequency, its prefix on WorldAngle).
        /// </summary>
        private float FrequencyOf(Ring ring) => Same(ring.Frequency, GameFrequency) ? WiggleFrequency : (float)ring.Frequency;

        /// <summary>The Ashlands' edge circle's radius (the game's static field, 12000f).</summary>
        public float AshlandsMinDistance { get; private set; }
        /// <summary>The Ashlands' edge circle's middle, metres south (the game's static field, -4000f).</summary>
        public float AshlandsYOffset { get; private set; }
        /// <summary>How far the Ashlands' edge swings in and out (100.0; a moved ring's own, to the bit).</summary>
        public double AshlandsWobble { get; private set; }
        /// <summary>How many swings the Ashlands' edge makes round the world (20f).</summary>
        public float AshlandsFrequency { get; private set; }
        /// <summary>How far from the Ashlands' edge the ground sinks (400.0).</summary>
        public double AshlandsGapWidth { get; private set; }
        /// <summary>
        /// Whether the boiling sea is worked out as Expand World Size 1.48 has it past a moved Ashlands' edge (in double,
        /// its wave at the point itself, as the biome's edge) instead of the game's (its wave at the point moved to the
        /// circle's middle).
        /// </summary>
        public bool AshlandsSeaFollowsEdge { get; private set; }
        /// <summary>The Deep North's edge circle's middle, metres north, as IsDeepnorth has it (4000.0).</summary>
        public double DeepNorthShift { get; private set; }
        /// <summary>The Deep North's edge circle's radius as IsDeepnorth has it (12000.0).</summary>
        public double DeepNorthRadius { get; private set; }
        /// <summary>How far the Deep North's edge swings in and out (100.0; a moved ring's own, to the bit).</summary>
        public double DeepNorthWobble { get; private set; }
        /// <summary>How many swings the Deep North's edge makes round the world (20f).</summary>
        public float DeepNorthFrequency { get; private set; }
        /// <summary>The Deep North's edge circle's middle as its gap has it (4000f).</summary>
        public float DeepNorthGapShift { get; private set; }
        /// <summary>The Deep North's edge circle's radius as its gap has it (12000.0).</summary>
        public double DeepNorthGapRadius { get; private set; }
        /// <summary>How far from the Deep North's edge the ground sinks (400.0).</summary>
        public double DeepNorthGapWidth { get; private set; }
    }
}
