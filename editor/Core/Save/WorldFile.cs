namespace TerrainEditor.Save;

/// <summary>
/// The world file (_main.&lt;n&gt;.fwl2) written again with other starting global keys: everything else in it, what a mod or
/// a later game put there included, is kept byte for byte.
/// </summary>
internal static class WorldFile
{
    /// <summary>The first save format whose world file has the keys.</summary>
    private const int KeysSince = 32;

    /// <summary>A world file taken apart around its keys.</summary>
    /// <param name="Before">The package before the keys' count.</param>
    /// <param name="Keys">The keys.</param>
    /// <param name="After">The package after the keys.</param>
    /// <param name="Rest">What follows the package in the file (nothing, as the game writes it).</param>
    internal sealed record Parts(byte[] Before, List<string> Keys, byte[] After, byte[] Rest);

    /// <summary>Takes a world file apart.</summary>
    /// <param name="file">The file's bytes.</param>
    /// <exception cref="InvalidDataException">The file is damaged, or of a game before the keys.</exception>
    internal static Parts Split(byte[] file)
    {
        using var r = new ValheimReader(new MemoryStream(file));
        byte[] package = r.ReadBytes(r.ReadInt());
        using var pkg = new ValheimReader(new MemoryStream(package));
        if (WorldSave.ReadHead(pkg, out _).Version < KeysSince)
        {
            throw new InvalidDataException("the world file is of an older game, without a list of keys");
        }
        int start = (int)pkg.Position;
        var keys = WorldSave.ReadKeys(pkg);
        return new Parts(package[..start], keys, package[(int)pkg.Position..], file[(4 + package.Length)..]);
    }

    /// <summary>The world file with these keys in place of its own.</summary>
    /// <param name="file">The file's bytes.</param>
    /// <param name="keys">The keys, in their order.</param>
    /// <exception cref="InvalidDataException">The file is damaged, or of a game before the keys.</exception>
    internal static byte[] WithKeys(byte[] file, IReadOnlyList<string> keys)
    {
        var parts = Split(file);
        using var written = new MemoryStream();
        using (var w = new BinaryWriter(written, System.Text.Encoding.UTF8, leaveOpen: true))
        {
            w.Write(0);
            w.Write(parts.Before);
            w.Write(keys.Count);
            foreach (string k in keys)
            {
                w.Write(k);
            }
            w.Write(parts.After);
            int length = (int)written.Length - 4;
            w.Write(parts.Rest);
            w.Seek(0, SeekOrigin.Begin);
            w.Write(length);
        }
        return written.ToArray();
    }
}
