using AssetsTools.NET;

namespace TerrainEditor.App;

/// <summary>
/// Unity's own meshes, which prefabs use without any bundle holding them.
/// </summary>
public sealed partial class GameBundles
{
    /// <summary>
    /// The file Unity keeps its own meshes in, inside the program: the bundle of the meshes found in none (see
    /// <see cref="BuiltInName"/>).
    /// </summary>
    public const string BuiltIn = "unity default resources";

    /// <summary>Unity's own meshes by their path ids, the same in every version, and their names.</summary>
    private static readonly Dictionary<long, string> BuiltInMeshes = new()
    {
        [10202] = "Cube",
        [10206] = "Cylinder",
        [10207] = "Sphere",
        [10208] = "Capsule",
        [10209] = "Plane",
        [10210] = "Quad",
    };

    /// <summary>The name of the mesh of Unity's own at a place, null when it is not one of them.</summary>
    public static string? BuiltInName(Where at) => at.Bundle == BuiltIn ? BuiltInMeshes.GetValueOrDefault(at.PathId) : null;

    /// <summary>A reference to one of Unity's own meshes, null when it is to anything else.</summary>
    private Where? BuiltInMesh(string bundle, AssetTypeValueField pptr)
    {
        int file = pptr["m_FileID"].AsInt;
        long pid = pptr["m_PathID"].AsLong;
        var externals = Open(bundle).Assets.file.Metadata.Externals;
        return file > 0 && file <= externals.Count && BuiltInMeshes.ContainsKey(pid) && externals[file - 1].PathName.EndsWith(BuiltIn, StringComparison.OrdinalIgnoreCase)
            ? new Where(BuiltIn, pid) : null;
    }
}
