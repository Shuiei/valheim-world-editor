namespace TerrainEditor.App;

public static partial class SaveBackups
{
    /// <summary>
    /// Deletes the world's oldest copies past the number to keep, and what is left of one cut short by a crash. One that
    /// cannot be deleted stays (said in the log): the save goes on, its backup is made.
    /// </summary>
    /// <param name="world">The world's folder.</param>
    /// <param name="keep">How many to keep.</param>
    /// <param name="made">The copy just made, which always stays.</param>
    private static void Tidy(string world, int keep, string made)
    {
        try
        {
            string key = Places.FolderKey(world);
            var mine = Recorded().Where(c => c.World == key && c.Path != made).ToList();
            // Gone (deleted or renamed by the user), or changed since: not the editor's to count or to delete any more.
            var forget = mine.Where(c => !IsOurs(c, world)).Select(c => c.Path).ToHashSet();
            var ours = mine.Where(c => !forget.Contains(c.Path)).ToList();
            var whole = ours.Where(c => !c.Path.EndsWith(Unfinished, StringComparison.Ordinal)).ToList();
            foreach (var c in ours.Except(whole).Concat(whole.SkipLast(keep - 1)))
            {
                Delete(c);
                forget.Add(c.Path);
            }
            if (forget.Count > 0)
            {
                Forget(forget);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Caught(ex, "deleting a world's oldest backups (left where they are)");
        }
    }

    /// <summary>
    /// Whether a folder written down is still the copy the editor made: beside its world, under the name the editor
    /// gives, no link, and holding nothing but the files copied, at the sizes they had. (Fewer is well: the game takes
    /// an older save's files out of a backup.)
    /// </summary>
    internal static bool IsOurs(Copy c, string world)
    {
        string prefix = Path.GetFileName(world) + Mark, name = Path.GetFileName(c.Path);
        var folder = new DirectoryInfo(c.Path);
        if (!name.StartsWith(prefix, StringComparison.Ordinal) || !Dated().IsMatch(name[prefix.Length..])
            || !folder.Exists || folder.LinkTarget != null
            || Places.FolderKey(folder.Parent!.FullName) != Places.FolderKey(Path.GetDirectoryName(world)!))
        {
            return false;
        }
        bool making = c.Path.EndsWith(Unfinished, StringComparison.Ordinal);
        return folder.GetFileSystemInfos().All(e => e is FileInfo { LinkTarget: null } f
            && c.Files.TryGetValue(f.Name, out long size) && (f.Length == size || making && f.Length < size));
    }

    /// <summary>Deletes a copy: its files one by one, then the folder, which must be empty by then.</summary>
    private static void Delete(Copy c)
    {
        foreach (string name in c.Files.Keys)
        {
            File.Delete(Path.Combine(c.Path, name));
        }
        Directory.Delete(c.Path, recursive: false);
    }

    /// <summary>
    /// After a copy that failed: what there is of it goes, so nothing is left on a full disk. What cannot be deleted now
    /// is still written down, and goes with the next copy.
    /// </summary>
    private static void DropUnfinished(string making)
    {
        try
        {
            if (Recorded().Find(c => c.Path == making) is not { } c)
            {
                return;
            }
            if (Directory.Exists(making))
            {
                Delete(c);
            }
            Forget([making]);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Caught(ex, "clearing away a backup that could not be made (tried again with the next one)");
        }
    }
}
