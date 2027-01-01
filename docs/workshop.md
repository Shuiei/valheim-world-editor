# Workshop

Build on a blank plot with every piece the game has, see what would hold and what it costs, and keep it as a
blueprint to build in game or paste into any world.

**Where:** start page, **The Workshop** → **Open the Workshop**; in a world, **Blueprints** (tool rail, **CREATE** section)
→ **New blueprint** · **Key:** none · **Works in:** the Workshop's own plot (the
**Blueprints** panel works in saved worlds and live)

![A tall stone and wood house on the plot, tinted from light blue at the base to orange at the top, its overhang red](images/workshop.webp)
*A tall house with **Support check** on: the stone base light blue, the wooden walls above green, then yellow, then
orange near the top, and the overhang reaching out from the top row orange, then red. The top bar reads
`111 piece(s) · 1 would fall · saved`.*

A blueprint is a file of [Homestead](https://thunderstore.io/c/valheim/p/sighsorry/Homestead/), the in-game building
mod: the same file shows in Homestead's hammer tab, ready to build in game, and can be pasted into a world from the
editor.

## Use it

To build a hut and keep it:

1. On the start page, click **The Workshop**, then **Open the Workshop**. (From a world: **Blueprints** on the tool
   rail, then **New blueprint**; a world with unsaved changes asks first.)
2. In the **Build** dock along the bottom, pick a piece on the **Pieces** tab.
3. Click on the plot to put it down. It snaps to the pieces already there, like the hammer.
4. Turn the piece with `,` and `.`; lift it with `PgUp` and `PgDn` (or `Ctrl` + wheel); hold `Alt` to place it freely
   by a quarter metre. To move or delete pieces, press `E` (Select).
5. Watch the **Support check** colours and the "would fall" count in the top bar, and what it costs in the
   **Materials** panel at the right.
6. Click **Save blueprint** (`Ctrl+S`), and give it a name, a description and tags.
7. Click **Start** to go back to the start page.

To change a saved blueprint, click it under **Your blueprints** on the start page (or on **Home**), or click **Open**
beside it in the library (a world's Blueprints panel, or the Workshop's **Library** tab).

![The Workshop on the start page](images/start-workshop.webp)
*The start page's **The Workshop**: **Open the Workshop**, **Get Homestead** (it is not installed here), and three
blueprints under **Your blueprints**, each with its picture, newest first.*

## The plot

The plot is not part of any world: 3 × 3 zones (192 m across) of flat meadow at one height. Its middle, at ground
level, is the blueprint's **anchor**, the point Homestead measures every piece from.

- The tool rail has only [Build](build.md) (`U` or `T`), **Select** (`E`) and **View**. The ground tools are for
  worlds.
- Beside the rail, the **building bar**: **Snap**, **Grid**, **Turn by**, **Lift** and **Symmetry** (see
  [The building bar](#the-building-bar)).
- Along the bottom, the **Build dock**: the pieces, your mods' pieces and your blueprints (see
  [The Build dock](#the-build-dock)).
- At the right, the **Materials** panel: what the building costs (see [Materials](#materials)).
- **View** (`V`) has the look alone: **Game look**, **3D resolution**, **Time of day**, to see the building at dusk or
  at night by the light of its own fires and torches (see [Time of day](editor-basics.md#time-of-day)), and **Front
  arrow** (see [Which side is the front](build.md#which-side-is-the-front)).
- There is no Mask and no zone borders, and buildings are drawn solid.
- The top bar has **Start**, undo and redo, the **Support check** switch, **Save blueprint**, **Materials**,
  **History** and **View**. It counts the pieces, says how many would fall and whether the building is saved
  (`12 piece(s) · 2 would fall · not saved as a blueprint`).
- Under the title: what the building costs in game, in short; a long line ends in "…".
- The status bar has the **Cut** slider, as in a world (see [Cut](#cut)).

There is no **Discard**: undo, or open the blueprint again. Leaving with a building not saved as a blueprint
(**Start**, opening another, quitting) asks first.

![The Workshop with a small wooden hut on the plot and the Build panel on its wooden pieces](images/workshop-overview.webp)
*The Workshop with a small hut on the plot: the rail with only **Build**, **Select** and **View**, the building bar
beside it; the top bar with **Start**, **Support check**, the piece count, **Save blueprint**,
**Materials**, **History** and **View**; the **Materials** panel at the right; the Build dock along the bottom on the
**Building** tab, with the four pieces picked last under **Recent** and the wooden wall chosen.*

## Settings

### The Build dock

The **Build** dock (the [Build](build.md) tool's, the same in a world) spans the bottom of the window, so the plot
keeps the rest. Its top row holds three tabs,
**Pieces**, **Mod pieces** and **Library**, then the tab's own choices and its search. Drag its top edge up or down
to make it taller or shorter, and click **▾** at its right end to fold it down to that row (**▴** opens it again).
Both are kept for the next time.

**Pieces** lists everything players build, each with a picture from the game's model:

| Tab | What it holds |
|---|---|
| **Building**, **Heavy building**, **Furniture**, **Crafting**, **Misc**, **More** | The hammer's own tabs, in the game's order. |
| **Plants** | The cultivator's pieces: crops, saplings and flowers. |
| **Feasts** | The serving tray's pieces. |

In each tab the pieces are grouped by the crafting station they need, in the order players get them (none, workbench,
stonecutter, forge, artisan table, black forge, galdr table), then by name. Each group starts with the station's name.

**Mod pieces** lists the pieces your mods add, one mod at a time: pick the mod in the list down its left side (with
its number of pieces). The headings are the mod's own groups (its crafting station for a piece without one). The
pieces come from two places:

- **The mods installed on this computer**, in the BepInEx folders the editor knows (your Valheim's, your mod manager
  profiles', those added in Settings). The editor reads their files, without the game, when the first world or the
  Workshop opens, and again only when they change (the first time can take a minute with many big mods; you can work
  meanwhile); **Rescan mods** reads them again now. Their names and pictures come from the mods'
  own files. A piece read this way snaps by its own snap points, but its cost is not known (the mods set it when the
  game starts): it reads `Cost unknown`, and [Materials](#materials) lists it under **No known recipe**.
- **A live game** running the mods with WorldEditorBridge (see [Live mode](live-mode.md#modded-games)): it tells their
  real names and costs, which win over what the files say.

Mods that make their pieces in code (Railroads) are listed through their [add-on](modding.md), which names them.

<!-- picture: workshop-mod-pieces.webp, the Mod pieces tab with Moonforged Build Pieces and Railroads installed: the two mods down its side, Moonforged's walls with their pictures, two of them snapped together on the plot -->

| Setting | What it does |
|---|---|
| **Search pieces** | Finds pieces in every tab, the mods' too, by name or prefab (`stone floor`, `woodwall`). Every word must match. |
| A piece's tile | Picks it. Its name and cost show at the dock's foot (`Wood Wall · Costs Wood 2 (needs Workbench)`), with its mod's name for a mod's piece. Point at a tile for its prefab name. |
| **Recent** | The last 12 pieces you picked, newest first, at the dock's foot: click one to pick it again. Kept for the next time. |

Each click puts down one piece. With no piece picked, Build picks the wooden wall. **Lay**, at the dock's foot, puts
the piece along a line, round a circle or a rectangle, or in a grid instead: see
[Lay pieces along a line or in a grid](build.md#lay-pieces-along-a-line-or-in-a-grid).

**Quick ways** while **Build** is on:

| Mouse | What it does |
|---|---|
| Drag | Lays a row of the piece from where you pressed: copies edge to edge, one piece's length apart (a wall's width, a floor's side), along whichever of the piece's sides is nearer the drag, at the first one's height, up to 64. A wall rows only along its width: turn it first to row it the other way. Let go to put the row down, one undo step. |
| `Shift` + right click | Takes away the piece under the pointer (`Ctrl+Z` brings it back). A right drag still turns the view, and `Shift` + right drag still slides it. |
| Middle click | Builds with the kind of the piece under the pointer, like an eyedropper: it is picked in the dock and first under **Recent**. A middle drag still slides the view. |

![A row of walls being dragged out beside the hut](images/workshop-row.webp)
*A drag from the left: a row of wooden walls laid end to end, see-through until the button is let go.*

### The building bar

The bar beside the tool rail holds how the piece goes down: **Snap** (**Auto**, **Manual**, **Free**), **Grid**,
**Turn by**, **Lift** and **Symmetry** (build one side, the other sides are built too: see
[Symmetry](build.md#symmetry)). It is the same bar in a world, where Select and Paste share it and it also has
**Built by**: see [The building bar](build.md#the-building-bar).

### Library tab

![The Library tab with two blueprints and a search](images/workshop-library.webp)
*The **Library** tab searching "hut": the search, **Import file…**, **New blueprint** and **Generate dungeon…** in the
dock's top row, then the two huts side by side (the tall house is left out), each with its picture, pieces, cost,
description, tags and its **Add**, **Open**, **Details**, **.vbuild** and **Delete** buttons.*

The Library is the same list as a world's [Blueprints panel](#blueprints-panel): the same blueprints, shown the same
way, with the same buttons. Only putting one down differs: the plot takes it with **Add** (or dragged), a world with
**Paste**.

| Setting | What it does |
|---|---|
| **Search blueprints** | Keeps the blueprints with every word you type in their name, maker, description or tags. |
| **Add** | Adds the blueprint to the plot, in its middle. One undo step. |
| Drag a blueprint onto the plot | Adds the blueprint where you drop it. |
| **Open** | The blueprint alone on the plot, to change it (asks first when the plot is not saved). **Save blueprint** writes it back. |
| **Details** | Changes its name, description, tags and the dungeon switch. A new name renames the file and picture when that name is free. For the blueprint on the plot, the Workshop takes the new name, and **Save blueprint** writes that file. |
| **.vbuild** | Writes its objects as a `.vbuild` file into the `export` folder of the editor's blueprints folder, and says where. |
| **Delete** | Removes its file and picture, after asking. Homestead loses it too. Deleting the blueprint on the plot leaves the building there, marked *not saved as a blueprint*. |
| Drop files on the plot | `.blueprint` and `.vbuild` files from your file manager are imported, then added where they land. Dropped on a world, they are only imported. |
| **Import file…** | Imports a `.blueprint` (Homestead, PlanBuild) or `.vbuild` file into the library. |
| **New blueprint** | A blank plot (asks first when the plot is not saved). |
| **Generate dungeon…** | Shows the dungeon generator (building pieces only; see [Dungeon](dungeons.md)). **Open on the plot** puts the dungeon there alone, **Add to the plot** adds it in the middle; either way its blueprint is kept in the library, without a `.png` picture beside it. **← Library** goes back. |

An opened or added blueprint keeps its exact form, moved as one so its lowest building piece sits on the plot. A
Homestead blueprint keeps its anchor at the plot's middle; other files are centred. Saving it again keeps the anchor's
height, so the building stands as before when Homestead builds it. Pieces from mods you do not have are left out, and
the message lists them. A blueprint opened from outside Homestead's folder asks before saving over a library blueprint
of the same name.

Blueprints from editor versions before Homestead are listed after the others, under **Older editor blueprints**:
**To Homestead** keeps one as a Homestead blueprint, which can then be added or opened.

### Materials

The **Materials** panel at the right lists what the building on the plot costs in game, and follows every change:

| Part | What it lists |
|---|---|
| **Materials** | Each material with how many, most first. |
| **Stations needed nearby** | The crafting stations that must be near to build it. |
| **No known recipe** | Pieces the editor knows no recipe for (a mod's, before a live game told it), by mod. They are not counted. |
| **Only the editor can place** | Statues, props, ships and creatures: Homestead's hammer skips them, so they are not counted. |

**Materials** in the top bar (or the panel's **✕**) closes and opens it; the Workshop remembers which.

### Support check

**Support check** (on by default) tints each building piece in the colours the game's build mode gives its support:

| Colour | Meaning |
|---|---|
| **Light blue** | Full support: it stands on the ground. |
| **Green** | Strong. |
| **Yellow**, **orange** | Weaker. |
| **Red** | About to break: in game it falls as soon as a player comes near. |

The top bar says how many pieces would fall, and **Save blueprint** asks first when some would (with the switch off
too: it only hides the colours). Stone stands tall but
cannot reach out; wood reaches further out but not as high. See [The support check](concepts/objects.md#the-support-check).

### Cut

![The same house with Cut, seen from above](images/workshop-cut.webp)
*The same house with **Cut at 3 m**, seen from above: everything above 3 m is hidden, so you see into its ground
floor, with the fire pit, the bed, the table and the chest.*

The **Cut** slider, in the status bar, hides everything above a height, 0 to 39 m above the plot, and the cursor goes
through what is hidden, so you can build inside. Its right end is off (`Cut: off`). It is the same slider as in a
world and in a dungeon, where its metres count from the ground or the dungeon's floor: see
[Cut](editor-basics.md#cut).

## Save a blueprint

**Save blueprint** (`Ctrl+S`) asks for:

| Field | What it is |
|---|---|
| **Name** | Homestead lists it under this name; the file is named after it. |
| **Description** | A few words, shown in the library and to people you share it with. Line breaks become spaces. |
| **Tags (separated by commas)** | Words to find it by: `house, viking, stone`. Up to 12, duplicates dropped. |
| **A dungeon: pasted into a world, it goes 5000 m up behind an entrance on the ground** | Makes it a dungeon blueprint: see [Dungeon](dungeons.md). |
| **Keep the ground it stands on (shape and paint)** | Only when there is ground to keep: in a world, or for a blueprint opened with its ground. On at first. See [The ground under a building](#the-ground-under-a-building). |

The dialog shows the **Cost in game**. Saving the blueprint you opened writes over it; another name makes a new one,
and replaces one of that name only after asking. A picture is saved beside the file (a `.png`, the building seen from
above at an angle, on a transparent background), which Homestead uses as its icon. It is drawn with the game's models
when the editor can read them, else each piece's shape in its material's colour. A blueprint made elsewhere without a
picture gets one drawn in the library, in memory only.

![The Save blueprint dialog over a small hut: name, description, tags, the dungeon switch and the cost](images/workshop-save-dialog.webp)
*Saving the hut: **Name** "Small hut", **Description** "A hut with a fire pit", **Tags** "house, wood", **A dungeon**
off, and the **Cost in game** line above **Save**.*

What is kept:

- **Everything that stands on the plot**, not the plot's own ground (a blueprint opened with its ground keeps that:
  see [The ground under a building](#the-ground-under-a-building)). The plot starts bare, so all of it is yours:
  the pieces you built, and whatever an opened or added blueprint brought (trees, rocks, creatures). There must be
  at least one building piece.
- **What objects hold**: a chest's contents, a sign's text, an item stand's item, a creature's stars. Select an object
  and press `I` to see or change it: see [Inspector](select.md).
- **Whether it is a ruin**: pieces with no builder, as the game's ruins and generated dungeons have. No builder is
  written for the rest: whoever builds it in game becomes its builder.
- **Editor-only pieces**: statues, props, ships and creatures. Homestead's hammer skips them; pasting from the editor
  places them. The library counts them (`2 of 40 piece(s) only the editor can place`), and the cost leaves them out.

## Export a 3D model

Take your building out of the editor: into Blender for pictures and videos, or onto your desk with a 3D printer.

1. Open or build it in the Workshop, then click **Export 3D model** in the top bar.
2. Choose **For Blender** or **For a 3D printer**.
3. For a printer, set its size: type the **Scale**, or the **Longest side** in centimetres. Each follows the other.
4. Click **Export…** and choose where to write the file. **Stop** stops it, and nothing is written.

![The Export as a 3D model dialog: For a 3D printer chosen, with its file, scale, size, thickness and three boxes to tick](images/workshop-export.webp)
*A house to be printed 15 cm wide: the scale that makes, and the size on the printer's bed.*

What you see is what is written: an object hidden in the view is left out, and the dialog says how many. The plot's
ground and the support check's colours are never in the file.

**For Blender** writes one `.glb` file. Open it with **File → Import → glTF 2.0**. Each piece is an object with its
name, at its real size in metres, with the game's textures and see-through glass.

**For a 3D printer** writes the building in one piece:

| Setting | What it does |
|---|---|
| **File** | **3MF** is smaller and holds its size in millimetres. **STL** opens in every slicer; if it asks, the file is in millimetres. |
| **Scale 1:** | How many times smaller than in the game: at 100, a 2 m wall is 2 cm wide. |
| **Longest side (cm)** | The print's longest side, base included. |
| **Thinnest part (mm)** | Straw, cloth, ropes and leaves are thinner than a printer can make: they get this thickness. 0.8 mm suits the usual 0.4 mm nozzle. |
| **A flat base under it** | A plate 2 mm thick at ground level, which rises to things that stand a little above it. What is under the ground is cut off. |
| **Keep the rooms empty** | Off, rooms are filled. On, they are hollow as in the game, and seen through the doors and windows. See below. |
| **Leave out what hangs in the air** | Drops the bits joined to nothing, such as loose leaves. A part less than half a metre from the rest, such as a handrail just over its posts, is joined to it instead, and a large one, such as a stair that stood on a hillside, gets a plinth. |

**Filled or empty rooms?** Filled rooms do not print as a solid block: your slicer makes the inside a light lattice,
mostly air (its *infill*). That lattice holds up the floors and the roof. Doors and windows stay as niches, and a porch
or an open shelter stays open. Tick **Keep the rooms empty** to look inside, for example to print the roof on its own.
Ceilings then need supports, which can be hard to take out of a room.

With the base, the low gap under a house is filled. The surface is smoothed a little: edges are rounded by about 0.2 mm.
Once written, the dialog says what was thickened or left out.

Tips for the print:

- **Larger is better.** At 15 cm a whole village loses its small details; a single house keeps its shingles.
- Overhanging roofs and balconies still need supports: turn them on in your slicer.
- To print one building of several, hide the others first ([Select](select.md)).

> [!IMPORTANT]
> The file holds Iron Gate's own models, read from your copy of Valheim. Keep it for your personal use.

## Blueprints panel

![The Blueprints panel with a saved hut](images/blueprints.webp)
*The **Blueprints** panel in a world: the Homestead banner, **Search blueprints** and **Import file…**, **New
blueprint**, the **Clipboard** with **Paste** and **Save as blueprint…**, then a saved hut with its picture, pieces,
cost and its **Paste**, **Open**, **Details**, **.vbuild** and **Delete** buttons.*

In a world, **Blueprints** on the tool rail (or **Blueprints…** in the Region panel) opens the library beside the rail;
**✕** goes back to View. A banner says whether Homestead is installed, with its version, or offers **Get Homestead**.
Each blueprint shows its picture, pieces, maker, the world it came from, `ground` when it keeps the ground it stood on,
its cost, description and tags.
**Search blueprints** matches name, maker, description and tags. It is the same list, with the same buttons, as the
Workshop's [Library tab](#library-tab); a blueprint without a picture gets one drawn here too.

| Button | What it does |
|---|---|
| **Paste** | Closes the panel and starts pasting it into the open area (see [Copy and paste](area.md#copy-and-paste)), with its ground when it keeps it. Kinds this world cannot make are left out and listed. A dungeon blueprint goes up behind an entrance instead. |
| **Open** | Opens it in the Workshop, alone on the plot, to change it. |
| **Details** | Changes its name, description, tags and the dungeon switch. A new name renames the file and picture when that name is free. |
| **.vbuild** | Writes its objects (not the ground) as a `.vbuild` file (BuildShare and older tools) into the `export` folder of the editor's blueprints folder, and says where. |
| **Delete** | Removes its file and picture, after asking. Homestead loses it too. |
| **Import file…** | Imports a `.blueprint` or `.vbuild` file. |
| **New blueprint** | Opens the Workshop on a blank plot. |

The **Clipboard** row, above the blueprints, shows what was copied last with the Region tool or with `Ctrl+C` in Select
(its size and how many objects), or that nothing is copied yet:

| Button | What it does |
|---|---|
| **Paste** | Pastes the clipboard, as `Ctrl+V` does. |
| **Save as blueprint…** | Saves the clipboard as a Homestead blueprint, with a name, description and tags, whether it is a dungeon (see [Dungeons](dungeons.md)), and [the ground it stands on](#the-ground-under-a-building). Builders are not kept. A blueprint with the same name is replaced, after asking. The same as **Save blueprint…** in the Region panel. |

Blueprints from editor versions before Homestead are under **Older editor blueprints**, with **Paste**, **To
Homestead** (keeps it as a Homestead blueprint with its ground, numbered when the name is taken), **.vbuild** and **Delete**.

**To save a blueprint from a world**, copy something with the Region or Select tool (`Ctrl+C`), open **Blueprints** on
the rail and click **Save as blueprint…** on the **Clipboard** row. See
[Paste a blueprint into a world](guides/paste-a-blueprint.md) for the other way.

### The ground under a building

A blueprint saved from a world can keep the ground its building stands on, height and paint: a cellar, a terrace or a
moat comes back with the house when you paste it somewhere else. It is the ground a copy holds: under each building
piece plus 1 m, fading out over 3 more metres (see [Copying](area.md#copy-and-paste)).

![Two huts on paved, fenced terraces in a meadow: the one saved, and the one pasted from the library](images/blueprint-ground.webp)
*A hut on a terrace, with a cellar dug beside it. Left: the one it was copied from. Right: the blueprint pasted from the
library on the flat meadow, turned 90°: the terrace, its paving and the cellar came with it.*

- **Saving.** The dialog has **Keep the ground it stands on (shape and paint)**, on at first: a ground left out when
  saving is gone, while one kept can still be left out when pasting. A copy without ground does not show it.
- **Pasting.** The ground turns and mirrors with the building. Untick **Ground shape and paint** in the
  [Paste panel](area.md#pasting) to paste the building alone.
- **In game.** Homestead and PlanBuild build the pieces and pass over the ground: they do not change the terrain. A
  blueprint that one of these mods saves again loses its ground.
- **In the Workshop.** The plot stays flat and does not show the ground, but saving keeps it. When the building was
  moved, turned or mostly rebuilt, the dialog says that the ground may no longer fit it: untick the box to drop
  it. A blueprint added to the plot from the library leaves its ground out, and the message says so.
- **A dungeon** blueprint is pasted 5000 m up, without any ground.
- **A damaged ground** (a file cut short or changed by hand) is left out and the message says why; the building is
  still pasted.

![The Save blueprint dialog over the hut and its cellar, Keep the ground switched on](images/blueprint-ground-save.webp)
*Saving the hut from the world: **Keep the ground it stands on (shape and paint)** is on.*

## Blueprint files

Homestead builds the editor's blueprints in game, with a chest for the materials. The start page and the Blueprints
panel look for `Homestead.dll` in every `BepInEx/plugins` folder the editor knows: your Valheim's, the mod manager
profile the editor runs from, the folders added in Settings, and the r2modman and Thunderstore Mod Manager profiles.
Blueprints are saved where Homestead looks for them even when it is not installed, so they show in game once you
install it.

Blueprints live in Homestead's folder in Valheim's save folder (the one that has it already, else the save folder of
your worlds):

- Linux: `~/.config/unity3d/IronGate/Valheim/Homestead/Blueprints`
- Windows: `%USERPROFILE%\AppData\LocalLow\IronGate\Valheim\Homestead\Blueprints`

To share a building, share its `.blueprint` file and the `.png` beside it.

**Import** reads `.blueprint` files of Homestead and PlanBuild and `.vbuild` files. The ground the editor
kept in a `.blueprint` file comes with it; PlanBuild's own terrain marks do not.
The file becomes a Homestead blueprint under its own name, numbered (`House (2)`) when the name is taken. The message
says how many pieces were unknown and how many lines could not be read.

A Homestead blueprint is a PlanBuild `.blueprint` file with header lines (`#Name:`, `#Creator:`, `#Description:`,
`#Category:`, `#HomesteadVersion:`...) and one line per piece after `#Pieces`:
`prefab;Building;x;y;z;qx;qy;qz;qw;"";1;1;1`, its place in metres from the anchor, its turn and scale. The editor adds
its own lines (`#Tags:`, `#EditorData:` for what objects hold, `#EditorRuin:1`, `#EditorGround:` for
[the ground](#the-ground-under-a-building), one compressed line), which Homestead and PlanBuild skip, so
the file still builds in game. Pieces are written lowest first, to the millimetre. The file name is the blueprint's
name, with characters Windows or Linux refuse turned into `_`, at most 64 characters.

The cost comes from the recipes in your own Valheim: each piece's materials times how many, most first, with the
stations that must be near (`Wood 120 · Stone 64 · Core wood 20 · … (needs Stonecutter, Workbench)`). Pieces with no
known recipe (from mods) are listed apart; with none known, it reads `Cost unknown (pieces from mods?)`.

## Shortcuts

| Key or mouse | What it does |
|---|---|
| `U` or `T` | Build. Its keys (turn, lift, snap points, rows, lines) are on [Build](build.md#shortcuts)'s page. |
| `E` | Select: move, turn, delete pieces (with **Snap** on **Manual** in Build: the next snap point). |
| `Esc` | View. |
| `Ctrl+S` | Save blueprint. |
| `Ctrl+Z` | Undo. |
| `Ctrl+Y` or `Ctrl+Shift+Z` | Redo. |

All the editor's keys are in [Shortcuts](help/shortcuts.md).

## Tips and limits

- **Recover:** `Ctrl+Z` works on the plot. A saved blueprint stays in the library: **Open** brings it
  back. After a crash, the building you had not saved is offered when you open the Workshop again (see
  [After a crash](concepts/saving-and-history.md#after-a-crash)).
- A tab shows at most 300 pieces: search to find the others.
- **What comes back.** Pasted from the editor, a blueprint's objects hold what they held (chest contents, signs, the
  boss). Built in game with Homestead, it is only the pieces: chests are empty and no creatures come.
- Copy and paste are for worlds: `Ctrl+V` does nothing on the plot, so `Ctrl+X` there only removes the pieces
  (`Ctrl+Z` brings them back). To add a building, use **Add** or drag a blueprint in.
- A blueprint made with mods you do not have opens without their pieces; saving it then writes it without them.
- Creatures inside a building piece are stood on top of the highest piece under them (the message says how many).
  The top bar counts the ones still inside a piece.
- The support check leaves out rocks and trees (the plot has none) and counts mesh shapes by their box.
- Homestead checks versions with the server: a server that runs it disconnects players who do not have it (console
  players cannot have it). Players only need it in their own game to build blueprints.
- To build in a world's open ground or inside a dungeon with the same Build dock, see [Build](build.md) and
  [Dungeon](dungeons.md).
- **Claude** can build on the plot and save blueprints: see [Claude](claude.md).

## Related

- [Paste a blueprint into a world](guides/paste-a-blueprint.md)
- [Your first build](start/first-build.md)
- [The support check](concepts/objects.md#the-support-check) · [Snapping](concepts/objects.md#snapping)
- [Build](build.md) · [Dungeon](dungeons.md) · [Select](select.md)
