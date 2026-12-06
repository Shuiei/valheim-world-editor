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
        byte[] raw;
        using (var gz = new GZipStream(new MemoryStream(WorldWriter.EncodeTerrain(Raised())), CompressionMode.Decompress))
        {
            var ms = new MemoryStream();
            gz.CopyTo(ms);
            raw = ms.ToArray()[..^8];
        }
        BitConverter.GetBytes(1).CopyTo(raw, 0);
        var packed = new MemoryStream();
        using (var gz = new GZipStream(packed, CompressionLevel.Fastest, leaveOpen: true))
        {
            gz.Write(raw);
        }

        var z = TerrainZone.Decode(new Vector3(128, 0, -64), 0, packed.ToArray());

        Assert.Equal(0, z.SnowTimer);
        Assert.Equal(1.5f, z.LevelDelta[10]);
    }
}
