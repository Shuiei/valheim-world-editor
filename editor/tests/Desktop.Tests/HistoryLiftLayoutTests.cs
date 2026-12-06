using Xunit;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// The kept No limit zones as each history layout holds them: 3 (no window shift, no disc ground), 4 (the window
/// shift) and 5 (the disc ground too). An older file still opens, with what it does not hold left out.
/// </summary>
public class HistoryLiftLayoutTests
{
    private const int Cells = Editing.EditStore.Cells;

    // One kept zone written as a file of this version lays it out.
    private static byte[] OneZone(int version)
    {
        using var ms = new MemoryStream();
        using (var o = new BinaryWriter(ms))
        {
            o.Write(1);
            o.Write(3);
            o.Write(-2);
            o.Write(42L);
            o.Write(new byte[Cells]);
            Floats(o, Cells, 0);
            Floats(o, Cells, 0);
            o.Write(new byte[Cells]);
            Floats(o, Cells * 4, 0);
            Floats(o, Cells, 5);
            Floats(o, Cells, 30);
            if (version >= 4)
            {
                Floats(o, Cells, 1);
            }
            if (version >= 5)
            {
                Floats(o, Cells, 31);
            }
        }
        return ms.ToArray();
    }

    private static void Floats(BinaryWriter o, int n, float v)
    {
        for (int i = 0; i < n; i++)
        {
            o.Write(v);
        }
    }

    [Theory]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public void AKeptZoneIsReadInEachLayout(int version)
    {
        byte[] raw = OneZone(version);
        using var i = new BinaryReader(new MemoryStream(raw));
        var lifted = HistoryFile.ReadLifted(i, version);
        Assert.Equal(raw.Length, i.BaseStream.Position);
        var l = Assert.Single(lifted);
        Assert.Equal((3, -2, 42L), (l.Edit.ZoneX, l.Edit.ZoneZ, l.Written));
        Assert.Equal(5f, l.Edit.Lift[0]);
        Assert.Equal(30f, l.Bases[Cells - 1]);
        Assert.Equal(version >= 4 ? 1f : null, l.Holds?[0]);
        Assert.Equal(version >= 5 ? 31f : null, l.Check?[0]);
    }
}
