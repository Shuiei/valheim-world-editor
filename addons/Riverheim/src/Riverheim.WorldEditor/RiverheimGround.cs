using System.Linq.Expressions;
using System.Numerics;
using ValheimWorldEditor.Sdk;

namespace Riverheim.WorldEditor;

/// <summary>
/// A world laid out by the player's Riverheim (<see cref="RiverheimLibrary"/>), answering as the mod's game side
/// (Worldhalla's since Riverheim 1.3) answers the game: the point given as the game's floats widened to double; the
/// height 30 m above Riverheim's (the game's water level), in float; the mask's channels its dirt, snow, paving and the
/// larger of its lava and fertility; the forest factor 2.15 × (1 − its forestation), from the forestation in double before
/// 1.3 and from the forestation and multiplier in float through Worldhalla (a bit or two apart at a third of the points);
/// its biomes, sub-biomes included, as the game's.
/// </summary>
/// <param name="calls">The renderer's calls.</param>
/// <param name="renderer">Riverheim's renderer of the world.</param>
internal sealed class RiverheimGround(RiverheimGround.Calls calls, object renderer) : IWorldhallaGround
{
    /// <inheritdoc/>
    public bool ThroughWorldhalla => calls.ThroughWorldhalla;

    /// <summary>What the mod's game side adds to Riverheim's heights: the game's water level, metres.</summary>
    private const float HeightOffset = 30f;

    /// <summary>The game's forest factor for no forestation (the mod's multiplier, in double before Riverheim 1.3).</summary>
    private const double ForestFactor = 2.15;

    /// <summary>The same multiplier as Worldhalla has it, a float.</summary>
    private const float WorldhallaForestFactor = 2.15f;

    /// <inheritdoc/>
    public int Biome(float x, float z) => calls.Biome(calls.BiomeOf(renderer, x, z));

    /// <inheritdoc/>
    public float Height(float x, float z, out Vector4 mask)
    {
        var p = calls.Point(renderer, x, z);
        mask = new Vector4((float)p.Dirt, (float)p.Snow, (float)p.Pave, (float)Math.Max(p.Lava, p.Fertility));
        return HeightOffset + (float)p.Height;
    }

    /// <inheritdoc/>
    public float Forest(float x, float z) => calls.ThroughWorldhalla
        // Worldhalla's float formula as the game's runtime works it out: in double, rounded to float once at the end.
        ? (float)(WorldhallaForestFactor * (1.0 - (float)calls.Forestation(renderer, x, z)))
        : (float)(ForestFactor * (1.0 - calls.Forestation(renderer, x, z)));

    /// <summary>What Riverheim's renderer gives for a point.</summary>
    /// <param name="Height">The ground's height, metres from the water level.</param>
    /// <param name="Dirt">The mask's dirt.</param>
    /// <param name="Snow">The mask's snow.</param>
    /// <param name="Pave">The mask's paving.</param>
    /// <param name="Lava">The lava.</param>
    /// <param name="Fertility">The fertility.</param>
    internal readonly record struct Point(double Height, double Dirt, double Snow, double Pave, double Lava, double Fertility);

    /// <summary>
    /// The renderer's three calls, compiled once for a loaded Riverheim (by name: no reflection per point), and its
    /// biomes as the game's.
    /// </summary>
    internal sealed class Calls
    {
        /// <summary>
        /// Riverheim's biomes by name, as the game's Heightmap.Biome values (its sub-biomes present themselves as their
        /// parents): Meadows 1, Swamp 2, Mountain 4, Black Forest 8, Plains 16, Ashlands 32, Deep North 64, Ocean 256,
        /// Mistlands 512.
        /// </summary>
        private static readonly Dictionary<string, int> GameBiomes = new(StringComparer.Ordinal)
        {
            ["Meadows"] = 1,
            ["Marsh"] = 1,
            ["Swamp"] = 2,
            ["Mountain"] = 4,
            ["Forest"] = 8,
            ["ForestLowlands"] = 8,
            ["Plains"] = 16,
            ["Ashlands"] = 32,
            ["Lavaplain"] = 32,
            ["DeepNorth"] = 64,
            ["Ocean"] = 256,
            ["Mistlands"] = 512,
            ["Mistglade"] = 512,
        };

        /// <summary>The game's biome for each of Riverheim's values.</summary>
        private readonly Dictionary<int, int> _biomes = [];

        /// <summary>Compiles the calls on a loaded Riverheim's types.</summary>
        /// <param name="renderer">Its WorldRenderer.</param>
        /// <param name="vector">Its Rfloat2 (a point, two doubles).</param>
        /// <param name="biome">Its Biome enum.</param>
        /// <param name="throughWorldhalla">Whether it is a Worldhalla plugin (Riverheim 1.3 and later).</param>
        public Calls(Type renderer, Type vector, Type biome, bool throughWorldhalla)
        {
            ThroughWorldhalla = throughWorldhalla;
            var r = Expression.Parameter(typeof(object), "renderer");
            var x = Expression.Parameter(typeof(double), "x");
            var z = Expression.Parameter(typeof(double), "z");
            var target = Expression.Convert(r, renderer);
            var at = Expression.New(vector.GetConstructor([typeof(double), typeof(double)])!, x, z);
            Expression Call(string name) => Expression.Call(target, renderer.GetMethod(name, [vector])!, at);
            var data = Expression.Variable(renderer.GetMethod("RenderPoint", [vector])!.ReturnType, "data");
            Expression Field(string name) => Expression.Field(data, name);
            var point = Expression.Block(
                [data],
                Expression.Assign(data, Call("RenderPoint")),
                Expression.New(typeof(Point).GetConstructors()[0], Field("height"), Field("dirt"), Field("snow"), Field("pave"), Field("lava"), Field("fertility")));
            Point = Expression.Lambda<Func<object, double, double, Point>>(point, r, x, z).Compile();
            BiomeOf = Expression.Lambda<Func<object, double, double, int>>(Expression.Convert(Call("GetBiome"), typeof(int)), r, x, z).Compile();
            Forestation = Expression.Lambda<Func<object, double, double, double>>(Call("GetForestation"), r, x, z).Compile();
            foreach (object value in Enum.GetValues(biome))
            {
                string name = Enum.GetName(biome, value)!;
                if (!GameBiomes.TryGetValue(name, out int game) && name != "None")
                {
                    RiverheimLibrary.Log($"its biome {name} is not one the add-on knows: drawn as none.");
                }
                _biomes[Convert.ToInt32(value, System.Globalization.CultureInfo.InvariantCulture)] = game;
            }
        }

        /// <summary>Whether Worldhalla answers the game from the renderer (Riverheim 1.3 and later).</summary>
        public bool ThroughWorldhalla { get; }

        /// <summary>The renderer's RenderPoint at a point.</summary>
        public Func<object, double, double, Point> Point { get; }

        /// <summary>The renderer's GetBiome at a point, as Riverheim's value.</summary>
        public Func<object, double, double, int> BiomeOf { get; }

        /// <summary>The renderer's GetForestation at a point.</summary>
        public Func<object, double, double, double> Forestation { get; }

        /// <summary>The game's biome value for one of Riverheim's values (none, 0, for a value it does not have).</summary>
        public int Biome(int value) => _biomes.GetValueOrDefault(value);
    }
}
