using System.IO.Compression;
using System.Text;

namespace WorldEditor.Tests;

/// <summary>
/// PNG pictures of any header made in code, for the kinds the editor reads but does not write (gray, palette, 16-bit
/// colour) and the damaged ones it refuses. The checksums are left zero: the reader does not check a chunk's.
/// </summary>
public static class TestPng
{
    /// <summary>A PNG picture of this header, its rows unfiltered.</summary>
    /// <param name="width">Its width, as its header says.</param>
    /// <param name="height">Its height, as its header says.</param>
    /// <param name="depth">Bits per channel.</param>
    /// <param name="colour">The colour type (0 gray, 2 RGB, 3 palette, 4 gray with alpha, 6 RGB with alpha).</param>
    /// <param name="palette">Its palette chunk's bytes, or null for none.</param>
    /// <param name="rows">The rows' bytes.</param>
    public static byte[] Make(int width, int height, int depth, int colour, byte[]? palette, params byte[][] rows)
    {
        using MemoryStream raw = new();
        using (ZLibStream z = new(raw, CompressionLevel.Fastest, leaveOpen: true))
        {
            foreach (byte[] row in rows)
            {
                z.WriteByte(0);
                z.Write(row);
            }
        }
        return
        [
            137, 80, 78, 71, 13, 10, 26, 10,
            .. Chunk("IHDR", [.. BigEndian(width), .. BigEndian(height), (byte)depth, (byte)colour, 0, 0, 0]),
            .. palette == null ? [] : Chunk("PLTE", palette),
            .. Chunk("IDAT", raw.ToArray()),
            .. Chunk("IEND", []),
        ];
    }

    /// <summary>A chunk: its data's length, its type, its data and a checksum of zero.</summary>
    public static byte[] Chunk(string type, byte[] data) => [.. BigEndian(data.Length), .. Encoding.ASCII.GetBytes(type), .. data, 0, 0, 0, 0];

    private static byte[] BigEndian(int v) => [(byte)(v >> 24), (byte)(v >> 16), (byte)(v >> 8), (byte)v];
}
