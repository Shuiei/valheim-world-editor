using AssetsTools.NET;
using TerrainEditor.App;
using WorldEditor.Tests.Unity;
using Xunit;

using static WorldEditor.Tests.Unity.UnityField;

namespace WorldEditor.Tests;

/// <summary>
/// Numbers packed in bits as Unity packs them (GameBundles.UnpackInts, UnpackFloats): of eight bits, of all 32, and none
/// from a packing that says more than its bytes hold.
/// </summary>
public class GameBundlesPackedNumbersTests
{
    /// <summary>What reading a packing gives: how many numbers it says, how many bits each, and its bytes.</summary>
    private static T Unpacked<T>(string method, uint count, int bits, byte[] data)
    {
        using var game = new TestGame();
        long packed = 0;
        game.Bundle("numbers").Prefab("It", r => packed = r.Mono("Packed", new Fields
        {
            ["m_V"] = new Fields { ["m_NumItems"] = count, ["m_Range"] = 2.0, ["m_Start"] = 1.0, ["m_Data"] = data, ["m_BitSize"] = bits },
        }, fields: [Struct("PackedBitVector", "m_V", Of("unsigned int", "m_NumItems"), Of("float", "m_Range"), Of("float", "m_Start"), List("m_Data", Of("UInt8", "data"), align: true), Of("UInt8", "m_BitSize", align: true))]));
        game.Save();
        using var read = new GameCatalogues.Game(game.BundlesDir);
        AssetTypeValueField field = read.Open("numbers")!.Field(packed)!;
        return PrivateMember.Call<T>(typeof(GameBundles), method, null, field["m_V"]);
    }

    [Fact]
    public void NumbersOfAllSizesAreRead()
    {
        Assert.Equal([7, 255], Unpacked<int[]>("UnpackInts", 2, 8, [7, 255]));
        Assert.Equal([0x04030201, -1], Unpacked<int[]>("UnpackInts", 2, 32, [1, 2, 3, 4, 255, 255, 255, 255]));
        // Between the start (1) and the end of the range (3).
        Assert.Equal([1f, 3f], Unpacked<float[]>("UnpackFloats", 2, 8, [0, 255]));
        Assert.Equal([1f, 3f], Unpacked<float[]>("UnpackFloats", 2, 32, [0, 0, 0, 0, 255, 255, 255, 255]));
    }

    [Theory]
    [InlineData(0u, 8)]
    [InlineData(2u, 0)]
    [InlineData(2u, 33)]
    [InlineData(3u, 8)]
    public void APackingThatSaysMoreThanItHoldsGivesNone(uint count, int bits) =>
        Assert.Empty(Unpacked<int[]>("UnpackInts", count, bits, [7, 255]));
}
