# Restore one area from a backup

Put one place back as it was in a backup, after griefing, a bad raid or an edit you regret, without rolling back the
rest of the world.

**You need:** a backup of the world from before the damage: the game's own next to the world folder
(`<World>_backup_auto-<date>`), the copy the editor made before your first save
(`<World>_backup_terraineditor-<date>`), or a server backup copied to this computer. The game closed, or
[live mode](edit-a-server-live.md).

1. Open the world and find the place on the [map](../map.md). Press **Edit in 3D**.
2. Press `B` ([Region](../area.md)), choose **Polygon** and click round the damaged place, a little wider than it.
3. Choose **Recover**, then **Back to a backup** in **Action**.
4. In **Backup**, choose a date before the damage ("Game · date" or "Editor · date"). For a server backup or
   another copy, choose **Another folder…** and pick it (live, this is the only way). The line under it says which save
   it is.

   ![The Region tool on Back to a backup: the Backup list set to Editor and a date, a box drawn round a hill and trees](../images/backup-list.webp)
   *The copy the editor made before the first save, chosen in **Backup**.*

   For a rented server's world, "Editor · date" is a download the editor kept.

5. Choose the kind chips to bring back. For a building, turn on **Your buildings**.
6. Leave **Ground (height and paint)** and **Objects of the kinds chosen above** ticked, or untick the one you do not
   want back.
7. Press **Back to the backup (Enter)**.
8. Look at the result. If it is right, **Save to world** (or **Apply live**).

![A griefed hut restored from the game's backup, before and after](../images/area-backup.webp)
*Left: a polygon round a hut with part of its near wall gone, **Back to a backup** chosen, the **Backup**
list open on the game's backup and **Your buildings** on. Right: after **Back to the backup (Enter)**, the wall is
whole again; the line above the button names the backup's save, the status bar counts what came back.*

## Check it worked

- The status bar says "Restored from the backup: the ground, N object(s) brought back, M removed."
- "Nothing to restore: the selection is as it was in the backup" means the backup has the same objects and ground
  there: choose an older backup.
- A restored chest has its contents again: click it with [Select](../select.md) (`E`) and press `I` to look inside.

## Undo it

`Ctrl+Z` takes the restore back: it is one step in History. After a save, undo it and save again. Objects of the
chosen kinds that are not in the backup are removed, so restore again from a newer backup if you lost something you
built later.

## Related

- [Region: Back to a backup](../area.md#back-to-a-backup)
- [Back up a world before editing](back-up-a-world.md)
- [Backups](../concepts/saving-and-history.md#backups)
