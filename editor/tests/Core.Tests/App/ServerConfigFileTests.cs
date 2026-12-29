using TerrainEditor.App;
using Xunit;

namespace WorldEditor.Tests;

/// <summary>
/// The text of servers.cfg (ServerConfigFile): sections read as servers, values read as written, and what is written
/// reads back the same.
/// </summary>
public class ServerConfigFileTests
{
    [Fact]
    public void EachSectionIsOneServer()
    {
        var list = ServerConfigFile.Parse(["[Home]", "Host = h", "User = u", "SshPort = 2222"]);
        var s = Assert.Single(list);
        Assert.Equal(("Home", "h", "u", 2222), (s.Name, s.Host, s.User, s.SshPort));
    }

    [Fact]
    public void KeysBeforeAnySectionAreIgnored()
    {
        var list = ServerConfigFile.Parse(["Host = h", "[S]", "User = u"]);
        Assert.Equal("", Assert.Single(list).Host);
    }

    [Fact]
    public void APasswordKeepsItsSpacesAfterTheSeparator()
    {
#pragma warning disable S2068 // A made-up password: what is tested is its spaces.
        var list = ServerConfigFile.Parse(["[S]", "Password =  pw "]);
#pragma warning restore S2068
        Assert.Equal(" pw ", Assert.Single(list).Password);
    }

    [Fact]
    public void AnInvalidSshPortReadsAsTheDefault()
    {
        var list = ServerConfigFile.Parse(["[S]", "SshPort = 70000"]);
        Assert.Equal(22, Assert.Single(list).SshPort);
    }

    [Fact]
    public void FormatWritesTheSectionAndItsKeys()
    {
        string text = ServerConfigFile.Format([new ServerConfig.Server { Name = "Home", Host = "h", User = "u" }]);
        Assert.Contains("[Home]", text);
        Assert.Contains("Host = h", text);
    }

    [Fact]
    public void WhatIsWrittenReadsBackTheSame()
    {
        var server = new ServerConfig.Server { Name = "Home", Host = "h", User = "u", SshPort = 2222, BridgePort = 6000, Token = "t", HostKey = "SHA256:abc" };
        ServerConfig.Server back = Assert.Single(ServerConfigFile.Parse(ServerConfigFile.Format([server]).Split('\n')));
        Assert.Equal(("Home", "h", "u", 2222, 6000, "t", "SHA256:abc"), (back.Name, back.Host, back.User, back.SshPort, back.BridgePort, back.Token, back.HostKey));
    }

    // A server reached by files only has its world's folder; one without is as older editors wrote it.
    [Fact]
    public void AServerReachedByFilesOnlyKeepsItsWorldsFolder()
    {
        var files = new ServerConfig.Server { Name = "Rented", Host = "h", User = "u.1a2b", SshPort = 2022, WorldFolder = "/save/worlds_local/My World", HostKey = "SHA256:abc" };
        var live = new ServerConfig.Server { Name = "Live", Host = "h", User = "u.1a2b", SshPort = 2022, Token = "t" };
        string text = ServerConfigFile.Format([files, live]);
        Assert.Single(text.Split('\n'), l => l.StartsWith("WorldFolder", StringComparison.Ordinal));
        var back = ServerConfigFile.Parse(text.Split('\n'));
        Assert.Equal(["/save/worlds_local/My World", null], back.Select(s => s.WorldFolder));
        Assert.Equal(["SHA256:abc", null], back.Select(s => s.HostKey));
        // Two entries, each its own: one is not taken for the other.
        Assert.Equal(2, back.Select(s => s.Id).Distinct().Count());
        Assert.Throws<ArgumentException>(() => ServerConfigFile.Format([new ServerConfig.Server { Name = "S", Host = "h", User = "u", WorldFolder = "a\nb" }]));
    }

    [Fact]
    public void AValueWithALineBreakIsNotWritten()
    {
        Assert.Throws<ArgumentException>(() => ServerConfigFile.Format([new ServerConfig.Server { Name = "S", Host = "a\nb", User = "u" }]));
    }
}
