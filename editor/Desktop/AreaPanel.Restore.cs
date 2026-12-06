using System.Numerics;
using TerrainEditor.App;
using TerrainEditor.Editing;
using TerrainEditor.Save;

namespace TerrainEditor.Desktop;

public sealed partial class AreaPanel
{
    /// <summary>The backup's terrain (made once per backup read): the world's generator with the backup's own modifiers.</summary>
    /// <param name="bw">The backup.</param>
    /// <param name="current">The world shown, whose generator rules the backup shares.</param>
    private ValheimGen.TerrainService BackupTerrain(WorldSave bw, WorldSave current)
    {
        // The same backup with the same rules: an add-on's rules can make the same seed's ground another.
        if (_backupTerrain is { } t && ReferenceEquals(t.World, bw) && ReferenceEquals(t.Rules, current.Rules))
        {
            return t.Terrain;
        }
        bw.Rules = current.Rules;
        var terrain = new ValheimGen.TerrainService(bw, new Terrain.TerrainModifiers(bw));
        _backupTerrain = (bw, current.Rules, terrain);
        return terrain;
    }

    /// <summary>
    /// The terrain of the backup last restored from, with the rules it was made with (see <see cref="BackupTerrain"/>);
    /// let go with the backup (ForgetBackup).
    /// </summary>
    private (WorldSave World, ValheimGen.WorldRules Rules, ValheimGen.TerrainService Terrain)? _backupTerrain;

    /// <summary>
    /// Puts the ground and the objects of the chosen kinds inside the selection back as they were in a backup (each
    /// when its box is ticked), as one undo step. Objects unchanged since then (same kind, place and facing) are left
    /// alone; runestones are not touched.
    /// </summary>
    /// <param name="session">The session the restore is committed to (one undo step).</param>
    /// <param name="poly">The selection, in metres from the scene's corner.</param>
    /// <param name="path">The backup folder; null: the one chosen on the list.</param>
    internal async Task RestoreBackup(EditSession session, List<Vector2> poly, string? path = null)
    {
        var s = session.Scene;
        path ??= SelectedBackupPath();
        if (path == null)
        {
            Say(Said.Of("area.msg.chooseBackup"));
            return;
        }
        if (await OpenBackup(path, s.World) is not var (bw, be))
        {
            Say(BackupInfo.Text == _backupSaid.Shown ? _backupSaid : Said.Raw(BackupInfo.Text ?? ""));
            return;
        }
        if (!StillOpen(session))
        {
            return;
        }
        int groundPoints = 0;
        ValheimGen.TerrainService? bt = null;
        if (BackupGroundBox.IsChecked == true)
        {
            // The backup's terrain and the area's zones of it made off the UI thread (a first restore makes the world's
            // generator, and every zone is generated from its noise), before the commit takes them.
            var area = session.Ground;
            var world = s.World;
            bt = await Task.Run(() =>
            {
                var t = BackupTerrain(bw, world);
                Parallel.For(0, area.ZonesX * area.ZonesZ, k => t.Warm(area.X0 + k % area.ZonesX, area.Z0 + k / area.ZonesX));
                return t;
            });
            if (!StillOpen(session))
            {
                return;
            }
        }
        Func<Ground, (List<int>, (int, int, int, int))>? ground = bt == null ? null : g =>
        {
            var (touched, box) = RestoreGround(session, g, be, bt);
            groundPoints = touched.Count;
            return (touched, box);
        };
        var remove = new List<int>();
        var adds = new List<(NewObject, bool)>();
        if (BackupObjectsBox.IsChecked == true)
        {
            (remove, adds) = RestoreObjects(session, bw, poly);
        }
        if (ground == null && remove.Count == 0 && adds.Count == 0)
        {
            Say(Said.Of("area.msg.nothingRestore"));
            return;
        }
        var added = session.Commit(Lang.T("area.undo.restored"), ground, remove, adds);
        if (groundPoints == 0 && remove.Count == 0 && added.Count == 0)
        {
            Say(Said.Of("area.msg.nothingRestore"));
            return;
        }
        Say(groundPoints > 0 ? Said.Of("area.msg.restoredGround", added.Count, remove.Count) : Said.Of("area.msg.restored", added.Count, remove.Count));
    }
}
