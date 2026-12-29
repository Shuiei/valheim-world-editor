using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.LogicalTree;
using TerrainEditor.App;
using WorldEditor.Tests;
using Xunit;
using static TerrainEditor.Desktop.Tests.SharedButtons;
using static TerrainEditor.Desktop.Tests.StartPageRun;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// The start page's servers reached by files only (SFTP): the form finds the world and opens it, several are listed,
/// what goes wrong is said, and a saved one opens again with the host key it had.
/// </summary>
[Collection("DataDir")]
public sealed class StartPageFilesTests : IDisposable
{
    private readonly StandInServer _server = new();
    private readonly List<(Tunnel.Request Request, string? Identity)> _asked = [];

    /// <summary>The page's form filled in for the stand-in server.</summary>
    private Run Page()
    {
        var r = new Run();
        r.P.ConnectFiles = (request, identity) =>
        {
            lock (_asked)
            {
                _asked.Add((request, identity));
            }
            return _server.Connect();
        };
        r.P.SetMode("server");
        (r.P.FName.Text, r.P.FHost.Text, r.P.FPort.Value, r.P.FUser.Text, r.P.FPass.Text) = ("Rented", " sftp.example.com ", 2022, "u.1a2b", "pw");
        return r;
    }

    [AvaloniaFact]
    public void HelpIsOnTheFormWhileItIsOpen()
    {
        using var r = Page();
        Assert.False(r.P.FilesFormShown);
        r.P.FilesForm.IsExpanded = true;
        Assert.True(r.P.FilesFormShown);
        r.P.SetMode("offline");
        Assert.False(r.P.FilesFormShown);
    }

    [AvaloniaFact]
    public async Task TheOnlyWorldIsOpenedAndTheServerRemembered()
    {
        using var r = Page();
        await r.P.FindRemoteWorlds();
        Assert.Equal("", r.P.FilesError.Text);
        Assert.Equal("Downloading the world from the server…", Assert.Single(r.Opened));
        var s = Assert.Single(ServerConfig.Load());
        Assert.Equal(("Rented", "sftp.example.com", 2022, "u.1a2b", StandInServer.Folder, "SHA256:standin"), (s.Name, s.Host, s.SshPort, s.User, s.WorldFolder, s.HostKey));
        // Saved only when asked to.
        Assert.Null(s.Password);
        // The first connection takes the host key shown; every later one must show the same.
        Assert.Null(_asked[0].Identity);
        Assert.All(_asked.Skip(1), a => Assert.Equal("SHA256:standin", a.Identity));
    }

    [AvaloniaFact]
    public async Task SeveralWorldsAreListedToChooseFrom()
    {
        TempWorld.CopyDir(_server.World, Path.Combine(Path.GetDirectoryName(_server.World)!, "Other"));
        using var r = Page();
        await r.P.FindRemoteWorlds();
        Assert.Empty(r.Opened);
        Assert.Equal("", r.P.FilesError.Text);
        Assert.Equal("2 worlds found: choose the one to open.", Assert.IsType<TextBlock>(r.P.FoundWorlds.Children[0]).Text);
        Assert.Equal(3, r.P.FoundWorlds.Children.Count);
        var other = r.P.FoundWorlds.Children.Single(c => Texts(c).Contains("/Other"));
        Click(other.GetLogicalDescendants().OfType<Button>().Single());
        await TestWindows.Until(() => r.Opened.Count == 1);
        Assert.EndsWith("/Other", Assert.Single(ServerConfig.Load()).WorldFolder);
    }

    [AvaloniaFact]
    public async Task WhatGoesWrongIsSaidAndNothingIsRemembered()
    {
        using var r = Page();
        r.P.FHost.Text = " ";
        await r.P.FindRemoteWorlds();
        Assert.Equal("Enter the server address.", r.P.FilesError.Text);
        r.P.FHost.Text = "sftp.example.com";
        r.P.FFolder.Text = "/nowhere";
        await r.P.FindRemoteWorlds();
        Assert.Equal("No such file", r.P.FilesError.Text);
        Directory.Delete(_server.World, recursive: true);
        r.P.FFolder.Text = "";
        await r.P.FindRemoteWorlds();
        Assert.StartsWith("No world was found on the server.", r.P.FilesError.Text);
        Assert.Empty(r.Opened);
        Assert.Empty(ServerConfig.Load());
    }

    [AvaloniaFact]
    public async Task ASavedServerOpensWithTheHostKeyItHadBesideTheLiveOnes()
    {
        using var r = Page();
        await ServerConfig.Remember(new ServerConfig.Server { Name = "Live", Host = "sftp.example.com", SshPort = 2022, User = "u.1a2b", Token = "t", Password = "pw" });
        await ServerConfig.Remember(new ServerConfig.Server { Name = "Rented", Host = "sftp.example.com", SshPort = 2022, User = "u.1a2b", Password = "pw", HostKey = "SHA256:standin", WorldFolder = StandInServer.Folder });
        Assert.Equal(2, ServerConfig.Load().Count);
        r.P.FillServers();
        var row = r.P.SavedServers.Children.OfType<Control>().Single(c => Texts(c).Contains("files only (SFTP)"));
        Click(row.GetLogicalDescendants().OfType<Button>().Single(b => b.Content as string == "Open"));
        await TestWindows.Until(() => r.Opened.Count == 1);
        Assert.All(_asked, a => Assert.Equal(("pw", "SHA256:standin"), (a.Request.Password, a.Identity)));
        await r.P.FillHome();
        Assert.Contains(r.P.RecentTiles.Children.OfType<Button>(), b => Texts(b).Contains("Server · its world, by SFTP"));
        // Edit fills its own form.
        Click(row.GetLogicalDescendants().OfType<Button>().Single(b => b.Content as string == "edit"));
        await TestWindows.Until(() => r.P.FPass.Text == "pw");
        Assert.Equal((StandInServer.Folder, "pw", true), (r.P.FFolder.Text, r.P.FPass.Text, r.P.FSave.IsChecked));
        Assert.True(string.IsNullOrEmpty(r.P.SHost.Text));
    }

    /// <inheritdoc/>
    public void Dispose() => _server.Dispose();
}
