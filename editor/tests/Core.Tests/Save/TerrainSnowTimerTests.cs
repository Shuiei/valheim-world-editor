using System.IO.Compression;
using System.Numerics;
using TerrainEditor.Editing;
using TerrainEditor.Save;
using Xunit;

namespace WorldEditor.Tests;

/// <summary>
/// The ground data's snow timer (data version 2): read, written back as the world had it, and 0 in older data.
/// </summary>
public class TerrainSnowTimerTests
{
    private static ZoneEdit Raised()
    {
        var e = new ZoneEdit(2, -1);
        e.Modified[10] = true;
        e.Level[10] = 1.5f;
        return e;
    }

    [Fact]
    public void TheSnowTimerIsWrittenAndReadBack()
    {
        var z = TerrainZone.Decode(new Vector3(128, 0, -64), 0, WorldWriter.EncodeTerrain(Raised(), 98765.25));

        Assert.Equal(98765.25, z.SnowTimer);
        Assert.Equal(1.5f, z.LevelDelta[10]);
    }

    [Fact]
    public void DataOfVersionOneHasNoSnowTimer()
    {
        // The same data as version 1 wrote it: no timer at the end.
        byte[] raw = Unpacked(WorldWriter.EncodeTerrain(Raised()))[..^8];
        BitConverter.GetBytes(1).CopyTo(raw, 0);

        var z = TerrainZone.Decode(new Vector3(128, 0, -64), 0, Packed(raw));

        Assert.Equal(0, z.SnowTimer);
        Assert.Equal(1.5f, z.LevelDelta[10]);
    }

    [Fact]
    public void DataOfVersionTwoWithoutItsTimerIsStillRead()
    {
        // Version 2 written with the old layout (a mod's): read as it is, without a timer, not dropped as damaged.
        byte[] raw = Unpacked(WorldWriter.EncodeTerrain(Raised()))[..^8];

        var z = TerrainZone.Decode(new Vector3(128, 0, -64), 0, Packed(raw));

        Assert.Equal(0, z.SnowTimer);
        Assert.Equal(1.5f, z.LevelDelta[10]);
    }

    /// <summary>Terrain data unzipped.</summary>
    private static byte[] Unpacked(byte[] data)
    {
        using var gz = new GZipStream(new MemoryStream(data), CompressionMode.Decompress);
        using var ms = new MemoryStream();
        gz.CopyTo(ms);
        return ms.ToArray();
    }

    /// <summary>Terrain data zipped as the game keeps it.</summary>
    private static byte[] Packed(byte[] raw)
    {
        using var packed = new MemoryStream();
        using (var gz = new GZipStream(packed, CompressionLevel.Fastest, leaveOpen: true))
        {
            gz.Write(raw);
        }
        return packed.ToArray();
    }
}
