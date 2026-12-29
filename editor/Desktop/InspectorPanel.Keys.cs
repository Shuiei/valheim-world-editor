using System.Globalization;
using TerrainEditor.App;
using TerrainEditor.Terrain;

namespace TerrainEditor.Desktop;

public sealed partial class InspectorPanel
{
    /// <summary>The contents in a short text form, to tell whether they changed.</summary>
    private string ItemsKey() => Items == null ? "" : string.Join(";", Items.Select(i => $"{i.Name},{i.Stack},{i.Quality},{i.Durability},{i.X},{i.Y}"));

    /// <summary>The stand's items and orientation or pose in a short text form, to tell whether they changed.</summary>
    private string StandKey() => Stand == null ? "" : string.Join(";", Stand.Select(r => $"{r.Name},{r.Quality},{r.Variant}")) + "|" + StandWay.ToString(CultureInfo.InvariantCulture);

    /// <summary>A value's label: the plain one, else a mod's manifest's, else its name, else its key's hash.</summary>
    private static string Label(Field f) => NameOf(f.Key);

    /// <summary>The label of a data key (<see cref="Label"/>).</summary>
    /// <param name="key">The key's hash.</param>
    internal static string NameOf(int key) => ZdoKeys.NameOf(key) is { } n ? PlainLabel(n) ?? ModManifests.DataOf(n)?.Label ?? n : $"#{key}";

    /// <summary>Whether a mod's manifest asks for a value to be shown only.</summary>
    /// <param name="key">The value's key.</param>
    internal static bool IsReadOnly(int key) => ModManifests.DataOf(ZdoKeys.NameOf(key))?.ReadOnly == true;
}
