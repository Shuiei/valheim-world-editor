# World map

See the whole world, pick the place to edit in 3D, go to coordinates, keep places as bookmarks, search every object,
chest and sign, change what the search found, find the zones that hold the most, generate zones nobody has visited,
reset zones anywhere at once, and save what is waiting.

**Where:** opens with every world; **Map** in the editor's top bar goes back to it · **Key:** none (`F1` opens this
page) · **Works in:**
saved worlds, live

> [!WARNING]
> **Close the game or stop the server before you save a world offline.** A running game writes over the world files
> when it saves, and your changes, zone resets included, are lost. To change a world while it runs, use
> [live mode](live-mode.md).

![The world map with a zone picked: the area to open outlined in light blue, Edit in 3D and the size list in the side panel](images/map.webp)
*A zone is picked: the light blue square is the area **Edit in 3D** will open, at the size chosen next to the button.*

The map is drawn as the game draws its own, from the world's data, so it looks like the in-game map with everything
revealed. The start and the traders (once their zone is made) show their icons as in game.

## Use it

1. Drag to move the map; turn the mouse wheel to zoom towards the pointer.
2. Click a spot. The side panel shows its zone and biome ("Zone 12, -4 · Black Forest"), and the area that will open
   is outlined in light blue.
3. In the side panel, choose the size in the list next to **Edit in 3D**.
4. Press **Edit in 3D**. The [3D editor](editor-basics.md) opens around the zone you clicked.

The map remembers where you last looked, also the next time you start the editor. The box at the bottom shows the
point under the pointer: its coordinates, zone and biome ("x 812, z -260 · zone 13, -4 · Meadows"), and its area's
alt biome when it has one ("alt biome Dark Meadows", shown a few seconds after the map opens).

## Settings

The top of the side panel gives the world's name, seed, save number and how many objects it holds (live: the
connection instead of the save number); after a save it shows the new save number. **Worlds** goes back to the start
page: with changes pending it asks first, and **Leave anyway** loses them.

| Setting | What it does |
|---|---|
| **World settings** | Opens the [World settings](world-settings.md) page: bosses defeated, world modifiers, global keys and the day. |
| **Reload from the game** | Live only: reads the whole world again from the running game. The line above lists the players online ("Live world · 2 player(s) online: Ragnar, Freya"). |
| **Save to world…** / **Apply live** | Writes every pending change into the world files (live: sends it to the running game). The line above says what is waiting, for example "Not saved yet: 3 zones of ground, 12 deleted, 40 added, 25 zone reset(s)." |
| **Discard** | Throws away every change not saved or applied yet, after asking. |
| **Undo: …** / **Redo: …** | Shown when there is a change to take back, or to do again, without opening an area: see [Undo it from the map](#undo-it-from-the-map). |
| **Show buildings (N player-built pieces)** | Draws every player-built piece: footprints close up, dots further out, nothing zoomed far out. Ruins players built onto are drawn with the building. On at first. |
| **Show ruins (spoilers)** | Also draws the world's ruins (stone towers, ruined houses, Mistlands and Ashlands ruins), fainter. Click a zone with a dungeon's entrance to [look inside the dungeon](dungeons.md#look-inside-a-dungeon). Off at first, because it shows where they are. |
| **Show portals and their links (N: P linked pairs, A alone)** | Draws every portal as a violet dot, with a line between the two that share a tag (the pair the game joins); a portal with no partner is hollow. Zoomed in (8 m a pixel or closer) each tag is written beside its portal ("no tag" for an empty one). N counts the portals, P the linked pairs, A the portals with no partner. Portals added or deleted in the editor count once the map is shown again. Off at first, because it shows where every portal is. |
| **Outline edited zones** | Outlines zones whose ground was changed: a thin yellow line for changes already in the world, a thicker orange line for changes not saved or applied yet. On at first. |
| **Show painted ground (dirt, paved, fields) when zoomed in** | Close up, the map is drawn at 1 m detail with your pending ground changes; this also shows dirt, paved and cultivated ground. On at first. |
| **Zone grid** | Draws the lines between the 64 m [zones](concepts/areas-and-zones.md#zones), when zoomed in enough. |
| **Clouds (as in game)** | Draws the drifting cloud shadows of the in-game map. |
| **Show bookmarks** | Marks the world's [bookmarks](#bookmarks) on the map, with their names. On at first. Remembered between runs. |
| **Object density** | Colours each zone by how many objects it holds: see [Object density](#object-density). |
| **Edit in 3D** | Opens the 3D editor on the area around the picked zone. |
| Size list (next to **Edit in 3D**) | How much ground the editor loads: **3 × 3 zones (192 m)**, **5 × 5 zones (320 m)** (default), **7 × 7**, **9 × 9**, **13 × 13** or **17 × 17 zones (1088 m)**. Use 5 × 5 for most work, 9 × 9 or more to paste a town or raise a big mountain. Bigger areas are slower. You can change it later in the top bar. |

In live mode the players online show as blue dots with their names, updated every 5 seconds. Changes stay
[pending](concepts/saving-and-history.md#pending-changes) across areas: edit one area, come back to the map, open
another, and save everything at once.

## Go to coordinates

Type or paste a place in **Go to x, z** and press **Go** (or `Enter`). The map centres on it and picks its zone.
**Edit in 3D** then opens looking at that very place.

| You can type | Example |
|---|---|
| x and z, with a comma, a space or a semicolon between them | `812, -260` |
| x, height and z | `812 34 -260` |
| The line the game's `pos` command prints, whole | `Player position (X,Y,Z): (812, 34, -260) , Zone: 13,-4, …` |

Brackets and the letters x, y, z may stay. The map does not need the height; the 3D view uses it only for a dungeon,
which the game keeps high above the world. The box is read the same way in every language:

- A comma alone parts two numbers: `12,5` is x 12, z 5.
- With a space or a semicolon between the numbers, a comma inside one is a decimal comma: `12,5 30,2` is x 12.5, z 30.2.
- What can be read in two ways is refused, for example `12,5, 30`. Write decimals with a point.

A place outside the world is refused: the line under the box says how far the edge is.

**To copy coordinates**, point at the map and press `Ctrl+C`, or right-click and choose **Copy coordinates**. They are
copied as `812, -260`, in whole metres, ready for the box or for a message to a friend.

## Bookmarks

Keep places under a name and come back to them, from the map or from the 3D view. Only the editor knows them: the world
is not changed, and other players do not see them.

![The map with three bookmarks, each a small cream ribbon with its name, and their list in the side panel under Go to x, z](images/map-bookmarks.webp)
*Three bookmarks: their marks on the map, and their list in the side panel.*

**On the map:** click a place (or go to one), open **Bookmarks** and press **Keep this place…**. Or right-click the map
and choose **Keep as a bookmark…**.

**In the 3D view:** press the ribbon in the top bar, beside **Follow**, then **Keep this view…**. The bookmark also
keeps the camera: where it looks, its angle and its distance. Walking or flying, it keeps what you see ahead.

![The Bookmarks panel in the 3D editor: Keep this view… and three bookmarks with their coordinates, rename and delete buttons](images/bookmarks.webp)
*The same list in the 3D editor. Going to a bookmark brings back the view it was kept with.*

| Control | What it does |
|---|---|
| A bookmark in the list | Goes there. On the map: centres it and picks the zone, and **Edit in 3D** then opens with the bookmark's view. In 3D: turns the camera to it. Outside the open area, the area moves there first, as **Go** does for a player. |
| The pencil | Gives it another name. |
| The bin | Deletes it, after asking. |

A name left empty becomes "Place 1", "Place 2"… Two bookmarks may have the same name. A bookmark kept on the map has no
camera: the 3D view then looks at the place from above, at about 60 m.

Each world has its own list, by the world's name: a saved world and the same world opened live share it. The Workshop
has no bookmarks. They are kept in `bookmarks.json` in the [editor's own data folder](concepts/safety.md). When that file
is damaged, the editor says so and keeps it as `bookmarks.json.bad`.

## Search the world

![Search the world for Beech1: every beech pinned in orange, one picked with a gold ring, the counts and the list of results](images/map-search.webp)
*Each orange pin is one object found. The result picked in the list is larger, with a gold ring, and the map is
centred on it.*

1. Open **Search the world**.
2. Type part of a name or text, for example `Beech`, `Wood` or a sign's words. Letter case does not matter.
3. Choose what to look for (below).
4. Press **Find** (or `Enter`). Every result is pinned on the map and listed.
5. Click a result: the map centres on it and picks its zone. **Edit in 3D** then opens with that object selected.

| Look for | Finds |
|---|---|
| **Objects (by kind)** | Every object whose kind contains the text: `portal`, `Beech`, `chest`, `guard_stone`… |
| **Items in containers** | Every chest, cart, ship or other container holding an item whose name contains the text: `Wood`, `Draugr`, `Silver`… Each result says how many ("Wood ×50"). |
| **Texts (signs, portals, wards…)** | Every object with a text that contains it: sign texts, portal tags, ward and tombstone names. Each result shows the text that matched. |

A line above the results counts what was found per kind (per item for containers) and in all. The list shows the
first 300 results; up to 2,000 are pinned. For items and texts, the object's
[data](select.md) opens too, so you can change the chest's contents or the sign's text at once. Changing what to look
for searches again at once.

The search reads the world as it is in the editor: objects you placed but did not save are found, objects you deleted
but did not save are not. The game's own bookkeeping objects (names starting with `_`, such as `_ZoneCtrl`) are found
only when your text starts with `_` too.

### Change many results at once

Tick results and change them all in one step, wherever they are in the world. Step by step:
[Change many objects at once](guides/change-many-objects.md).

![The question before 1,068 birches in 343 zones are replaced with oaks, over the map with every birch pinned](images/map-bulk-summary.webp)
*Every birch of the world is ticked. Before anything changes, the question says how many objects, of which kinds, in
how many zones.*

Nothing is ticked at first. Tick results in the list, or the box under it, **All N results**: it takes every match, those
past the 300 listed and the 2,000 pinned too. Untick some in the list to leave them out.

| Button | Shown for | What it does |
|---|---|---|
| **Delete…** | Objects, texts | Deletes the ticked objects. A part of a mod's ship or train takes the whole of it along. |
| **Replace with…** | Objects, texts | Puts another kind in the place of each, facing the same way. What the old ones held does not come along; a piece keeps its builder. |
| **Change a value…** | Objects, texts | Changes one of the values the objects hold (health, fuel, builder…). The list says what each is now and how many objects have it. **Remove this value instead** takes it away; **Also give it to the objects that do not have it** adds it to the rest. |
| **Take out…** | Items | Takes the ticked items out of their containers. The other items stay. |
| **Change how many…** | Items | Sets how many each stack of the ticked items holds, up to the largest stack the game allows. |
| **Find and replace…** | Texts | Replaces a text in the ticked signs and portal tags. A portal links to the one with the same tag, so change both together. |

Some objects are always left as they are, and the question counts them by reason:

- Graves of dead players, unless graves are all you ticked.
- What the game or a mod keeps for itself: runestones, a mod's data, anything outside the map.
- With **Replace with…**, the parts of a mod's ship or train: delete them whole instead.
- Objects that are already as you ask, or do not have what is to change.

When the world has changed since the search, nothing is changed: the results are brought up to date, for you to look at
and tick again.

### Undo it from the map

A change to the ticked results is one step. The button **Undo: …** at the top of the side panel names it and takes it
back; **Redo: …** does it again. `Ctrl+Z` in any area does the same, and so does [History](editor-basics.md#history).

![The oaks found after the change, and the Undo button that names it at the top of the side panel](images/map-bulk-done.webp)
*The birches are oaks now, not saved yet: **Undo: Replaced 1,068 object(s) with Oak1 across the world** takes it back.*

The map takes back only changes made across the world. A later change in an area to the same objects comes first: open
that area and undo it there.

## Object density

Find what makes a place heavy: every zone is coloured by how many objects it holds.

![Zones coloured from dark violet to pale yellow by their objects, with the legend, the picked zone and the heaviest zones](images/map-density.webp)
*The paler the zone, the more it holds. The side panel gives the numbers of each colour, what the picked zone holds, and
the heaviest zones. Nearly all the bare squares in the forest are zones not generated yet, with a dungeon, a cave or a
farm.*

1. In the side panel, under **MAP**, tick **Object density**. The editor counts the objects of every zone (a moment).
2. Choose what to count (below).
3. Click a row of **Heaviest zones**: the map goes there. Or click any zone on the map.
4. Read **Picked zone**: how many objects it holds, its most common kinds, and the total with the zones around it.

| Count | What it counts |
|---|---|
| **Count everything** | Every object: trees, rocks, ruins, pieces, creatures, items. |
| **Count player-built pieces** | What a player built: the pieces that have a builder. |
| **Count creatures** | Creatures, wild and tamed, with the traders and birds. The points they spawn from are not creatures. |
| **Count dropped items** | Items lying in the world. Not what is in chests, nor food a player set on a table. |
| **Count lights and fires** | What burns fuel (fires, torches, smelters, ovens) and what is a lantern, candle or brazier by its name. Other things that glow, such as portals, and a mod's lamps under other names are missed. |

One object can be in two groups: a torch you built is a piece and a light.

**Also the game's own bookkeeping objects** adds what the game keeps for itself: zone markers, ground edits and the marks
of the world's places. Off at first, as they are not things you can see or remove.

> [!NOTE]
> **The count is only a hint.** A creature or a fire costs the game more than a rock, and computers differ. Nothing
> here says what frame rate you will get.

**The zones around it** are 5 × 5 zones, 25 with the picked one: about what the game loads at once round a player who
stands there. A game or server set to another simulation distance loads more or fewer.

The colours are not equal steps: they grow with the count (for example 1, 10, 30, 70, 150…), and follow what your world
holds. One huge base therefore does not leave the rest of the map in one colour. The rooms of a dungeon count in the zone
they lie above, that of the entrance or one beside it.

**A zone without colour** holds nothing of what you count, or the game has not generated it yet: it does when a player
first comes near. The map draws the forest from the world's seed, so there are trees on it even where nobody has been.
Click the zone, or point at it, to know: it says "not generated yet". [Generate zones](#generate-zones) makes
them, but those with a dungeon, a cave or a camp are left to the game.

Changes you have not saved yet are counted, and the line under **Count again** says when and from which save. In live mode
it also says when the world was read from the game: press **Reload from the game** to bring in what changed since.

## Generate zones

Make zones the game has not made yet, with their trees, rocks, ore, ruins and creature spawns, so that you can edit
places nobody has visited. Saved worlds only: a running game makes its own zones as players move.

![A spot picked beside the generated land, Generate round it… set to 4 zones, and the zones it takes in shaded green on the map](images/map-generate.webp)
*The number next to **Generate round it…** is the radius in zones. The zones it takes in turn green; those generated
already are left out.*

1. Close the game (or stop the server), and [back up the world](guides/back-up-a-world.md).
2. Click a spot on the map.
3. Next to **Generate round it…**, set how many zones round it (0 for that zone alone).
4. Press **Generate round it…**. A question says how many zones will be made, about how many objects and megabytes they
   add, and which zones are left to the game.
5. Press **Generate**. The zones are written into the world at once, by a save, together with the changes that were
   waiting.

![The question before generating: the number of zones, about how many objects and megabytes, the world's folder, and the zones left to the game with why](images/map-generate-ask.webp)
*Nothing is written before you press **Generate**. Zones with a dungeon are left to the game, which makes them when a
player comes near.*

To generate a whole ring or biome instead, open **Reset zones across the world**, choose biomes and **From the centre …
to … m**, and press **Generate…** there. Only those two choices count, as the others are about what stands in a zone.

![The same spot in 3D before and after: bare ground on the left, forest and rocks on the right](images/generate-before-after.webp)
*The same spot before and after **Generate**.*

**What is generated** is what the game would make from the seed: the same places, and nearly all the same trees and
rocks at the same spots. Zones generated already are never touched. The world stays a normal one: the game, servers and
players need no mod for it.

**What is left to the game**, and listed with the reason:

- zones with a dungeon entrance or a cave: the game lays the rooms out itself;
- camps and villages the game lays out itself (Fuling villages, Meadows farms and the like);
- places the world keeps only one of, such as a trader with several possible spots: the first spot players reach gets it;
- places the editor does not know, for example a mod's.

The game makes these zones as usual when a player comes near.

**To take generated zones back**, [reset them](#reset-zones-across-the-world): they are then not generated, as before.
**Discard** and undo do not take them back, as they are saved already.

## Reset zones across the world

![Reset zones across the world: Meadows zones marked for reset in red, Black Forest zones matching in blue, the count line under the buttons](images/map-reset.webp)
*The Meadows zones were marked for reset (red), then **Black Forest** chosen and **Show matching** pressed (blue). The
line under the buttons counts both.*

Pick zones anywhere in the world by what they are, and have the game generate them again: new trees, rocks, ore and
dungeons, for example after a Valheim update, in places nobody built. To reset the zones under one selection, use the
[Region](area.md#reset-zones) tool instead, which has the same two switches and marks the same way; step by step:
[Generate zones again](guides/reset-zones.md).

1. Open **Reset zones across the world**.
2. Set the filter (below).
3. Press **Show matching**. The first time, the editor reads every zone (a moment). Matching zones turn blue and a line
   says "N of M zones match (K objects in them)". From then on the map follows the filter as you change it.
4. Press **Mark for reset…** and agree. The matching zones turn red.
5. **Save to world** (offline) or **Apply live** does the reset. Until then, **Unmark all** cancels it, and **Unmark
   matching** cancels it for the zones the filter matches now.

> [!CAUTION]
> **A reset cannot be undone once it is saved or applied.** Every object in the zone is removed but players'
> tombstones and, with **Keep my buildings** on, player-built pieces: trees, rocks, ore, ruins, dungeon entrances,
> items on the ground and creatures, tamed animals too. Move tamed animals out first, and
> [back up the world](guides/back-up-a-world.md).

| Setting | What it does |
|---|---|
| Biome buttons (**Meadows** … **Ocean**) | Only zones whose middle is in one of the biomes switched on. None on: every biome. |
| **No buildings in the zone or within N zone(s)** | Leaves out zones within N zones of player-built pieces, diagonals included (0 to 50; 2 at first). On at first. With this off, a zone that holds pieces is still left out while **Keep my buildings** is on. |
| **No ground edits** | Leaves out zones whose ground was changed (in game or in the editor). On at first. |
| **Only zones the game generated** | Only zones a player has already been near. Off: also zones that only hold objects or ground edits from the editor. On at first. |
| **From the centre … to … m** | Only zones at this distance from the world's middle. Empty: no limit (the world's edge is at 10,500 m). For example, reset only the outer rings. |
| **Keep my buildings** | On at first: buildings are never reset from the map, and a zone that holds player-built pieces never matches. Off, and with **No buildings…** off too, zones with buildings match like any other and their buildings go with the rest; the question before marking says so. |
| **Also undo their ground edits** | The reset also takes away the zones' ground changes, back to the seed's ground. Matters only when **No ground edits** is off. Off at first here (the Region tool's is on at first). |
| **Show matching** | Shades the matching zones blue and counts them and the objects in them. |
| **Mark for reset…** | Marks every matching zone for reset (red), after asking. |
| **Unmark matching** | Cancels the reset of the matching zones that are marked; the other marks stay. |
| **Unmark all** | Cancels every zone reset that is marked, also those marked with the Region tool. |
| **Generate…** | Generates the zones not made yet in the chosen biomes and distances (saved worlds only). See [Generate zones](#generate-zones). |

The next time a player comes near a reset zone, the game generates it again from the seed, its location (ruin,
dungeon, altar) included. Live, that happens at once where players are; after a live reset the editor reads the world
again, and the history comes along without what it did in the reset zones.

## Edited zones

**Edited zones (N)** lists every zone whose ground was changed, most changed first. Each row gives the zone, how many
height points (`h`) and paint points (`p`) were changed, the range of the height changes (`-2.4 … 6.0 m`), and "(not
saved)" when some changes are pending ("(not applied)" in a live world). Click a row to zoom in on that zone and pick
it, ready for **Edit in 3D**.

![The map close in: four edited zones outlined thin yellow and two thicker orange, the Edited zones (6) list with h and p counts, two rows marked (not saved)](images/map-edited-zones.webp)
*Four zones saved (thin yellow) and two edited since (thicker orange): the list marks the pending ones "(not saved)".*

## Shortcuts

| Key or mouse | What it does |
|---|---|
| Drag | Move the map. |
| Mouse wheel | Zoom towards the pointer. |
| Click | Pick the zone there. |
| Right-click | Copy the coordinates there, or keep the place as a bookmark. |
| `Ctrl+C` | Copy the coordinates under the pointer. |
| `Enter` in **Go to x, z** | Go there. |
| `Enter` in the search box | Find. |

## Tips and limits

- **The map shows the world as it was read.** Live, the 3D editor follows what players change in the open area, but
  the rest of the map changes only with **Reload from the game**.
- **Zoomed in closer than about 6 m a pixel**, the part in view is drawn again at 1 m detail, with your pending ground
  changes in it.
- **Only zones inside the world** are listed for reset. A dedicated server with nobody online also generates zones far
  outside the world: those are left out.
- **To take a change back**, **Undo** takes back a change to many results, **Unmark all** cancels marked resets, and
  **Discard** drops everything pending. To undo a change made in an area, open the area in 3D and press `Ctrl+Z` or use
  History: see
  [Undo a step, take back one change, or discard everything](guides/undo-changes.md).
- **Generating is limited to 2,500 zones at once** (about 28 zones round a spot). Choose a smaller part, and repeat.
- **"The current game has not laid out this world's places"**: the world was last played in an older Valheim, or made
  by an older editor. Load it once in the game, leave, and open it again. Worlds of a world generation mod need the
  same, so that their places are the mod's own.
- **Search finds nothing?** Check the spelling and the **Look for** choice; bookkeeping objects need a leading `_`.
- **Worlds made with Expand World**: with its add-on installed and on, a wider world shows whole, the location icons
  come from its data, and the readout adds the territory and the status effects a player gets there ("territory
  frost · effects Freezing (night)"). See
  [Edit a world made with Expand World, Riverheim or Tunnelheim](guides/use-mods-worlds.md).

## Related

- [Find an object, a chest's item or a sign](guides/find-things.md)
- [Change many objects at once](guides/change-many-objects.md)
- [Generate zones again](guides/reset-zones.md)
- [World settings](world-settings.md)
- [Back up a world before editing](guides/back-up-a-world.md)
- [Areas and zones](concepts/areas-and-zones.md)
- [Editor basics](editor-basics.md), [Live mode](live-mode.md)
