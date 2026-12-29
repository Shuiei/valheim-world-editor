namespace TerrainEditor.Save;

public sealed partial class WorldSave
{
    /// <summary>
    /// A world of a few objects only, from their saved bytes: the part of a save the work recovered after a crash was
    /// made on (the save itself may be gone). Each object's id is its place in the list; it is in no folder, and its
    /// objects' bytes are read from memory.
    /// </summary>
    /// <param name="objects">The objects: the save format each was written in, and its bytes.</param>
    /// <exception cref="InvalidDataException">An object's bytes are not one whole object.</exception>
    public static WorldSave OfObjects(IReadOnlyList<(int WorldVersion, byte[] Bytes)> objects)
    {
        byte[] all = [.. objects.SelectMany(o => o.Bytes)];
        WorldSave save = new() { Directory = "", SaveNumber = 0, LiveBytes = all };
        // One file for each format: an object is read, and copied, as its file's format says.
        var files = new Dictionary<int, ChunkFile>();
        using ValheimReader pkg = new(new MemoryStream(all));
        long end = 0;
        foreach (var (version, bytes) in objects)
        {
            if (!files.TryGetValue(version, out ChunkFile? file))
            {
                files[version] = file = new ChunkFile { Chunk = 0, Size = 0, Version = 0, IndexCount = 0, WorldVersion = version, Length = all.Length };
                save.Chunks.Add(file);
            }
            save.ReadZdo(pkg, version, file);
            file.Count++;
            save.ObjectCount++;
            end += bytes.Length;
            if (pkg.Position != end)
            {
                throw new InvalidDataException($"object {save.ObjectCount - 1} does not end where its bytes do");
            }
        }
        save.ChunkCount = save.Chunks.Count;
        return save;
    }
}
