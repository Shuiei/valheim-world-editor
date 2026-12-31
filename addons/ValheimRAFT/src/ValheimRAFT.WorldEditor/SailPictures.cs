using System.Numerics;
using ValheimWorldEditor.Sdk;

namespace ValheimRAFT.WorldEditor;

/// <summary>A picture a sail's cloth can have, as a material that has it.</summary>
/// <param name="Material">The material's name, in the game's files or the mod's.</param>
/// <param name="Edge">What it does past its edges.</param>
/// <param name="Scale">The material's own scale of it, which the mod replaces with the sail's.</param>
/// <param name="Offset">The material's own offset, likewise.</param>
internal sealed record SailPicture(string Material, Edge Edge, Vector2 Scale, Vector2 Offset)
{
    /// <summary>A place on the picture, as the material wants it to come out there: its own scale and offset undone.</summary>
    public Vector2 Undo(Vector2 place) => (place - Offset) / Scale;
}

/// <summary>
/// The pictures and patterns the mod offers for its custom sails. Its own cloth and the three sails of the game's it
/// offers are read as materials; its patterns are two squares by two, painted or bare, so they are made here.
/// </summary>
internal static class SailPictures
{
    /// <summary>The mod's own sailcloth, which a sail also has when its picture is unknown.</summary>
    private static readonly SailPicture Own = new("SailMat", Edge.Stretches, Vector2.One, Vector2.Zero);

    /// <summary>The longship's sail, the raft's hide and the Drakkar's sail (the picture turned and stretched by its material).</summary>
    private static readonly SailPicture Longship = Game("sail"), Raft = Game("sail_brown"),
        Drakkar = new("ashlandshipsail_mat", Edge.Repeats, new Vector2(-1, 1.27f), new Vector2(0, -0.13f));

    /// <summary>The game's pictures by the hash of their own names, as a sail with a cloth of its own keeps them.</summary>
    private static readonly Dictionary<int, SailPicture> ByName = new()
    {
        [GameHash.Of("sail_diffuse")] = Longship,
        [GameHash.Of("sail_hide")] = Raft,
        [GameHash.Of("ashlandsshipsail_d")] = Drakkar,
    };

    /// <summary>A pattern's picture, 64 pixels by 64: white where it is painted, clear where the cloth shows.</summary>
    private static readonly byte[]
        Checker = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAEAAAABAAQMAAACQp+OdAAAABlBMVEX///////9VfPVsAAAAAnRSTlMA/1uRIrUAAAAWSURBVHjaY/gPBAwgMMrAyhgNCLwMAPMC/wGPVcAoAAAAAElFTkSuQmCC"),
        Dot = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAEAAAABAAQMAAACQp+OdAAAABlBMVEX///////9VfPVsAAAAAnRSTlMA/1uRIrUAAAAXSURBVHjaY/gPBAwgMMrAyQBzRhnYGACuSX6QubU+0AAAAABJRU5ErkJggg=="),
        SmallDot = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAEAAAABAAQMAAACQp+OdAAAABlBMVEX///////9VfPVsAAAAAnRSTlMA/1uRIrUAAAAWSURBVHjaY2AAgv9AwDDKwMkYBTgBADfKf4HwphQRAAAAAElFTkSuQmCC"),
        Stripe = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAEAAAABAAQMAAACQp+OdAAAABlBMVEX///////9VfPVsAAAAAnRSTlMA/1uRIrUAAAAUSURBVHjaY2AYBXjBfygYZWBlAAB6of8B8EDF/AAAAABJRU5ErkJggg==");

    /// <summary>The patterns by the hash of their names, but the stripe.</summary>
    private static readonly Dictionary<int, byte[]> Patterns = new()
    {
        [GameHash.Of("checker")] = Checker,
        [GameHash.Of("dot")] = Dot,
        [GameHash.Of("dot2")] = SmallDot,
    };

    /// <summary>The mod's own logos by the hash of their names, as its files name their textures since its version 6.</summary>
    private static readonly Dictionary<int, string> Logos = new()
    {
        [GameHash.Of("pirate_skull")] = "pirate_skull_uncompressed",
        [GameHash.Of("stag")] = "stag",
    };

    /// <summary>The texture of a logo of the mod's own, by the hash of its name; null when it is another.</summary>
    public static string? Logo(int name) => Logos.TryGetValue(name, out string? logo) ? logo : null;

    /// <summary>What the mod makes a sail of (<see cref="Keys.SailMaterial"/>); null: a cloth of its own, painted.</summary>
    public static SailPicture? Of(int material) => material switch
    {
        1 => Longship,
        2 => Drakkar,
        3 => Raft,
        _ => null,
    };

    /// <summary>The picture of a cloth of its own, by the hash of its name; the mod's sailcloth when it is another.</summary>
    public static SailPicture Named(int name) => ByName.TryGetValue(name, out var picture) ? picture : Own;

    /// <summary>A pattern, by the hash of its name; the stripe, which the mod's material has, when it is another.</summary>
    public static byte[] Pattern(int name) => Patterns.TryGetValue(name, out byte[]? pattern) ? pattern : Stripe;

    /// <summary>A sail of the game's whose material lays its picture as it is.</summary>
    private static SailPicture Game(string material) => new(material, Edge.Repeats, Vector2.One, Vector2.Zero);
}
