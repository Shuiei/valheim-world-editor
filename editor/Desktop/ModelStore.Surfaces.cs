using System.Numerics;
using TerrainEditor.App;

namespace TerrainEditor.Desktop;

/// <summary>
/// The materials and textures of the models, as the store hands them to the renderer.
/// </summary>
public sealed partial class ModelStore
{
    /// <summary>
    /// A material by id; plain white and opaque when it could not be read.
    /// </summary>
    public MaterialData Material(string id)
    {
        try
        {
            return _source.Material(id);
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            Log.CaughtBrief(e, $"reading the material {id}");
            return new MaterialData(Vector4.One, null, 0, false, new Vector4(1, 1, 0, 0));
        }
    }

    /// <summary>
    /// The id of the material a mod's extension names, always the same one when several have that name; null when there
    /// is none or the names could not be read. Run off the UI thread: the first time, the names are read from every
    /// bundle (seconds; kept in a file after).
    /// </summary>
    /// <param name="name">Its name in Unity.</param>
    public string? MaterialNamed(string name)
    {
        try
        {
            return _source.MaterialNamed(name);
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            Log.CaughtBrief(e, "finding a material by its name");
            return null;
        }
    }

    /// <summary>The id of the texture a mod's extension names, found as <see cref="MaterialNamed"/> finds a material.</summary>
    /// <param name="name">Its name in Unity.</param>
    /// <param name="cut">Whether it is drawn cut out.</param>
    public string? TextureNamed(string name, bool cut)
    {
        try
        {
            return _source.TextureNamed(name, cut);
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            Log.CaughtBrief(e, "finding a texture by its name");
            return null;
        }
    }

    /// <summary>The name in Unity of the material or texture with that id, or the id when it has none that can be read.</summary>
    /// <param name="id">Its id.</param>
    public string NameOf(string id)
    {
        try
        {
            return _source.NameOf(id) is { Length: > 0 } name ? name : id;
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            Log.CaughtBrief(e, $"reading the name of {id}");
            return id;
        }
    }

    /// <summary>
    /// A texture's pixels, RGBA, the bottom row first (as Unity keeps them); null when it could not be read.
    /// </summary>
    public ImageData? LoadTexture(string id)
    {
        try
        {
            return _source.Texture(id);
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            Log.CaughtBrief(e, $"reading the texture {id}");
            return null;
        }
    }
}
