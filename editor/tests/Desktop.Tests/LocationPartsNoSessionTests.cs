using System.Numerics;
using TerrainEditor.Save;
using Xunit;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// The locations of an area that is only looked at: those the world has, whatever an edit session of it took away.
/// </summary>
public class LocationPartsNoSessionTests
{
    [Fact]
    public void WithNoSessionTheWorldsLocationsAreShown()
    {
        int crypt = StableHash.Of("Crypt2");
        var session = TestScenes.Flat();
        var s = session.Scene;
        var at = new Vector3(10, 30, 10);
        s.World.Placed.Add(new PlacedObject(WorldSave.LocationProxyPrefab, crypt, at, Vector3.Zero, 0));
        s.World.ObjectRefs.Add(new ObjectRef { File = new ChunkFile(), Start = 0, Prefab = WorldSave.LocationProxyPrefab, Position = at });
        Assert.Equal([new(crypt, at, Vector3.Zero)], LocationParts.Of(s));
        session.Edits.SetDeleted([0], true);
        Assert.Empty(LocationParts.Of(s));
        s.Session = null;
        Assert.Equal([new(crypt, at, Vector3.Zero)], LocationParts.Of(s));
    }
}
