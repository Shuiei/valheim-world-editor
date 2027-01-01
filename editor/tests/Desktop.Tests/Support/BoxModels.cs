using System.Numerics;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// Models made in code, and a building of them to export: "box" is a closed box 2 m a side with a picture, its root on its
/// underside, "pane" the same in glass, with a part that only hides the water; no other name has a model.
/// </summary>
internal sealed class BoxModels : ModelStore.ISource
{
    /// <inheritdoc/>
    public string? ObjectName(int prefab) => null;

    /// <inheritdoc/>
    public ModelStore.Model? Model(string name) => name switch
    {
        "box" => new(name, [new ModelStore.Part("cube", 0, "planks", Matrix4x4.Identity), new ModelStore.Part("cube", 1, "planks", Matrix4x4.Identity)], Vector3.One),
        "pane" => new(name, [new ModelStore.Part("cube", 0, "glass", Matrix4x4.Identity), new ModelStore.Part("cube", 1, "hull", Matrix4x4.Identity)], Vector3.One),
        _ => null,
    };

    /// <summary>A box, its underside apart.</summary>
    public ModelStore.MeshData? Mesh(string id)
    {
        float[] vertices = [.. Enumerable.Range(0, 8).SelectMany(c => new float[] { (c & 1) * 2 - 1, (c >> 1 & 1) * 2, (c >> 2 & 1) * 2 - 1, 0, 1, 0, c & 1, c >> 1 & 1 })];
        return new(vertices, [[0, 4, 6, 0, 6, 2, 1, 3, 7, 1, 7, 5, 2, 6, 7, 2, 7, 3, 0, 2, 3, 0, 3, 1, 4, 5, 7, 4, 7, 6], [0, 1, 5, 0, 5, 4]]);
    }

    /// <inheritdoc/>
    public ModelStore.MaterialData Material(string id) => id switch
    {
        "glass" => new(new Vector4(1, 1, 1, 0.4f), null, 0, false, new Vector4(1, 1, 0, 0), true),
        "hull" => new(Vector4.One, null, 0, false, new Vector4(1, 1, 0, 0), HidesWater: true),
        _ => new(Vector4.One, "picture", 0, false, new Vector4(2, 1, 0.5f, 0)),
    };

    /// <inheritdoc/>
    public ModelStore.ImageData? Texture(string id) => new(1, 2, [255, 0, 0, 255, 0, 0, 255, 255]);

    /// <summary>What the view would show of these objects, each by its model's name and its place from the plot's middle.</summary>
    /// <param name="objects">The objects.</param>
    public static GlView.ShownObjects Shown(params (string Model, Vector3 At)[] objects)
    {
        var scene = TestScenes.FlatScene();
        var shown = objects.Select((o, i) => new GlView.ShownObject("A " + o.Model, o.Model,
            new WorldScene.Thing(i, 0, new Vector3(scene.Cx + o.At.X, Workshop.Ground + o.At.Y, scene.Cz + o.At.Z), Vector3.Zero, 1, true), [], false));
        return new GlView.ShownObjects(scene, new ModelStore(new BoxModels()), [.. shown], [.. Enumerable.Repeat(true, 64)], 0, _ => null);
    }
}
