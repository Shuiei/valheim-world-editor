using AssetsTools.NET;
using AssetsTools.NET.Extra;

namespace TerrainEditor.App;

/// <summary>
/// The assets the game finds by name (meshes, materials, textures) and the names index.
/// </summary>
public sealed partial class GameBundles
{
    /// <summary>
    /// The kinds of objects <see cref="Named"/> finds: what a model is made of.
    /// </summary>
    private static readonly AssetClassID[] NamedKinds = [AssetClassID.Mesh, AssetClassID.Material, AssetClassID.Texture2D];

    /// <summary>
    /// "kind:name" -&gt; the objects so named (kind: Unity's class id); null until built or read from its kept file.
    /// </summary>
    private Dictionary<string, List<Where>>? _named;

    /// <summary>
    /// The meshes, materials or textures of that name, in every bundle (several: the same name in several bundles, or
    /// twice in one). Asked first, the names are read from every bundle (seconds, once; kept in a file next to the
    /// index until the bundles change).
    /// </summary>
    /// <param name="kind">Mesh, Material or Texture2D.</param>
    /// <param name="name">The object's name (m_Name).</param>
    public IReadOnlyList<Where> Named(AssetClassID kind, string name)
    {
        lock (_sync)
        {
            return EnsureNamed().GetValueOrDefault($"{(int)kind}:{name}") ?? [];
        }
    }

    /// <summary>
    /// The name of a mesh, material or texture; null when it is not there. Nothing else of it is read.
    /// </summary>
    public string? NameAt(Where at)
    {
        lock (_sync)
        {
            if (!_files.ContainsKey(at.Bundle))
            {
                return null;
            }
            var file = Open(at.Bundle).Assets.file;
            return file.GetAssetInfo(at.PathId) is { } info && Array.IndexOf(NamedKinds, (AssetClassID)info.TypeId) >= 0 ? NameOf(file, info) : null;
        }
    }

    /// <summary>The name of an object of <see cref="NamedKinds"/>, null when it has none (or one longer than any).</summary>
    private static string? NameOf(AssetsFile file, AssetFileInfo info)
    {
        // m_Name is a named object's first field: nothing else read.
        var reader = file.Reader;
        reader.Position = info.GetAbsoluteByteOffset(file);
        int n = reader.ReadInt32();
        return n is <= 0 or > 256 ? null : System.Text.Encoding.UTF8.GetString(reader.ReadBytes(n));
    }

    /// <summary>
    /// Makes sure the names are there (see <see cref="Named"/>).
    /// </summary>
    public void EnsureNamesRead()
    {
        lock (_sync)
        {
            EnsureNamed();
        }
    }

    /// <summary>
    /// Where the names are kept: beside the index's file (none when the index is not kept).
    /// </summary>
    private string? NamesFile => _cacheFile == null ? null : Path.Combine(Path.GetDirectoryName(_cacheFile)!, Path.GetFileNameWithoutExtension(_cacheFile) + "-names.json");
}
