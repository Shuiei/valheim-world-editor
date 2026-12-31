using System.Collections.Concurrent;
using System.Text.Json;

namespace TerrainEditor.App;

/// <summary>
/// Copying the mods' bundles into the data folder, and re-packing each LZMA bundle as LZ4 so GameBundles reads it in place.
/// </summary>
public static partial class ModBundles
{
    /// <summary>The bundles copied at once: only two, as each is held whole in memory, unpacked too.</summary>
    private static readonly ParallelOptions AtOnce = new() { MaxDegreeOfParallelism = 2 };

    /// <summary>
    /// Copies the bundles into <see cref="Folder"/> (emptied first), unless the stamp says they are there already.
    /// </summary>
    private static void Copy(List<Source> sources, string stamp)
    {
        bool same = File.Exists(StampFile) && File.ReadAllText(StampFile) == stamp && Directory.Exists(Folder);
        // The same sources as last time: only those that could not be copied then are tried again (a passing
        // error), the rest stays as copied.
        var retry = same && File.Exists(FailedFile) ? (JsonSerializer.Deserialize<List<string>>(File.ReadAllText(FailedFile)) ?? []).ToHashSet(StringComparer.Ordinal) : [];
        if (same && retry.Count == 0)
        {
            return;
        }
        if (!same)
        {
            if (Directory.Exists(Folder))
            {
                Directory.Delete(Folder, true);
            }
            Directory.CreateDirectory(Folder);
        }
        var failed = new ConcurrentBag<string>();
        Parallel.ForEach(sources.Where(s => !same || retry.Contains(s.Name)), AtOnce, s =>
        {
            try
            {
                byte[] bytes = s.Resource == null ? File.ReadAllBytes(s.Path) : FromDll(s.Path, s.Resource) ?? [];
                if (bytes.Length > 0)
                {
                    File.WriteAllBytes(Path.Combine(Folder, s.Name), Lz4(bytes));
                }
            }
            // Whatever a damaged or unusual bundle makes the reader throw: that bundle alone is left out (the others
            // still go), else no mod's model would be drawn; it is tried again next time.
            catch (Exception e) when (e is not OutOfMemoryException)
            {
                Log.Caught(e, $"copying the mod bundle {s.Name} (left out, tried again next time)");
                failed.Add(s.Name);
            }
        });
        SafeFile.WriteAllText(StampFile, stamp);
        if (!failed.IsEmpty)
        {
            SafeFile.WriteAllText(FailedFile, JsonSerializer.Serialize(failed.Order(StringComparer.Ordinal)));
        }
        else if (File.Exists(FailedFile))
        {
            File.Delete(FailedFile);
        }
        int left = failed.Count;
        Console.WriteLine($"mod bundles: {sources.Count - left} copied into {Folder}{(left > 0 ? $", {left} not (tried again next time)" : "")}.");
    }
}
