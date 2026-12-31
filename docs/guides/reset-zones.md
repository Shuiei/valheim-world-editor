# Generate zones again

Have the game make chosen zones again from the seed, with new trees, rocks, ore and dungeons, for example to get a
Valheim update's new content in places nobody built.

**You need:** the world closed in the game (or the server stopped), or [live mode](edit-a-server-live.md), and a
[backup of the world](back-up-a-world.md): a saved reset cannot be undone.

1. In game, lead tamed animals away from the places you will reset: everything in a reset zone goes except
   tombstones and, with **Keep my buildings** on, player-built pieces. Then close the game (or stop the server),
   unless you edit live.
2. Back up the world.
3. Open the world. Its [map](../map.md) opens.
4. In the side panel, open **Reset zones across the world**.
5. Set the filter: the biomes to reset, and keep **No buildings in the zone or within N zone(s)** and **Keep my
   buildings** on so that bases and the land around them are left alone. Use **From the centre … to … m** to reset only part of the world.
6. Press **Show matching**. The first time, the editor reads every zone. Matching zones turn blue, and a line says how
   many match and how many objects they hold.
7. Change the filter until the blue zones are the ones you want.
8. Press **Mark for reset…**. The question says how many zones, what goes and whether your buildings are kept: read
   it, then agree. The zones turn red.
9. Click **Save to world** (or **Apply live**).

![Reset zones across the world: matching zones blue, marked zones red](../images/map-reset.webp)
*Blue zones match the filter; red zones are marked for reset.*

To reset only the zones under one place, use the [Region](../area.md#reset-zones) tool instead: draw a box over them,
choose **Recover**, then **Reset zones** in **Action**, and press **Reset zones… (Enter)**. It has the same **Keep my
buildings** and **Also undo their ground edits** switches as the map.

## Check it worked

- Before saving, the line under the buttons counts the zones marked for reset.
- In game, go to a reset zone: it is made again as you come near, with new trees, rocks and its location.

## Undo it

- **Before saving:** **Unmark all** (on the map or in the Region tool) cancels every marked reset, and **Unmark
  matching** only those of the zones the filter matches (one marked with the Region tool's **Reset zones**: `Ctrl+Z`
  too).
- **After saving:** it cannot be undone in the editor. Put back the world backup from step 2 (see
  [Back up a world before editing](back-up-a-world.md#undo-it)).

## Related

- [World map](../map.md#reset-zones-across-the-world)
- [Generate zones](../map.md#generate-zones) nobody has visited yet
- [Zones](../concepts/areas-and-zones.md#zones)
- [Back up a world before editing](back-up-a-world.md)
