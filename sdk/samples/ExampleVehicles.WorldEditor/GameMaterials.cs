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
    /// <summary>Whether this editor draws shapes with materials.</summary>
    private readonly bool _known = Version.TryParse(editorVersion, out var editor) && editor >= new Version(1, 151, 0);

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

    /// <summary>Sets the members. Never inlined: the runtime looks for them when it first compiles this method.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Dress(Shape shape, string material, Vector2[] uvs, Vector4 plain)
    {
        shape.Material = material;
        shape.Uvs = uvs;
        shape.PlainColor = plain;
    }
}
