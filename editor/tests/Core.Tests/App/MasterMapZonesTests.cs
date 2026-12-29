using TerrainEditor.App;
using Xunit;
using K = TerrainEditor.App.MasterMap.Kind;

namespace WorldEditor.Tests;

/// <summary>
/// A master map's zones where there is nothing to paint, name or keep: no cell in any zone yet, a fill of what is in the
/// zone already, zones taken away before any was painted; and the map's cells, fills and colours at their edges.
/// </summary>
public class MasterMapZonesTests
{
    private static MasterMap Map() => new(K.Meadows) { Zones = [new("North", MasterMap.NameIcon.None, 0xE53935), new("South", MasterMap.NameIcon.Dot, 0x43A047)] };

    [Fact]
    public void TakingCellsOutOfZonesNonePaintedChangesNothing()
    {
        var map = Map();

        Assert.Null(map.ZoneDisc(1000, 1000, 5, 0));
        Assert.Null(map.ZoneFill(1000, 1000, 0));
        Assert.Null(map.ZoneCells);
        Assert.Equal(0, map.ZoneAt(1000, 1000));
    }

    [Fact]
    public void AFillPutsThePatchInTheZoneOnceAndTakesItOutAgain()
    {
        var map = Map();
        map.Disc(500, 600, 0, K.Swamp);

        Assert.Equal((500, 600, 1, 1), map.ZoneFill(500, 600, 2));
        Assert.Equal(2, map.ZoneAt(500, 600));
        Assert.Null(map.ZoneFill(500, 600, 2));
        Assert.Equal((500, 600, 1, 1), map.ZoneFill(500, 600, 0));
        Assert.Equal(0, map.ZoneAt(500, 600));
    }

    [Fact]
    public void ZonesWithNoCellHaveNoLabelAndAreNotKeptInAWorldFile()
    {
        var map = Map();

        Assert.Equal([null, null], map.ZoneLabels());
        var (zones, cells) = map.ZonesForFile();
        Assert.Empty(zones);
        Assert.Null(cells);

        // Only the one with cells is kept, numbered again from 1.
        map.ZoneDisc(700, 800, 0, 2);
        (zones, cells) = map.ZonesForFile();
        Assert.Equal([((int)MasterMap.NameIcon.Dot, 0x43A047, 700, 800, "South")], zones);
        Assert.Equal(1, cells![800 * MasterMap.Size + 700]);
    }

    [Fact]
    public void ZonesTakenAwayLeaveTheOthersAndThenNone()
    {
        var map = Map();
        map.RemoveZone(0);
        Assert.Equal("South", Assert.Single(map.Zones).Text);
        Assert.Null(map.ZoneCells);

        map.ZoneDisc(700, 800, 0, 1);
        map.RemoveZone(0);

        Assert.Empty(map.Zones);
        Assert.Empty(map.ZoneLabels());
        Assert.Equal(0, map.ZoneAt(700, 800));
    }

    [Fact]
    public void AFileWithoutZonesLeavesNoZoneCells()
    {
        var map = Map();
        map.ZoneDisc(700, 800, 3, 1);

        map.ZonesFromFile([], new byte[MasterMap.Size * MasterMap.Size]);

        Assert.Empty(map.Zones);
        Assert.Null(map.ZoneCells);
    }

    [Fact]
    public void AFillOfTheWholeMapReachesItsFourEdges()
    {
        var map = new MasterMap();

        Assert.Equal((0, 0, MasterMap.Size, MasterMap.Size), map.Fill(0, 0, K.Sea));
        Assert.Equal(MasterMap.Size * MasterMap.Size, map.Counts()[(int)K.Sea]);
    }

    [Fact]
    public void CellsOfAnotherSizeOrOfNoKindAreRefused()
    {
        byte[] cells = new byte[MasterMap.Size * MasterMap.Size];
        cells[7] = (byte)MasterMap.Legend.Count;

        Assert.Contains("2048 × 2048 cells", Assert.Throws<ArgumentException>(() => new MasterMap(new byte[9], null)).Message);
        Assert.Contains("cell 7 is no kind", Assert.Throws<ArgumentException>(() => new MasterMap(cells, null)).Message);
    }

    [Fact]
    public void ColoursAreSaidAsPlayersTypeThem()
    {
        Assert.Equal("#92A75C", MasterMap.Legend[(int)K.Meadows].Hex);
        Assert.Equal("#0B2A5B", MasterMap.Legend[(int)K.DeepSea].Hex);
        Assert.Equal("#FFFF00", MasterMap.Markers[(int)MasterMap.Marker.Eikthyr].Hex);
    }

    [Fact]
    public void AMapWithoutHeightsHasNoneToSave() =>
        Assert.Throws<InvalidOperationException>(() => new MasterMap().HeightsPng());
}
