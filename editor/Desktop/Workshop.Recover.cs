namespace TerrainEditor.Desktop;

public static partial class Workshop
{
    /// <summary>The plot with a building kept against a crash on it, as it was, with its history.</summary>
    /// <param name="title">The scene's name, shown as the title.</param>
    /// <param name="kept">What was kept.</param>
    internal static WorldScene Recover(string title, RecoveryFile.Contents kept)
    {
        var scene = Create(title, edits =>
        {
            edits.AddObjects(kept.Edits.Added);
            edits.KeepGone(kept.Edits.Gone);
            foreach (var z in kept.Zones)
            {
                edits.Put(z.Mine);
            }
        });
        scene.Ruin = kept.Plot?.Ruin == true;
        var s = scene.Session!;
        s.KeepIds(kept.Edits.Added.Concat(kept.Edits.Gone));
        s.Import(kept.History, ids => WorldScene.FindThings(scene.World, s.Edits, ids));
        return scene;
    }

    /// <summary>The ground the plot's steps are on: level everywhere, with the game's own height limits.</summary>
    internal static HistoryFile.Fitting Level() => new((_, _) => Ground, new Dictionary<(int, int), Editing.ZoneReset>(), Carried: true, (_, _) => 0f);
}
