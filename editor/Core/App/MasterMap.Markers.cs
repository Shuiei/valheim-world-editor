using DrawnWorlds;

namespace TerrainEditor.App;

public sealed partial class MasterMap
{
    /// <summary>A place a map may mark: a boss's altar or a trader, laid out once at its marker.</summary>
    /// <remarks>In the order of <see cref="DrawnLand.MarkerPrefabs"/>, which numbers them in a world file.</remarks>
    public enum Marker : byte
    {
        /// <summary>Eikthyr's altar.</summary>
        Eikthyr,
        /// <summary>The Elder's altar.</summary>
        Elder,
        /// <summary>Bonemass's altar.</summary>
        Bonemass,
        /// <summary>Moder's altar.</summary>
        Moder,
        /// <summary>Yagluth's altar.</summary>
        Yagluth,
        /// <summary>The Queen's citadel.</summary>
        Queen,
        /// <summary>Fader's altar.</summary>
        Fader,
        /// <summary>Haldor, the trader.</summary>
        Haldor,
        /// <summary>Hildir, the trader.</summary>
        Hildir,
        /// <summary>The Bog Witch, the trader.</summary>
        BogWitch,
    }

    /// <summary>A marker of the legend: its colour in the picture, the game's location kind, its name's text key and its biome.</summary>
    /// <param name="Marker">The marker.</param>
    /// <param name="R">Red.</param>
    /// <param name="G">Green.</param>
    /// <param name="B">Blue.</param>
    /// <param name="Prefab">The game's location kind it places.</param>
    /// <param name="Key">The text key of its name.</param>
    /// <param name="Biome">The kind of ground the game lays it out on.</param>
    public sealed record MarkerEntry(Marker Marker, byte R, byte G, byte B, string Prefab, string Key, Kind Biome)
    {
        /// <summary>The colour as players type it ("#FFFF00").</summary>
        public string Hex => $"#{R:X2}{G:X2}{B:X2}";
    }

    /// <summary>
    /// The markers, in <see cref="Marker"/> order: full colours, each at least 127 (in RGB, straight-line) from every
    /// colour of the legend, from the start's and from each other, so that a blurred dot is still read as its own.
    /// </summary>
    public static readonly IReadOnlyList<MarkerEntry> Markers =
    [
        new(Marker.Eikthyr, 0xFF, 0xFF, 0x00, DrawnLand.MarkerPrefabs[0], "newWorld.landmark.eikthyr", Kind.Meadows),
        new(Marker.Elder, 0x00, 0xFF, 0x00, DrawnLand.MarkerPrefabs[1], "newWorld.landmark.elder", Kind.BlackForest),
        new(Marker.Bonemass, 0x80, 0xFF, 0x00, DrawnLand.MarkerPrefabs[2], "newWorld.landmark.bonemass", Kind.Swamp),
        new(Marker.Moder, 0x00, 0xFF, 0xFF, DrawnLand.MarkerPrefabs[3], "newWorld.landmark.moder", Kind.Mountain),
        new(Marker.Yagluth, 0xFF, 0x80, 0x00, DrawnLand.MarkerPrefabs[4], "newWorld.landmark.yagluth", Kind.Plains),
        new(Marker.Queen, 0x80, 0x00, 0xFF, DrawnLand.MarkerPrefabs[5], "newWorld.landmark.queen", Kind.Mistlands),
        new(Marker.Fader, 0xFF, 0x00, 0x00, DrawnLand.MarkerPrefabs[6], "newWorld.landmark.fader", Kind.AshLands),
        new(Marker.Haldor, 0x00, 0x00, 0xFF, DrawnLand.MarkerPrefabs[7], "newWorld.landmark.haldor", Kind.BlackForest),
        new(Marker.Hildir, 0xFF, 0x00, 0x80, DrawnLand.MarkerPrefabs[8], "newWorld.landmark.hildir", Kind.Meadows),
        new(Marker.BogWitch, 0x00, 0xFF, 0x80, DrawnLand.MarkerPrefabs[9], "newWorld.landmark.bogWitch", Kind.Swamp),
    ];

    /// <summary>The places marked, each at its cell (column, row): laid out there once, the game placing the rest.</summary>
    public SortedDictionary<Marker, (int Column, int Row)> Marked { get; private init; } = [];

    /// <summary>The marked places as a world file keeps them (<see cref="DrawnLand.Encode"/>).</summary>
    internal (int Kind, int Column, int Row)[] MarkedForFile() => [.. Marked.Select(m => ((int)m.Key, m.Value.Column, m.Value.Row))];

    /// <summary>Marks the places a world file kept (<see cref="DrawnLand.Decode(byte[], out int, out int, out ushort[], out ValueTuple{int, int, int}[])"/>).</summary>
    internal void MarkFromFile((int Kind, int Column, int Row)[] markers)
    {
        foreach (var (kind, column, row) in markers)
        {
            Marked[(Marker)kind] = (column, row);
        }
    }
}
