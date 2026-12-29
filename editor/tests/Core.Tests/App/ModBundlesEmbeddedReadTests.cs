using System.Reflection.PortableExecutable;
using TerrainEditor.App;
using Xunit;

namespace WorldEditor.Tests;

/// <summary>
/// Reading a mod DLL's embedded bundles: only the resources that hold a Unity bundle (their bytes start with the bundle
/// header) are listed, and a named resource is read back as its exact bytes.
/// </summary>
public sealed class ModBundlesEmbeddedReadTests : AppSettingsTestBase
{
    private static readonly string[] Expected1 = ["a.bundle"];
    /// <summary>The embedded bundle names of a DLL.</summary>
    private static List<string> EmbeddedBundles(string dll) => (List<string>)PrivateCall.Static(typeof(ModBundles), "EmbeddedBundles", dll)!;

    /// <summary>The bytes of a named embedded resource, or null.</summary>
    private static byte[]? FromDll(string dll, string resource) => (byte[]?)PrivateCall.Static(typeof(ModBundles), "FromDll", dll, resource);

    [Fact]
    public void OnlyResourcesThatStartWithTheBundleHeaderAreListed()
    {
        string dll = Path.Combine(Data, "Mod.dll");
        TestDll.Write(dll, [("a.bundle", "UnityFSbody"u8.ToArray()), ("b.txt", "plain text"u8.ToArray())]);
        Assert.Equal(Expected1, EmbeddedBundles(dll));
    }

    [Fact]
    public void ADllWithNoResourcesHasNoBundles()
    {
        string dll = Path.Combine(Data, "Empty.dll");
        TestDll.Write(dll);
        Assert.Empty(EmbeddedBundles(dll));
    }

    [Fact]
    public void ANamedResourceIsReadBackAsItsExactBytes()
    {
        string dll = Path.Combine(Data, "Mod.dll");
        byte[] bundle = "UnityFS\u0001\u0002\u0003"u8.ToArray();
        TestDll.Write(dll, [("a.bundle", bundle), ("b.txt", "text"u8.ToArray())]);
        Assert.Equal(bundle, FromDll(dll, "a.bundle"));
        Assert.Equal("text"u8.ToArray(), FromDll(dll, "b.txt"));
    }

    [Fact]
    public void AResourceTheDllDoesNotHoldGivesNothing()
    {
        string dll = Path.Combine(Data, "Mod.dll");
        TestDll.Write(dll, [("a.bundle", "UnityFSbody"u8.ToArray())]);
        Assert.Null(FromDll(dll, "missing.bundle"));
    }

    /// <summary>A DLL holding one bundle, its bytes changed by <paramref name="change"/> (told where its headers are).</summary>
    private string Changed(Action<byte[], PEHeaders> change)
    {
        string dll = Path.Combine(Data, "Mod.dll");
        TestDll.Write(dll, [("a.bundle", "UnityFSbody"u8.ToArray())]);
        byte[] bytes = File.ReadAllBytes(dll);
        using (var pe = new PEReader(new MemoryStream(bytes)))
        {
            change(bytes, pe.PEHeaders);
        }
        File.WriteAllBytes(dll, bytes);
        return dll;
    }

    [Fact]
    public void ADllOfNoDotNetCodeHasNoBundles()
    {
        // Its .NET header's place in the file's table of directories emptied, as in a native DLL.
        string dll = Changed((bytes, headers) =>
            bytes.AsSpan(headers.PEHeaderStartOffset + (headers.PEHeader!.Magic == PEMagic.PE32Plus ? 112 : 96) + (14 * 8), 8).Clear());
        Assert.Empty(EmbeddedBundles(dll));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(100_000)]
    public void AResourceOfAnImpossibleLengthIsNoBundle(int length)
    {
        string dll = Changed((bytes, _) => BitConverter.GetBytes(length).CopyTo(bytes, bytes.AsSpan().IndexOf("UnityFSbody"u8) - 4));
        Assert.Empty(EmbeddedBundles(dll));
        Assert.Null(FromDll(dll, "a.bundle"));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public void AResourcePastTheResourcesIsNoBundle(int size)
    {
        // The size of the resources, in the .NET header after their place.
        string dll = Changed((bytes, headers) => BitConverter.GetBytes(size).CopyTo(bytes, headers.CorHeaderStartOffset + 28));
        Assert.Empty(EmbeddedBundles(dll));
        Assert.Null(FromDll(dll, "a.bundle"));
    }
}
