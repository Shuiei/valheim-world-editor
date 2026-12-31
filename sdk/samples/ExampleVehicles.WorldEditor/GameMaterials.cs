using System;
using System.Numerics;
using System.Runtime.CompilerServices;
using ValheimWorldEditor.Sdk;

namespace ExampleVehicles.WorldEditor;

/// <summary>
/// Draws a shape with one of the game's materials (Shape.Material), in editors that can: 1.151.0 on. In an older one the
/// members do not exist and naming them would fail, so they are set in a method of their own, never called there: the
/// shape is then drawn in its colour.
/// </summary>
/// <param name="editorVersion">The editor's version (IExtensionRegistry.EditorVersion).</param>
public sealed class GameMaterials(string editorVersion)
{
    /// <summary>Whether this editor draws shapes with materials, and with textures by their names (Shape.Texture: 1.156.0 on).</summary>
    private readonly bool _known = AtLeast(editorVersion, new Version(1, 151, 0)), _textures = AtLeast(editorVersion, new Version(1, 156, 0));

    /// <summary>Whether the editor is this version or a later one.</summary>
    private static bool AtLeast(string editorVersion, Version version) => Version.TryParse(editorVersion, out var editor) && editor >= version;

    /// <summary>A shape drawn with a material of the game's when the editor knows how, else in a plain colour.</summary>
    /// <param name="corners">Its corners.</param>
    /// <param name="triangles">Its triangles.</param>
    /// <param name="material">The material's name in the game's files.</param>
    /// <param name="uvs">Each corner's place on the material's texture.</param>
    /// <param name="tint">The colour the material is tinted with (white: as the game has it).</param>
    /// <param name="plain">The colour drawn without the material: an older editor, or no Valheim to read it from.</param>
    public Shape Draw(Vector3[] corners, int[] triangles, string material, Vector2[] uvs, Vector4 tint, Vector4 plain)
    {
        var shape = new Shape(corners, triangles, _known ? tint : plain);
        if (_known)
        {
            Dress(shape, material, uvs, plain);
        }
        return shape;
    }

    /// <summary>
    /// A texture by its name (one of the game's, or in the mod's own asset bundle), its clear parts cut out; null when the
    /// editor cannot draw it, for the caller to leave it out.
    /// </summary>
    /// <param name="corners">Its corners.</param>
    /// <param name="triangles">Its triangles.</param>
    /// <param name="texture">The texture's name.</param>
    /// <param name="uvs">Each corner's place on the texture.</param>
    public Shape? Emblem(Vector3[] corners, int[] triangles, string texture, Vector2[] uvs)
    {
        if (!_textures)
        {
            return null;
        }
        var shape = new Shape(corners, triangles, Vector4.One);
        // Clear without the texture: no white square where it cannot be read.
        Dress(shape, null, uvs, new Vector4(1, 1, 1, 0));
        SetTexture(shape, texture);
        return shape;
    }

    /// <summary>Sets a member of 1.156.0: apart from the others, for the editors that have only those.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void SetTexture(Shape shape, string texture) => shape.Texture = texture;

    /// <summary>Sets the members. Never inlined: the runtime looks for them when it first compiles this method.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Dress(Shape shape, string? material, Vector2[] uvs, Vector4 plain)
    {
        shape.Material = material;
        shape.Uvs = uvs;
        shape.PlainColor = plain;
    }
}
