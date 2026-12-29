namespace TerrainEditor.App;

/// <summary>
/// Reading a blueprint file (PlanBuild .blueprint or .vbuild) into its pieces, terrain entries and headers.
/// </summary>
public static partial class BlueprintFormats
{
    /// <summary>
    /// Reads a PlanBuild .blueprint or a .vbuild file (chosen by the file name's extension). Lines that cannot be read
    /// are counted, not fatal; other mods' sections are skipped. The editor's #EditorData lines are attached to their
    /// pieces, and a ruin's pieces get the no-builder field. A ground (#EditorGround) that cannot be read is left out
    /// and said (<c>Parsed.GroundProblem</c>): the building is read all the same.
    /// </summary>
    /// <param name="fileName">The file's name or path: gives the format and the fallback name.</param>
    /// <param name="text">The file's content.</param>
    public static Parsed Parse(string fileName, string text)
    {
        string ext = Path.GetExtension(fileName).ToLowerInvariant();
        bool vbuild = ext == ".vbuild";
        string name = Path.GetFileNameWithoutExtension(fileName);
        string? creator = null, description = null;
        List<Piece> pieces = [];
        List<TerrainMod> terrain = [];
        int skipped = 0, line0 = 0;
        bool ruin = false;
        var data = new Dictionary<int, List<Editing.ObjectField>>();
        var lines = new List<int>();
        var follow = new HashSet<int>();
        BlueprintGround? ground = null;
        string? groundProblem = null;
        string section = "pieces";
        foreach (string raw in text.Split('\n'))
        {
            string line = raw.Trim().TrimStart('﻿');
            if (line.Length == 0)
            {
                continue;
            }
            if (HeaderValue(line, "#Name:") is { } named) { name = named.Length > 0 ? named : name; continue; }
            if (HeaderValue(line, "#Creator:") is { } by) { creator = by; continue; }
            if (HeaderValue(line, "#Description:") is { } about) { description = Unquote(about); continue; }
            if (line.StartsWith("#Category:", StringComparison.Ordinal)) { continue; }
            if (line == RuinHeader) { ruin = true; continue; }
            if (line.StartsWith(BlueprintGround.Header, StringComparison.Ordinal))
            {
                (ground, groundProblem) = ReadGround(line);
                continue;
            }
            if (line.StartsWith(DataHeader, StringComparison.Ordinal))
            {
                if (MarkedLine(line, FollowMark) is int follows)
                {
                    follow.Add(follows);
                }
                ReadDataLine(line, data);
                continue;
            }
            if (line.StartsWith('#'))
            {
                section = SectionAfter(line);
                continue;
            }
            try
            {
                switch (section)
                {
                    case "terrain":
                        terrain.Add(ParseTerrain(line));
                        break;
                    case "pieces":
                        int n = line0++;
                        pieces.Add(vbuild ? ParseVBuild(line) : ParseBlueprintPiece(line));
                        lines.Add(n);
                        break;
                    default:
                        break;
                }
            }
            catch (Exception ex) when (ex is FormatException or IndexOutOfRangeException or OverflowException)
            {
                // Said for the first only: a broken file would fill the log; the count is kept.
                if (skipped++ == 0)
                {
                    Log.CaughtBrief(ex, "reading a blueprint line (it and any other unreadable lines are skipped)");
                }
            }
        }
        AttachData(pieces, lines, data, ruin);
        if (follow.Count > 0)
        {
            pieces = [.. pieces.Select((p, k) => follow.Contains(lines[k]) ? p with { Follow = true } : p)];
        }
        return new Parsed(name, creator, description, pieces, terrain, skipped, ruin) { Ground = ground, GroundProblem = groundProblem };
    }

    /// <summary>A #EditorGround line's ground, or why it cannot be read.</summary>
    /// <param name="line">The line, trimmed.</param>
    private static (BlueprintGround? Ground, string? Problem) ReadGround(string line)
    {
        try
        {
            return (BlueprintGround.Read(line), null);
        }
        catch (InvalidDataException ex)
        {
            Log.CaughtBrief(ex, "reading a blueprint's ground (left out)");
            return (null, ex.Message);
        }
    }
}
