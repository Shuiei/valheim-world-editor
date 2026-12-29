using TerrainEditor.App;
using Xunit;

namespace WorldEditor.Tests;

/// <summary>
/// Saved servers (ServerConfig): what is kept of each, the password kept only when asked and with its spaces, and remembering
/// the same server again.
/// </summary>
[Collection("DataDir")]
public class SavedServersTests : AppSettingsTestBase
{
    [Fact]
    public async Task SavedServersRoundTripWithoutThePasswordUnlessAsked()
    {
        await ServerConfig.Remember(new ServerConfig.Server { Name = "A", Host = "my.server.com", User = "valheim", Token = "t1", HostKey = "SHA256:abc", GameFolder = "/home/valheim/server", BridgePort = 5190 });
        await ServerConfig.Remember(new ServerConfig.Server { Name = "B", Host = "203.0.113.10", SshPort = 2222, User = "admin", Password = "secret", Token = "t2" });
        var list = ServerConfig.Load();
        Assert.Equal(2, list.Count);
        Assert.Equal("B", list[0].Name);
        var a = list.Single(s => s.Name == "A");
        Assert.False(a.HasPassword);
        // The token is known to be there, and read only when it is needed.
        Assert.Equal((null, true), (a.Token, a.HasToken));
        Assert.Null((await ServerConfig.ReadSecrets(a)).Trouble);
        Assert.Equal("t1", a.Token);
        Assert.Equal("SHA256:abc", a.HostKey);
        Assert.Equal("/home/valheim/server", a.GameFolder);
        Assert.Equal(5190, a.BridgePort);
        var b = list.Single(s => s.Name == "B");
        Assert.Equal((null, true), (b.Password, b.HasPassword));
        Assert.Null((await ServerConfig.ReadSecrets(b)).Trouble);
        Assert.Equal(("secret", "t2"), (b.Password, b.Token));
        if (!OperatingSystem.IsWindows())
        {
            Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(ServerConfig.FilePath));
        }
        await ServerConfig.Forget(a.Id);
        Assert.Single(ServerConfig.Load());
    }

    // A saved password keeps spaces at its ends (it was trimmed, and the login then failed).
    [Fact]
    public async Task ASavedPasswordKeepsItsSpaces()
    {
        await ServerConfig.Remember(new ServerConfig.Server { Name = "S", Host = "my.server.com", User = "valheim", Password = " pass word  " });
        var s = Assert.Single(ServerConfig.Load());
        Assert.Null((await ServerConfig.ReadSecrets(s)).Trouble);
        Assert.Equal(" pass word  ", s.Password);
        Assert.Empty(Directory.GetFiles(Path.GetDirectoryName(ServerConfig.FilePath)!, "*.tmp"));
    }

    [Fact]
    public async Task RememberingTheSameServerUpdatesIt()
    {
        await ServerConfig.Remember(new ServerConfig.Server { Name = "Old name", Host = "my.server.com", User = "valheim", Token = "t1" });
        await ServerConfig.Remember(new ServerConfig.Server { Host = "my.server.com", User = "valheim", Token = "t2" });
        var s = Assert.Single(ServerConfig.Load());
        Assert.Equal("Old name", s.Name);
        Assert.Null((await ServerConfig.ReadSecrets(s)).Trouble);
        Assert.Equal("t2", s.Token);
    }
}
