# Draw a world

Paint your own world on a map, each biome, river, lake and sea where you want it, and see the world the game will make
from it.

**Where:** start page, **Create** → **A new world** → **Draw a world** · **Key:** none · **Works in:** the start page
(no world needs to be open)

<!-- picture: draw-world.webp: Draw a world, an island with a mountain range, a Black Forest, Plains, a river and the start point -->

You draw the master map: the whole world seen from above, north up, one pixel about 10 m. The drawing decides the
land's shape and where each biome is. Everything else stays the game's: the hills, rocks and trees of each biome, the
rivers and lakes it adds, and where it puts the start temple, the bosses' altars, the traders and the dungeons.

> [!IMPORTANT]
> A drawn world plays only with the **WorldEditorDrawnWorlds** mod, on the server and on every player's game: each game makes its
> own ground from the drawing. See [Play a drawn world](#play-a-drawn-world).

## Use it

1. On the start page, choose **A new world** under **Create**, then **Draw a world**. An empty sea is shown.
2. In the **Legend**, choose a kind (**Meadows** to start), then drag on the map to paint land. Set the brush's
   **Size** first: big for continents, small for rivers.
3. Paint the other biomes over it, then rivers, lakes and the sea along the coasts.
4. Optional: choose **Start point** and click where players should arrive, and a [marker](#markers) for a boss's
   altar or a trader you want somewhere.
5. Press **World** to see the world your drawing makes, with where the game will put its places. Press **Drawing** to
   paint again.
6. Press **Save…** to keep the drawing as a PNG picture.
7. Type the world's **Name**, choose where it is **Saved in**, and press **Create world**. The editor writes the world
   and opens its map.

## Settings

| Setting | What it does |
|---|---|
| **Brush** | Paints the kind chosen in the legend along your drag. |
| **Fill** | Paints the whole area you click (all of it of one kind, touching) with the kind chosen. |
| **Start point** | Puts the start where you click. Without one, the start is at the middle of the world. |
| **Size** | The brush's radius, from 10 m to 3 km. |
| **Markers** | Choose a boss's altar or a trader, then click where it goes. See [Markers](#markers). |
| **Remove marker** | Takes the chosen marker off the map: the game places that altar or trader itself again. |
| **Zones** | Name areas of the map, paint them, and choose their icon and outline colour. See [Zones](#zones). |
| **Legend** | The only colours a master map has: one per biome, and four for water. The number beside each is its share of the land (of the whole map for water). |
| **New** | Starts again on an empty sea. |
| **Open…** | Opens a master map saved as a PNG picture. |
| **Save…** | Saves the drawing as a PNG picture. |
| **Undo**, **Redo** | Takes back the last changes, or makes them again. |
| **From a heightmap…** | Starts a drawing from a heightmap. See [Start from a heightmap](#start-from-a-heightmap). |
| **Sea level** | How gray the heightmap is at the sea's surface, in percent (black 0, white 100). Set it before opening one. |
| **Seed** | Where the world's small things come from: bumps, trees, rocks, which spot each place takes. The drawing stays the same. |
| **Drawing**, **World** | Shows the drawing to paint on, or the world it makes. |
| **Name** | The world's name, as the game lists it (also its folder's name). |
| **Saved in** | Which of the game's world folders it goes in, as on [A new world](new-world.md#settings). |
| **Create world** | Makes the world and opens its map. A world of the same name already there is never written over. |

## The legend

| Kind | Colour | What it makes |
|---|---|---|
| Meadows | `#92A75C` | Meadows |
| Black Forest | `#6B743F` | Black Forest |
| Swamp | `#A37258` | Swamp: low, wet ground |
| Mountain | `#E0E0D6` | Mountain, rising the further inside it; foothills round it |
| Plains | `#E7AB78` | Plains, mostly flat |
| Mistlands | `#333333` | Mistlands |
| Ashlands | `#7B2020` | Ashlands |
| Deep North | `#FFFFFF` | Deep North |
| River | `#7CC4F0` | A channel under water, in the biome of its banks |
| Lake | `#3C8DD6` | Shallow water inland, in the biome of its shores |
| Sea | `#1F5FA8` | The sea, shallow along the coast |
| Deep sea | `#0B2A5B` | The deep sea |
| Start point | `#FF00FF` | Where players arrive (one pixel is enough) |

The colours are the game's map colours, so a drawing looks like the in-game map.

## Markers

A marker puts one boss's altar or one trader where you choose. The game then lays out that one there, and only that one:
it usually makes a few of each, and with a marker it makes just the one you placed. Everything else (the other altars,
the other traders, the dungeons) the game still places itself.

| Marker | Colour | Its biome |
|---|---|---|
| Eikthyr | `#FFFF00` | Meadows |
| The Elder | `#00FF00` | Black Forest |
| Bonemass | `#80FF00` | Swamp |
| Moder | `#00FFFF` | Mountain |
| Yagluth | `#FF8000` | Plains |
| The Queen | `#8000FF` | Mistlands |
| Fader | `#FF0000` | Ashlands |
| Haldor | `#0000FF` | Black Forest |
| Hildir | `#FF0080` | Meadows |
| The Bog Witch | `#00FF80` | Swamp |

Choose one under **Markers** and click on the map; click again elsewhere to move it. In a picture painted in another
program, a marker is a dot of its colour.

The game looks for a spot from the marker out, as it looks for the start temple from the start point, however far the
marker is from the middle of the world. It still asks for its own ground: the marker's biome, a height the place
accepts (Moder high in the Mountain, the Queen low in the Mistlands, near the coast), flat enough ground, and away from
the biome's edge. Where the ground under the marker is not right, it looks further out, and the
[Checks](#checks) say how far it went.

![Draw a world with markers for six bosses' altars and Haldor, Haldor chosen under Markers](images/draw-world-markers.webp)

*Markers on an island: each a square of its colour on the map, Haldor chosen to place or move.*

![The same drawing's World view: each marked place on its marker, Bonemass's altar on the only Swamp, far away](images/draw-world-markers-world.webp)

*Its World view: each altar and Haldor where their markers are. Bonemass's marker is off its biome, so the game put its
altar on the only Swamp, at the island's edge, and the Checks say how far.*

## Zones

A zone is an area of the map with a name: a region, a kingdom, a town to build. Each has an icon and an outline's
colour. In the game a player sees nothing of a zone until they walk into it; then its name shows on their map, and
its outline in its colour wherever they have explored. A zone nobody has found gives away neither its name nor where
its borders are.

1. Press **New zone…**, type its name (up to 40 characters), choose its icon and its colour:
   - **None** writes the name alone, as the game writes a pin's name.
   - **Fire**, **House**, **Hammer**, **Dot** or **Portal** puts that pin of the game's beside it.
2. Paint it on the map with **Paint zone** (the brush's size), or **Fill area** to put a whole island or patch of one
   biome into it. **Erase zone** takes cells out of any zone.
3. Choose a zone in the list to paint it; **Edit zone…** renames it, changes its icon or colour, or **Remove**s it.

A map keeps up to 100 zones; a zone with nothing painted is left out of the world. The name is written in the zone's
middle (on its own ground when the middle is outside it).

Zones change no land: the world is the same with or without them. They need the
[WorldEditorDrawnWorlds](#play-a-drawn-world) mod: each player finds the zones for themselves, and their character keeps what it has found, per world. Players
cannot remove or move a zone in the game. The minimap in the corner shows the outlines and icons; the game writes names
on the large map only. Zones work the same with Expand World Size (a bigger or stretched world) and after Upgrade
World resets zones of the world.

The zones are kept in the saved picture (notes in the PNG file, not its colours), so a picture painted in another
program has none until you paint them here.

![Draw a world with five zones on an island: Ravensholm, Southwatch, The Grey Marsh, Ironwood, Twin Isles](images/draw-world-zones.webp)

*Five zones, each tinted in its colour with its name in its middle.*

![The game's map (M) after walking into Ravensholm and Southwatch: their names and icons, and their outlines where the player has been](images/draw-world-zones-game.webp)

*In the game, after walking into Ravensholm and Southwatch: their names with their icons, and their red and orange
outlines only where the player has explored. The Grey Marsh and Ironwood are not found yet: nothing of them shows.*

![The minimap: where the two zones meet, each outline in its own colour](images/draw-world-zones-minimap.webp)

*The minimap where the two zones meet.*

## Draw in another program

A master map is a square PNG picture with the legend's colours. You can paint one in any paint program and open it
here:

- Any square size from 256 × 256 pixels works: it is scaled to 2048 × 2048 for the whole world, 20 km across. A
  smaller picture is refused (each of its pixels would be more than 78 m of the world); the same for a heightmap.
- Colours close to the legend's count as them, so soft or blurred edges are fine. Colours far from all of them are
  counted when you open the picture, and each is taken as the nearest colour of the legend.
- Several separate start points: only the first (the highest on the picture) is kept, and the [Checks](#checks) say
  so until you put the start yourself with **Start point**. The same for a marker drawn in several places.

## Start from a heightmap

A heightmap is a gray picture of the whole world, black lowest and white highest, north up: drawn in a paint program,
made with a terrain tool, or taken from real land. **From a heightmap…** turns one into a drawing:

- The heights are kept: the world's land has the heightmap's shape, and the drawing shows it in relief.
- Everything darker than the **Sea level** is sea (deep sea well under it).
- Each place above it gets the biome the game would give it at that height, for the seed in **Seed**: mountains where
  it is high, then the Meadows, Black Forest, Swamp, Plains and Mistlands by the game's own layout, the Ashlands and
  the Deep North past their edges.

Then paint over it like any drawing. A kind you paint holds the heights to what it needs: land painted in the sea rises
above the water, a mountain rises to the mountains' height, a river or a lake sinks under the water.

Land painted over high ground keeps its height: a hill of the heightmap painted Meadows stays a hill, as high as it
was. Where that is as high as the game's mountains, the drawing shows it in red, and the [Checks](#checks) say so
once it covers 100 cells or more (about a hectare): paint it Mountain for snow and Mountain creatures, or lower it in
the heightmap.

![Draw a world with a heightmap's hill painted Meadows, in red, and the Checks saying it is as high as mountains](images/draw-world-high-ground.webp)

*A hill of the heightmap painted Meadows rises over the mountains' height: the drawing shows it in red, and the Checks
say how much of it there is.*

**Save…** writes the heights beside the picture, as `<name>-heights.png` (a 16-bit gray picture). **Open…** reads them
back when they are there.

## The world it makes

**World** shows the world as the game will make it from the drawing, with the start (red), the bosses' altars (purple)
and the traders' spots (yellow). It takes a few seconds.

The game still lays out its places by its own rules: each altar, trader and dungeon only goes on its biome, at a height
it accepts, at its distance from the middle of the world. When a boss's altar or a trader has nowhere to go, the World
card names it: draw more of its biome, or bigger areas of it. The places are shown once the editor has read your Valheim's files.

## Checks

The **Checks** under the World card say what would not work, before you make the world. Those about the drawing update
as you paint:

- a picture with several start points, or a marker in several places (only the first of each is kept);
- the start point on water, or not in the Meadows (the game puts the start temple in the Meadows only);
- a biome not drawn, with what the game keeps there (its boss, its trader, its metal, its dungeons);
- no Black Forest along water: tin grows only on Black Forest shores;
- a [marker](#markers) on water, or on another biome than its place's;
- with a heightmap, land outside the Mountain as high as the game's mountains, 100 cells of it or more (any of it is
  shown in red on the drawing): there the biome stays the one you painted, without snow or Mountain creatures.

Those about the world come once **World** has laid it out (a few seconds more):

- a kind of dungeon the game lays out none of, or few of (under a quarter of what it lays out in a world);
- no Sunken Crypts (no iron), no Fuling villages (no black metal);
- a marked place the game put more than 300 m from its marker, or nowhere.

A check is a warning, not a stop: you can still make the world.

![Draw a world's World view of an island drawn without Ashlands, with its Checks: no Ashlands, few Sunken crypts, no Charred fortresses](images/draw-world-checks.webp)

*An island drawn without Ashlands and with a small Swamp: the Checks name the biome missing, the Sunken crypts the game
lays out few of (1 of 175, so little iron) and the Charred fortresses it lays out none of.*

## Play a drawn world

The drawing is kept inside the world's file: copy the world's folder and the drawing comes with it.

1. Install **WorldEditorDrawnWorlds** (the `WorldEditorDrawnWorlds` folder in the editor's download (on a Mac, the folder beside `ValheimWorldEditor.app` in the unzipped download), or `WorldEditorDrawnWorlds-<version>.zip` on
   the editor's [Releases](https://github.com/Shuiei/valheim-world-editor/releases) page) on the server, or in your own
   game if you host, the same way as any BepInEx mod: `WorldEditorDrawnWorlds.dll` into `BepInEx/plugins`.
2. Every player who joins installs it too. The server sends them the drawing as they join.
3. Start the world. The first start takes a little longer: the game lays out its places, as for any new world.

Without the mod, the game refuses the world (it says its version is not supported) rather than making a different
one. A world with [markers](#markers) or [zones](#zones) needs the mod of 1.132.0 or later for markers, 1.135.0 or
later for zones (named DrawnWorlds before 1.135.1): an older one refuses it. A server with the mod turns away players who do not have it.

Once made, a drawn world opens in the editor like any other world: shape it, build on it, edit it live.

## With Expand World

A drawn world plays with [Expand World](https://thunderstore.io/c/valheim/p/JereKuusela/Expand_World_Size/) too. The
editor reads the mods installed in your Valheim or mod manager profile, as on [A new world](new-world.md), and the
World view shows the world as the game with them makes it, with a line under **World** saying what it follows.

- **Expand World Size**: the drawing covers the whole world, however big. With **Stretch world** at 2 and **World
  radius** at 20000, it makes a world 40 km wide: each pixel of the drawing is about 20 m of ground instead of 10. The
  start point is stretched with the rest. A **World radius** larger than the stretch reaches (20000 with no stretch)
  leaves the drawing in the middle and sea around it.
- **Expand World Data**: the drawing chooses the biomes, not its world rules; its location, vegetation and other files
  still apply on the land you drew.

Install the same Expand World mods and settings on the server and in every player's game, as Expand World asks.

![Draw a world's World view of a drawn world under Expand World Size, radius 20000 and stretch 2, with its line under World](images/draw-world-expand-world.webp)

*Under Expand World Size (radius 20000, stretch 2) the drawing makes a world twice as wide; the line under World says
what the world follows.*

## Tips and limits

- The dashed circle is the world's edge. Past it the game sinks everything into the sea, whatever you draw there.
- Draw some sea between biomes and the world's edge, and along coasts, so that boats can reach them.
- The game adds its own small rivers and lakes on the land you draw.
- Leaving the page does not keep the drawing: **Save…** it first.

## Related

- [A new world](new-world.md): pick a seed's world and make it.
- [Areas and zones](concepts/areas-and-zones.md): how the game builds the world zone by zone.
