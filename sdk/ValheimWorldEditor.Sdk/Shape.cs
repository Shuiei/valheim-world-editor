using System.Numerics;

namespace ValheimWorldEditor.Sdk;

/// <summary>
/// Triangles drawn for an object, in its own frame (metres; x right, y up, z forward, as the game's local
/// space; or in the world's, see <see cref="WorldSpace"/>), in one colour, or with one of the game's materials
/// (<see cref="Material"/>), a texture (<see cref="Texture"/>) or a picture of the mod's own (<see cref="Picture"/>) as the game's own pieces are drawn.
/// </summary>
public sealed class Shape
{
    /// <summary>A shape.</summary>
    /// <param name="vertices">Its corners, in the object's frame.</param>
    /// <param name="triangles">Three corner indices per triangle, wound clockwise seen from the front (Unity's way).</param>
    /// <param name="color">Its colour, red, green, blue and alpha from 0 to 1 (alpha below 1: see-through).</param>
    public Shape(Vector3[] vertices, int[] triangles, Vector4 color)
    {
        Vertices = vertices;
        Triangles = triangles;
        Color = color;
    }

    /// <summary>Its corners, in the object's frame.</summary>
    public Vector3[] Vertices { get; }

    /// <summary>Three corner indices per triangle, wound clockwise seen from the front.</summary>
    public int[] Triangles { get; }

    /// <summary>
    /// Its colour, red, green, blue and alpha from 0 to 1. With a <see cref="Material"/>, a <see cref="Texture"/> or a
    /// <see cref="Picture"/> it tints them: white leaves them as they are, any other colour multiplies them, as Unity's <c>Material.color</c>
    /// does (a channel may go above 1, to brighten).
    /// </summary>
    public Vector4 Color { get; }

    /// <summary>Seen from both sides (a sail, a cloth); else only from the front.</summary>
    public bool BothSides { get; set; }

    /// <summary>
    /// Its corners are world positions (a rope from this object to another), not in the object's frame: the object's
    /// place, turn and size are not applied.
    /// </summary>
    public bool WorldSpace { get; set; }

    /// <summary>
    /// The way the surface faces at each corner (as many as the corners, in their frame), for smooth shading; null: every
    /// triangle is flat. Since editor 1.151.0.
    /// </summary>
    public Vector3[]? Normals { get; set; }

    /// <summary>
    /// Each corner's place on the texture (as many as the corners), Unity's way: 0, 0 is the picture's bottom left, 1, 1
    /// its top right, and it repeats beyond. The material's own scale and offset are applied on top, as in the game. Null:
    /// 0, 0 everywhere. Since editor 1.151.0.
    /// </summary>
    public Vector2[]? Uvs { get; set; }

    /// <summary>
    /// The material it is drawn with, by its name in Unity ("woodwall", "stone_mat"): one of the game's, read from the
    /// player's own Valheim, else one in the mods' asset bundles. Its texture, colour, cut-out and see-through are used
    /// as for the game's own pieces. Null, not found, or no Valheim on the computer: the plain colour
    /// (<see cref="PlainColor"/>). Since editor 1.151.0.
    /// </summary>
    public string? Material { get; set; }

    /// <summary>
    /// A picture of the mod's own to draw it with, in place of the material's texture (or without any material). Since
    /// editor 1.151.0.
    /// </summary>
    public ShapePicture? Picture { get; set; }

    /// <summary>
    /// The texture it is drawn with, by its name in Unity: one of the game's, read from the player's own Valheim, else one
    /// in the mods' asset bundles. In place of the material's texture, or without any material; a <see cref="Picture"/>
    /// comes before it. Without a material it is cut out where it is less than half opaque, as a picture is. Not found: as
    /// though none were named. Since editor 1.156.0.
    /// </summary>
    public string? Texture { get; set; }

    /// <summary>
    /// The colour drawn while neither <see cref="Material"/> nor a texture can be (no Valheim on the computer,
    /// a name the game no longer has, the game's look switched off); null: <see cref="Color"/>. Give one whenever
    /// <see cref="Color"/> is a tint: untextured, a white tint is a white object. Since editor 1.151.0.
    /// </summary>
    public Vector4? PlainColor { get; set; }
}
