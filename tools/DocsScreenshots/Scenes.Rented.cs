namespace TerrainEditor.DocsScreenshots;

/// <summary>
/// A rented server's world, opened and saved over SFTP (guides/edit-a-rented-server.md), with a local SFTP server
/// standing for the host's.
/// </summary>
public sealed partial class Scenes
{
    /// <summary>
    /// The SFTP server ($DOCS_SFTP: address, port, user and password): one of this computer's own, holding the Docs and
    /// Fjordheim worlds and never a host's. Null when not set.
    /// </summary>
    public static string[]? Sftp { get; } = Environment.GetEnvironmentVariable("DOCS_SFTP") is { Length: > 0 } s ? s.Split(' ', StringSplitOptions.RemoveEmptyEntries) : null;

    /// <summary>
    /// rented-server-form.webp (the form filled in), rented-server-worlds.webp (the worlds found, to choose from) and
    /// rented-server-save.webp (the question before a save, naming the server it goes to; answered Cancel, so the
    /// server's world stays as it is). The login shown is made up: the real one is only in the form while it is used.
    /// </summary>
    private void RentedServer(Editor e)
    {
        string[] real = Sftp ?? throw new InvalidOperationException("$DOCS_SFTP is not set");
        string[] shown = ["sftp.example.com", "2022", "midgard.7f3a", "password"];
        WaitForLook(e);
        e.Send("click A dedicated server");
        e.Send("wait 800");
        // The form for live editing, open while no server is saved, is folded: the rented server's fills the page.
        e.Send("click Connect to a server");
        e.Send("click A rented server, by its files only (SFTP)");
        e.Send("wait 800");
        e.Send("set Name|Midgard");
        Login(e, shown);
        e.Shot(Out("rented-server-form.webp"));
        Login(e, real);
        e.Send("click Find the worlds");
        e.Send("wait 4000");
        Login(e, shown);
        e.Shot(Out("rented-server-worlds.webp"));
        // The first one listed, the Docs world, downloaded: its map, then a hill on the bare zone.
        e.Send("click Open");
        var watch = System.Diagnostics.Stopwatch.StartNew();
        while (e.Send("wait 500").GetProperty("page").GetString() != "map" && watch.Elapsed < TimeSpan.FromMinutes(2))
        {
        }
        e.Send($"area {ZoneX} {ZoneZ} 1");
        e.CloseLocationNote();
        foreach (string sw in new[] { "Water", "Limit marks", "View" })
        {
            e.Send($"click {sw}");
        }
        Stroke(e, "D1", P(-4, 2), 10, hold: 6000, steps: 3);
        e.Send("key Escape");
        // The hill below the question, as in save-confirm.webp.
        Camera(e, 0, -14, 200, 34, 46);
        e.Send("click Save to world");
        e.Send("wait 1000");
        e.Shot(Out("rented-server-save.webp"));
        e.Send("click Cancel");
    }

    /// <summary>The form's boxes for the login, in the order it is given in.</summary>
    private static readonly string[] LoginBoxes = ["Server address", "SFTP port", "User", "Password"];

    /// <summary>The form's login: address, port, user and password.</summary>
    private static void Login(Editor e, string[] login)
    {
        foreach (var (label, value) in LoginBoxes.Zip(login))
        {
            e.Send($"set {label}|{value}");
        }
    }
}
