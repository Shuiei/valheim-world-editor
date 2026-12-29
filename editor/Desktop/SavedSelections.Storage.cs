namespace TerrainEditor.Desktop;

// The file: read whole (a broken one kept aside), and written through a temporary file (PerWorldFile).
public static partial class SavedSelections
{
    /// <summary>selections.json, a list of saved selections for each world.</summary>
    private static readonly PerWorldFile<Saved> Kept = new("selections.json", () => FilePath, s => s.Name != null && s.Items != null);

    /// <summary>
    /// Every world's saved selections, by world name; null when the file could not be read, or kept aside when broken: it
    /// must not be written over (<see cref="PerWorldFile{T}.Read"/>).
    /// </summary>
    private static Dictionary<string, List<Saved>>? LoadAll() => Kept.Read(out _);

    /// <summary>Writes every world's saved selections; false when the file could not be written.</summary>
    private static bool SaveAll(Dictionary<string, List<Saved>> all) => Kept.Write(all);
}
