using System.Text;

namespace TerrainEditor.App;

/// <summary>
/// The text of servers.cfg: read into the saved servers ([section] per server, "Key = value" lines) and written back
/// out with a header and every field of each server.
/// </summary>
internal static class ServerConfigFile
{
    /// <summary>What the file says of its passwords, under its first line.</summary>
    private const string Header = "# Passwords and tokens are in this computer's password store (PasswordKept, TokenKept), not here. One written here by hand is moved there when the editor starts.";

    /// <summary>What it said before it had that store.</summary>
    private const string OldHeader = "# Password is only kept when \"Save password\" was ticked (plain text: keep this file private).";

    /// <summary>Reads the file's lines into the saved servers, in the file's order.</summary>
    /// <param name="lines">The file's lines.</param>
    /// <returns>The servers; lines before the first [section], and keys with no "=", are ignored.</returns>
    internal static List<ServerConfig.Server> Parse(string[] lines) => [.. Sections(lines).Select(s => s.Server)];

    /// <summary>A server, and the lines of the file that hold its secrets or say where they are.</summary>
    /// <param name="Server">The server.</param>
    /// <param name="Password">Its Password and PasswordKept lines.</param>
    /// <param name="Token">Its Token and TokenKept lines.</param>
    private sealed record Section(ServerConfig.Server Server, List<int> Password, List<int> Token);

    /// <summary>Reads the file's sections.</summary>
    private static List<Section> Sections(string[] lines)
    {
        var list = new List<Section>();
        ServerConfig.Server? cur = null;
        for (int i = 0; i < lines.Length; i++)
        {
            string raw = lines[i];
            string line = raw.Trim();
            if (line.Length == 0 || line.StartsWith('#') || line.StartsWith(';'))
            {
                continue;
            }
            if (line.Length > 1 && line[0] == '[' && line[^1] == ']')
            {
                cur = new ServerConfig.Server { Name = line[1..^1].Trim() };
                list.Add(new Section(cur, [], []));
                continue;
            }
            int eq = line.IndexOf('=');
            if (cur == null || eq < 0)
            {
                continue;
            }
            string key = line[..eq].Trim(), value = line[(eq + 1)..].Trim();
            // A password is taken as written (spaces at its ends are part of it): after "= ".
            if (key.Equals("password", StringComparison.OrdinalIgnoreCase))
            {
                string after = raw[(raw.IndexOf('=') + 1)..];
                value = after.StartsWith(' ') ? after[1..] : after;
            }
            ServerConfigKeys.Apply(cur, key, value);
            if (key.ToLowerInvariant() is "password" or "passwordkept")
            {
                list[^1].Password.Add(i);
            }
            else if (key.ToLowerInvariant() is "token" or "tokenkept")
            {
                list[^1].Token.Add(i);
            }
        }
        // One written in the file (by hand, or by an older editor) is newer than the one kept: it counts, until it is
        // kept in turn.
        foreach (var (s, _, _) in list)
        {
            s.PasswordKept &= s.Password == null;
            s.TokenKept &= s.Token == null;
        }
        return list;
    }

    /// <summary>
    /// The file with the secrets that are now in the password store taken out of it, and marked as kept there.
    /// Everything else stays as it was written: comments, order, lines the editor does not know.
    /// </summary>
    /// <param name="lines">The file's lines.</param>
    /// <param name="kept">Whether this secret of a server (its value, and whether it is its password) is in the store.</param>
    /// <returns>The text.</returns>
    internal static string WithoutKept(string[] lines, Func<ServerConfig.Server, string, bool, bool> kept)
    {
        string?[] text = [.. lines.Select(l => l == OldHeader ? Header : l)];
        void Take(List<int> at, string key)
        {
            foreach (int i in at)
            {
                text[i] = null;
            }
            text[at[0]] = $"{key} ={Environment.NewLine}{key}Kept = yes";
        }
        foreach (var (server, password, token) in Sections(lines))
        {
            if (server.Password is { } p && kept(server, p, true))
            {
                Take(password, "Password");
            }
            if (server.Token is { } t && kept(server, t, false))
            {
                Take(token, "Token");
            }
        }
        return string.Concat(text.Where(l => l != null).Select(l => l + Environment.NewLine));
    }

    /// <summary>The file's text for the saved servers: a header, then each server's section.</summary>
    /// <param name="list">The servers to write.</param>
    /// <returns>The text.</returns>
    /// <exception cref="ArgumentException">A value (other than the name) holds a line break.</exception>
    internal static string Format(List<ServerConfig.Server> list)
    {
        var sb = new StringBuilder();
        sb.AppendLine("# Valheim World Editor: dedicated servers, saved after connecting. Edit or delete freely.");
        sb.AppendLine(Header);
        foreach (ServerConfig.Server s in list)
        {
            // A line break would add a line of its own (another HostKey, say): never written.
            if (!new[] { s.Host, s.User, s.Password, s.KeyFile, s.Token, s.GameFolder, s.HostKey, s.WorldFolder }.All(ServerConfig.OneLine))
            {
                throw new ArgumentException($"The saved server {s.Id} has a value with a line break.", nameof(list));
            }
            sb.AppendLine();
            sb.AppendLine($"[{ServerConfig.SectionName(s)}]");
            sb.AppendLine($"Host = {s.Host}");
            sb.AppendLine($"SshPort = {s.SshPort}");
            sb.AppendLine($"User = {s.User}");
            sb.AppendLine($"Password = {(s.PasswordKept ? null : s.Password)}");
            if (s.PasswordKept)
            {
                sb.AppendLine("PasswordKept = yes");
            }
            sb.AppendLine($"KeyFile = {s.KeyFile}");
            sb.AppendLine($"Token = {(s.TokenKept ? null : s.Token)}");
            if (s.TokenKept)
            {
                sb.AppendLine("TokenKept = yes");
            }
            sb.AppendLine($"BridgePort = {s.BridgePort}");
            sb.AppendLine($"GameFolder = {s.GameFolder}");
            sb.AppendLine($"HostKey = {s.HostKey}");
            // Only for a server reached by files only: a server edited live is written as before.
            if (s.WorldFolder != null)
            {
                sb.AppendLine($"WorldFolder = {s.WorldFolder}");
            }
        }
        return sb.ToString();
    }
}
