# Valheim World Editor help

The Valheim World Editor opens a Valheim world, saved or running, in a 3D window. Shape the ground, build, place and
move anything, then save it back or watch it change in game as you work.

**New here?** [Install the editor](start/install.md), then follow [your first edit](start/first-edit.md): ten minutes
on a copy of a world, nothing to lose. Looking for something? Search the help (`Ctrl+F` in the Help window), or start
from a task below. In the editor, `F1` or the small **?** at the top of a panel opens the help at that tool.

> [!IMPORTANT]
> Keep a copy of a world before you change it: see [Back up a world before editing](guides/back-up-a-world.md). The
> editor checks that every save reads back correctly before it lets the old one go, but it keeps no copy of its own.

## Getting started

- [Install the editor](start/install.md): download, first start on Windows, Linux or macOS, and the plugin for live
  editing.
- [Your first edit](start/first-edit.md): open a copy of a world, raise a hill, plant trees, save, and see it in game.
- [Your first build](start/first-build.md): build a hut in the Workshop, save it as a blueprint and paste it into a
  world.

## Edit worlds

- [Back up a world before editing](guides/back-up-a-world.md)
- [Open a world that is not in the list](guides/open-a-world.md)
- [Edit the world you are playing](guides/edit-your-game-live.md)
- [Edit a dedicated server while people play](guides/edit-a-server-live.md)
- [Edit a rented or panel-hosted server](guides/edit-a-rented-server.md): over SFTP, nothing to install
- [Undo a step, take back one change, or discard everything](guides/undo-changes.md)
- [Restore one area from a backup](guides/restore-from-backup.md)
- [Generate zones again](guides/reset-zones.md)
- [Find an object, a chest's item or a sign](guides/find-things.md)
- [Change many objects at once](guides/change-many-objects.md)
- [Edit a world made with Expand World, Riverheim or Tunnelheim](guides/use-mods-worlds.md)

## Shape the land

- [Raise or dig past the game's 8 m limit](guides/raise-past-the-limit.md)
- [Make a road or a ramp up a hill](guides/make-a-road.md)
- [Dig a river or a pond](guides/make-a-river.md)
- [Clear trees and rocks, level a building site](guides/clear-an-area.md)

## Build and fill

- [Plant a forest, a field or a hedge](guides/plant-a-forest.md)
- [Move or copy a building](guides/move-a-building.md)
- [Change what a chest holds or a sign says](guides/fill-a-chest.md)
- [Paste a blueprint into a world](guides/paste-a-blueprint.md)
- [Generate a dungeon and put it in the world](guides/make-a-dungeon.md)
- [Find a seed with what you want near the start](guides/find-a-seed.md)
- [Let Claude shape or build](guides/connect-claude.md)

## Tools

- [The editor window](editor-basics.md): the start page, the top bar, the tool rail, the camera, the area, saving,
  History, the View panel and Cut.
- [The world map](map.md): find a place, open it in 3D, search the whole world and change what is found, see
  which zones are the heaviest, generate zones nobody has visited.
- [World settings](world-settings.md): bosses defeated, world modifiers, global keys and the day.
- [Sculpt and paint](terrain.md): the ground brushes, stamps and No limit.
- [Landform](landform.md): a whole landform in one click, from a formula of your own (hills, craters, plateaus,
  moats), the mountain generator (peaks, ridges and volcanoes past the game's limit) or a picture.
- [Path](path.md): roads, ramps and rivers along a line.
- [Mask](masks.md): keep any tool to a biome, a height, a slope or a paint; its card also holds the No limit switch.
- [Measure and overlays](measure.md): distances, slopes, slope colours and height lines.
- [Region, copy and paste](area.md): level or paint a box or polygon, pick its objects, copy and paste it, regrow it
  or restore it from a backup.
- [Place](place.md): trees, rocks, crops and spawn points.
- [Build](build.md): the pieces players build, one at a time or along lines, with the building bar.
- [Select](select.md): pick, move, turn, copy, replace and delete objects, and look inside them.
- [The Workshop](workshop.md): build on a blank plot and keep it as a blueprint.
- [Dungeons](dungeons.md): look inside a dungeon, generate one, or edit the game's rooms one by one.
- [A new world](new-world.md): see a seed's world before it exists, and make it.
- [Draw a world](draw-world.md): paint the biomes, rivers, lakes and seas of your own world.
- [Live mode](live-mode.md): Apply live, Auto, Reload and the players, while the game runs.
- [Script](scripting.md): shape, paint and fill an area with C# scripts.
- [Claude](claude.md): what Claude can do in the editor, and its limits.

## How it works

- [Areas and zones](concepts/areas-and-zones.md): why the editor opens a block of the world at a time.
- [Saving and history](concepts/saving-and-history.md): pending changes, saving, applying live, undo and backups.
- [Ground limits](concepts/ground-limits.md): the game's 8 m limit and how the editor goes past it.
- [Live editing](concepts/live-editing.md): how the editor talks to a running game.
- [Objects](concepts/objects.md): what an object is, snapping, the support check, growing rules, spawn points.
- [Dungeons in the game](concepts/dungeons.md): how the game keeps dungeons, and how the generator builds one.
- [Safety](concepts/safety.md): what the editor writes, and why nothing leaves your computer.

## Help

- [Troubleshooting](help/troubleshooting.md): what to do when something does not work.
- [Questions](help/faq.md): short answers to what people ask most.
- [Shortcuts](help/shortcuts.md): every key and mouse action.
- [Glossary](help/glossary.md): the words the editor uses.

## For translators and mod authors

- [Translating](translating.md): the language catalogues, how to make one, and how to translate this documentation.
- [For mod authors](modding.md): what the editor learns from mods, `worldeditor.json`, extensions and add-ons.
