using System.Text.Json.Nodes;
using TerrainEditor.App;
namespace TerrainEditor.Desktop;

public sealed partial class BlueprintsPanel
{
    /// <summary>
    /// Writes a Homestead blueprint and its picture (named after the blueprint, replacing one of that name), with the
    /// copy's ground when the details say to keep it.
    /// </summary>
    private void WriteHomestead(JsonObject clip, Homestead.Details details, string? world)
    {
        Directory.CreateDirectory(Status.Folder);
        string path = Path.Combine(Status.Folder, Homestead.FileName(details.Name));
        string tmp = path + ".tmp";
        File.WriteAllText(tmp, Homestead.Write(clip, details.Name, "Valheim World Editor", world, DateTime.Now, details.Description, details.Tags,
            details.Ground is { Keep: true } ? BlueprintGround.FromClip(clip) : null));
        File.Move(tmp, path, overwrite: true);
        File.WriteAllBytes(Path.ChangeExtension(path, ".png"), BuildingPicture.Draw(BuildingPicture.FromClip(clip), Models()));
    }

    /// <summary>
    /// A building written as a Homestead blueprint with these details, without asking (replacing one of that name),
    /// with its picture; Message tells what was done.
    /// </summary>
    /// <returns>Null when saved, else why not, in English (Claude's save_blueprint answers with it).</returns>
    internal string? SaveBuildingAs(JsonObject clip, Homestead.Details details)
    {
        Status = FindHomestead();
        try
        {
            WriteHomestead(clip, details, null);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Caught(ex, "saving the Workshop's building as a blueprint");
            var problem = Said.Of("blueprints.msg.saveFailed", ex.Message);
            Message?.Invoke(problem);
            return problem.English;
        }
        int count = (clip["objects"] as JsonArray)?.Count ?? 0;
        Message?.Invoke(Said.Of("blueprints.msg.savedBuilding", details.Name, count) + GroundSaid(clip, details) + Reminder);
        Refresh();
        return null;
    }

    /// <summary>A blueprint file written or removed; when the folder refuses (read-only, locked), says so (false).</summary>
    private bool TryWrite(Action write)
    {
        try
        {
            write();
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Caught(ex, "writing into the blueprints folder");
            Message?.Invoke(Said.Of("blueprints.msg.folderFailed", ex.Message));
            return false;
        }
    }

    /// <summary>Whether a Homestead blueprint of that name is already there.</summary>
    private bool HomesteadExists(string name) => File.Exists(Path.Combine(Status.Folder, Homestead.FileName(name)));

    /// <summary>Whether a copy holds ground (heights other than the "none" marker, -32768).</summary>
    internal static bool HasGround(JsonObject clip) => clip["rel"] is JsonArray rel && rel.Any(v => v != null && (int)v != -32768);

    /// <summary>
    /// What is said of a saved copy's ground: kept, left out as asked, or not kept because a blueprint cannot hold it
    /// (empty for a copy without).
    /// </summary>
    /// <param name="clip">The copy.</param>
    /// <param name="details">The details it was saved with.</param>
    internal static Said GroundSaid(JsonObject clip, Homestead.Details details) => !HasGround(clip) ? Said.Empty
        : details.Ground is not { Keep: true } ? Said.Of("blueprints.msg.groundLeftOut")
        : BlueprintGround.FromClip(clip) != null ? Said.Of("blueprints.msg.groundKept") : Said.Of("blueprints.msg.groundNotKept");

    /// <summary>Details that keep the copy's ground, when it has some.</summary>
    /// <param name="details">The details.</param>
    /// <param name="clip">The copy.</param>
    internal static Homestead.Details WithGround(Homestead.Details details, JsonObject clip) => HasGround(clip) ? details with { Ground = new(true) } : details;

    /// <summary>The sentence ending a message while Homestead is not installed, empty when it is.</summary>
    private Said Reminder => Status.Installed ? Said.Empty : Said.Of("blueprints.msg.notInstalledYet");
}
