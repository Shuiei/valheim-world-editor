namespace TerrainEditor.DocsScreenshots;

/// <summary>The pictures of work brought back after a crash, and of the copy made before a world's first save.</summary>
public sealed partial class Scenes
{
    /// <summary>
    /// after-crash-offer.webp: a copy of the Docs world opened again after the editor was killed with changes waiting: the
    /// question offering them. after-crash-back.webp: brought back, the hill, the dirt and the trees pending in the 3D editor with their
    /// steps in History. backup-made.webp: the message after the first save, which names the copy of the world's
    /// folder. backup-list.webp: the Region tool's Back to a backup, on that copy.
    /// </summary>
    private void AfterCrash(Editor e)
    {
        string copy = CopyWorld();
        string root = System.IO.Path.GetDirectoryName(copy)!;
        try
        {
            e.Send($"world {copy}");
            CrashArea(e);
            Stroke(e, "D1", P(-6, 2), 10, hold: 3000, steps: 3);
            Stroke(e, "D6", P(8, -8), 6, hold: 800, steps: 3);
            e.Send("key T");
            Kinds(e, "Beech1", "Birch1");
            Nature(e);
            foreach (var (dx, dz) in new[] { (12, 0), (10, 8), (16, 4), (-14, 12), (-18, 4), (-16, -6) })
            {
                Single(e, P(dx, dz));
            }
            e.Send("key Escape");
            // Longer than the editor waits before it keeps what is pending.
            e.Send("wait 5000");
            e.Crash();
            e.Send($"world {copy}");
            e.Send("wait 1500");
            e.Shot(Out("after-crash-offer.webp"));
            e.Send("click Bring it back");
            ClickOkWhenShown(e);
            WaitForLook(e);
            // The switches and the closed View panel are remembered from before the crash.
            e.Send($"area {ZoneX} {ZoneZ} 1");
            e.CloseLocationNote();
            e.Send("click History");
            Camera(e, 0, 0, 200, 40, 62);
            e.Send("wait 1500");
            e.Shot(Out("after-crash-back.webp"));
            e.Send("click Save to world");
            e.Send("wait 800");
            e.Send("click Save");
            e.Send("wait 4000");
            e.Shot(Out("backup-made.webp"));
            e.Send("click OK");
            e.Send("click History");
            AreaAction(e, P(-20, -12), P(18, 16), "Back to a backup", apply: false);
            var made = Directory.GetLastWriteTime(Directory.GetDirectories(root, "Docs_backup_terraineditor-*").Single());
            e.Send(string.Format(System.Globalization.CultureInfo.InvariantCulture, "choose Editor · {0:g}", made));
            e.Send("wait 1500");
            e.Shot(Out("backup-list.webp"));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    /// <summary>The bare zone in the 3D editor, without the sea and the red limit marks, the View panel closed.</summary>
    private static void CrashArea(Editor e)
    {
        e.Send($"area {ZoneX} {ZoneZ} 1");
        e.CloseLocationNote();
        foreach (string sw in new[] { "Water", "Limit marks", "View" })
        {
            e.Send($"click {sw}");
        }
    }
}
