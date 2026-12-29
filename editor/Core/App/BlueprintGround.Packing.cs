using System.Buffers.Binary;
using System.Globalization;
using System.IO.Compression;

namespace TerrainEditor.App;

/// <summary>
/// How a blueprint's ground is packed in its line: ten bytes a point, compressed (zlib, whose checksum tells damaged data)
/// and in base64. The bytes are kept by kind, all points' first ones, then all their second ones..., which compresses
/// far better: what the point has (flags), the four bytes of its height's difference from the point before, its weight
/// and its four paint values.
/// </summary>
public sealed partial class BlueprintGround
{
    /// <summary>Bytes a point takes unpacked.</summary>
    internal const int PointBytes = 10;

    /// <summary>The flag of a point with ground; the four below it say which of its paint values are painted.</summary>
    private const int HasHeight = 1 << 4;

    /// <summary>The line for the blueprint's file.</summary>
    public string Line()
    {
        int n = W * H;
        byte[] raw = new byte[n * PointBytes];
        int before = 0;
        Span<byte> four = stackalloc byte[4];
        for (int i = 0; i < n; i++)
        {
            int flags = 0;
            if (Rel[i] != None)
            {
                flags = HasHeight;
                int d = Rel[i] - before;
                before = Rel[i];
                // Small differences either way as small numbers, so their upper bytes are 0.
                BinaryPrimitives.WriteInt32LittleEndian(four, (d << 1) ^ (d >> 31));
                for (int k = 0; k < 4; k++)
                {
                    raw[n * (1 + k) + i] = four[k];
                }
            }
            raw[n * 5 + i] = (byte)Math.Clamp(Wt[i], 0, 255);
            for (int c = 0; c < 4; c++)
            {
                int paint = Pnt[i * 4 + c];
                if (paint >= 0)
                {
                    flags |= 1 << c;
                    raw[n * (6 + c) + i] = (byte)Math.Min(paint, 255);
                }
            }
            raw[i] = (byte)flags;
        }
        return LineOf(W, H, raw);
    }

    /// <summary>A line of a size and unpacked bytes, whatever they are (the fuzzing makes damaged ones with it).</summary>
    /// <param name="w">The grid's width.</param>
    /// <param name="h">The grid's depth.</param>
    /// <param name="raw">The bytes to pack.</param>
    internal static string LineOf(int w, int h, ReadOnlySpan<byte> raw)
    {
        using var packed = new MemoryStream();
        using (var z = new ZLibStream(packed, CompressionLevel.Optimal, leaveOpen: true))
        {
            z.Write(raw);
        }
        return string.Create(CultureInfo.InvariantCulture, $"{Header}{Version};{w};{h};") + Convert.ToBase64String(packed.GetBuffer(), 0, (int)packed.Length);
    }

    /// <summary>Reads a line. What it unpacks to is as long as its size says, 15 MB at most, or it is refused.</summary>
    /// <param name="line">The line, trimmed.</param>
    /// <exception cref="InvalidDataException">It is no such line, one of a newer editor, or damaged.</exception>
    public static BlueprintGround Read(string line)
    {
        if (!line.StartsWith(Header, StringComparison.Ordinal))
        {
            throw new InvalidDataException("it is no ground");
        }
        if (Sizes(line, out int w, out int h, out int at) is { } problem)
        {
            throw new InvalidDataException(problem);
        }
        byte[] packed = new byte[(line.Length - at) / 4 * 3 + 3];
        if (!Convert.TryFromBase64Chars(line.AsSpan(at), packed, out int length))
        {
            throw new InvalidDataException("its data is damaged (not base64)");
        }
        byte[] raw = new byte[w * h * PointBytes];
        return Fills(raw, packed.AsMemory(0, length)) ? Unpack(w, h, raw) : throw new InvalidDataException($"its data is damaged (not {w} × {h} points)");
    }

    /// <summary>Unpacks bytes.</summary>
    /// <param name="raw">Where they go.</param>
    /// <param name="packed">The packed bytes.</param>
    /// <returns>Whether they fill <paramref name="raw"/>, no more and no less.</returns>
    /// <exception cref="InvalidDataException">They are damaged.</exception>
    private static bool Fills(byte[] raw, ReadOnlyMemory<byte> packed)
    {
        using var z = new ZLibStream(new MemoryStream(packed.ToArray()), CompressionMode.Decompress);
        try
        {
            // One byte more is asked for: there must be none, and the checksum is only looked at once the end is reached.
            return z.ReadAtLeast(raw, raw.Length, throwOnEndOfStream: false) == raw.Length && z.ReadByte() < 0;
        }
        catch (InvalidDataException ex)
        {
            // zlib's own words say nothing of a blueprint.
            throw new InvalidDataException("its data is damaged", ex);
        }
    }

    /// <summary>The ground of unpacked bytes.</summary>
    /// <exception cref="InvalidDataException">A point's flags or height are none the editor writes, or no point has ground.</exception>
    private static BlueprintGround Unpack(int w, int h, byte[] raw)
    {
        int n = w * h;
        int[] rel = new int[n], wt = new int[n], pnt = new int[n * 4];
        long height = 0;
        bool any = false;
        for (int i = 0; i < n; i++)
        {
            int flags = raw[i];
            if (flags >= HasHeight << 1)
            {
                throw new InvalidDataException("its data is damaged (a point is not one)");
            }
            rel[i] = None;
            if ((flags & HasHeight) != 0)
            {
                uint d = raw[n + i] | (uint)raw[n * 2 + i] << 8 | (uint)raw[n * 3 + i] << 16 | (uint)raw[n * 4 + i] << 24;
                height += (int)(d >> 1) ^ -(int)(d & 1);
                if (Math.Abs(height) > MaxHeight || height == None)
                {
                    throw new InvalidDataException("its data is damaged (a height is out of range)");
                }
                rel[i] = (int)height;
                any = true;
            }
            wt[i] = raw[n * 5 + i];
            for (int c = 0; c < 4; c++)
            {
                pnt[i * 4 + c] = (flags & 1 << c) != 0 ? raw[n * (6 + c) + i] : -255;
            }
        }
        return any ? new BlueprintGround { W = w, H = h, Rel = rel, Wt = wt, Pnt = pnt } : throw new InvalidDataException("it holds no ground");
    }
}
