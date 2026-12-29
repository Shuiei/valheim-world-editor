using System.Numerics;
using Silk.NET.OpenGL;
using TerrainEditor.App;

namespace TerrainEditor.Desktop;

// The batch of the shapes drawn with one material: its own vertex and index buffers, one instance where it is.
public sealed partial class GlView
{
    /// <summary>The materials of the mods' extensions' shapes: the game's they name, and their own pictures.</summary>
    private readonly ShapeLooks _shapeLooks;

    /// <summary>
    /// Makes the batch of the triangles gathered for one material: its own buffers, drawn once where they are.
    /// </summary>
    /// <param name="kind">The View kind of the shapes.</param>
    /// <param name="material">The material of the shapes.</param>
    /// <param name="mesh">The triangles.</param>
    private unsafe Batch MakeShapeBatch(ObjectKind kind, ModelStore.MaterialData material, ShapeMesh mesh)
    {
        var b = new Batch
        {
            Kind = kind,
            Material = material,
            IndexCount = mesh.Triangles.Length,
            Instances = 1,
            // A cell past the area's: never culled.
            Cells = [(int.MaxValue, 0, 1)],
            Size = 1000,
            OwnVbo = _own.Buffer(),
            OwnEbo = _own.Buffer(),
            Vao = _own.VertexArray(),
            InstanceVbo = _own.Buffer(),
        };
        _gl.BindVertexArray(b.Vao);
        _gl.BindBuffer(BufferTargetARB.ArrayBuffer, b.OwnVbo);
        fixed (ShapeMesh.Corner* p = mesh.Corners)
        {
            _gl.BufferData(BufferTargetARB.ArrayBuffer, (nuint)mesh.Corners.Length * (nuint)sizeof(ShapeMesh.Corner), p, BufferUsageARB.StaticDraw);
        }
        SetUpVertexLayout();
        _gl.BindBuffer(BufferTargetARB.ElementArrayBuffer, b.OwnEbo);
        fixed (uint* p = mesh.Triangles)
        {
            _gl.BufferData(BufferTargetARB.ElementArrayBuffer, (nuint)mesh.Triangles.Length * sizeof(uint), p, BufferUsageARB.StaticDraw);
        }
        // One instance where it is (no tint).
        _gl.BindBuffer(BufferTargetARB.ArrayBuffer, b.InstanceVbo);
        var one = Matrix4x4.Identity;
        _gl.BufferData(BufferTargetARB.ArrayBuffer, 64, &one, BufferUsageARB.StaticDraw);
        SetUpInstances();
        _gl.BindVertexArray(0);
        return b;
    }

    /// <summary>Deletes the buffers of a batch made by <see cref="MakeShapeBatch"/>.</summary>
    private void DeleteShapeBatch(Batch b)
    {
        _own.DeleteVertexArray(b.Vao);
        _own.DeleteBuffer(b.InstanceVbo);
        _own.DeleteBuffer(b.OwnVbo);
        _own.DeleteBuffer(b.OwnEbo);
    }

    /// <summary>Lets go of a texture the shapes' looks claimed and could not read (ShapeLooks): another loader may.</summary>
    private void ReleaseTexture(string file)
    {
        lock (_textures)
        {
            _claimed.Remove(file);
        }
    }
}
