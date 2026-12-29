using TerrainEditor.App;
using Xunit;

namespace WorldEditor.Tests;

/// <summary>
/// Which password store a computer has (SecretStores), and what the Mac's Keychain's error numbers mean. Nothing is asked
/// of the real one.
/// </summary>
public sealed class SecretStoresTests
{
    [Fact]
    public void EachSystemHasItsOwn()
    {
        Type expected = OperatingSystem.IsWindows() ? typeof(ProtectedFileStore) : OperatingSystem.IsMacOS() ? typeof(KeychainStore) : typeof(SecretServiceStore);
        Assert.IsType(expected, SecretStores.ForThisComputer());
    }

    [Theory]
    [InlineData(-128, SecretTrouble.Locked)]
    [InlineData(-25293, SecretTrouble.Locked)]
    [InlineData(-25308, SecretTrouble.Locked)]
    [InlineData(-25291, SecretTrouble.NoStore)]
    [InlineData(-25307, SecretTrouble.NoStore)]
    [InlineData(-50, SecretTrouble.Failed)]
    public void TheKeychainsErrorsAreTold(int status, SecretTrouble expected)
    {
#pragma warning disable CA1416 // Only numbers: the Keychain is not asked.
        Assert.Equal(expected, KeychainStore.TroubleOf(status));
#pragma warning restore CA1416
    }
}
