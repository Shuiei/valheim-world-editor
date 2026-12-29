using System.Globalization;
using TerrainEditor.Save;

namespace TerrainEditor.App;

/// <summary>An object's values as text, the way the Inspector shows them and ZdoData.Set takes them.</summary>
public static partial class ObjectData
{
    /// <summary>Every value of an object but its byte arrays, as text, each with its section and data key.</summary>
    /// <param name="z">The object's data.</param>
    public static IEnumerable<(string Section, int Key, string Value)> Texts(ZdoData z) =>
    [
        .. z.FloatList.Select(f => ("floats", f.Key, Number(f.Value))),
        .. z.Vec3List.Select(f => ("vec3", f.Key, $"{Number(f.Value.X)} {Number(f.Value.Y)} {Number(f.Value.Z)}")),
        .. z.QuatList.Select(f => ("quats", f.Key, $"{Number(f.Value.X)} {Number(f.Value.Y)} {Number(f.Value.Z)} {Number(f.Value.W)}")),
        .. z.IntList.Select(f => ("ints", f.Key, f.Value.ToString(CultureInfo.InvariantCulture))),
        .. z.LongList.Select(f => ("longs", f.Key, f.Value.ToString(CultureInfo.InvariantCulture))),
        .. z.StringList.Select(f => ("strings", f.Key, f.Value)),
    ];

    /// <summary>One value of an object as text; null when it has none (or it is a byte array).</summary>
    /// <param name="z">The object's data.</param>
    /// <param name="section">The value's section.</param>
    /// <param name="key">Its data key.</param>
    public static string? TextOf(ZdoData z, string section, int key) =>
        Texts(z).Where(t => t.Section == section && t.Key == key).Select(t => t.Value).FirstOrDefault();

    /// <summary>A number as text that reads back to the same value, whatever the culture.</summary>
    private static string Number(float v) => v.ToString("R", CultureInfo.InvariantCulture);
}
