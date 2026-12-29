using System.Numerics;
using TerrainEditor.App;
using TerrainEditor.Editing;
using TerrainEditor.Save;
using Xunit;

namespace WorldEditor.Tests;

/// <summary>
/// A pasted copy's float values set from typed values (CopyView.SetFloat): a float is kept as its round-trip text and read
/// back, and none removes it.
/// </summary>
public class CopyViewWritingTests
{
    [Fact]
    public void AFloatIsKeptAsItsRoundTripText()
    {
        var data = new List<ObjectField>();
        var c = new CopyView("Cart", Vector3.Zero, Vector3.Zero, data);

        c.SetFloat("f", 1.5f);

        Assert.Equal("1.5", data.Single(f => f.Key == StableHash.Of("f")).Value);
        Assert.True(c.TryGetFloat("f", out float value));
        Assert.Equal(1.5f, value);
    }

    [Fact]
    public void ANoFloatRemovesTheValue()
    {
        var data = new List<ObjectField>();
        var c = new CopyView("Cart", Vector3.Zero, Vector3.Zero, data);
        c.SetFloat("f", 1.5f);

        c.SetFloat("f", null);

        Assert.Null(data.Single(f => f.Key == StableHash.Of("f")).Value);
        Assert.False(c.TryGetFloat("f", out _));
    }

    [Fact]
    public void NoLongVectorOrBytesRemoveTheirValues()
    {
        var c = new CopyView("Cart", Vector3.Zero, Vector3.Zero, []);
        c.SetLong("l", 5);
        c.SetVector3("v", Vector3.One);
        c.SetBytes("b", [1, 2]);
        Assert.True(c.TryGetBytes("b", out byte[] bytes));
        Assert.Equal([1, 2], bytes);

        c.SetLong("l", null);
        c.SetVector3("v", null);
        c.SetBytes("b", null);

        Assert.All(["l", "v", "b"], k => Assert.False(c.Holds(StableHash.Of(k)), k));
    }
}
