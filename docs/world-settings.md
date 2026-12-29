# World settings

Mark bosses as defeated or not, change the world modifiers, and move the world's clock on, without playing for it and
without a mod: a normal game or server reads what you set.

**Where:** the [world map](map.md), **World settings** in the side panel · **Key:** none · **Works in:** saved worlds
(live: to look at only)

![The World settings page: Eikthyr and The Elder checked, Day 12 at 8:00, Combat on Hard, 4 world settings waiting in the bar](images/world-settings.webp)
*Two bosses marked as defeated, the clock moved on to day 12, **Combat** on **Hard**: four changes, counted at the top
until you save them.*

> [!WARNING]
> **Close the game or stop the server before you save.** A running game writes over the world files when it saves, and
> your changes are lost.

## Use it

1. Open the world. On its map, press **World settings**.
2. Change what you want: check a boss, choose a modifier, set a day. Each change waits, like any
   [pending change](concepts/saving-and-history.md#pending-changes), and the bar at the top counts it.
3. At the top, press **Save to world…**: changes made in the 3D editor are saved with it.

![The question before saving: Write 10 world setting(s) into the world files?, the world's folder, three reminders, Save and Cancel](images/world-settings-save.webp)
*The last question before anything is written: how much changes, and in which folder.*

**Map** goes back to the map. The changes stay pending until you save or discard them.

## Bosses defeated

A checked boss is one the world remembers as defeated. The world uses it to choose which raids can come, what traders
sell and which creatures appear. The altars, the trophies and the powers players already have do not change.

A boss with several phases is half checked when only some of them are done. Checking it sets them all.

> [!NOTE]
> Each player's character also remembers the bosses it helped to defeat, in the character's own file. The editor does
> not change characters: with **Player based raids** on, raids follow those.

## Other global keys

The game and mods leave marks in a world, called global keys: "a troll was killed", a rate, a mod's own notes. The list
shows those the rest of the page does not, exactly as the world has them, with what the editor knows about each.

- **To add one,** type it in the box and press **Add**. The game's own keys are suggested as you type. A key with a
  value is its name, a space and the value: `staminarate 50`.
- **To remove one,** press the cross beside it.
- **A key without a cross** is a mod's, kept where mods describe the world itself (its size, its rules). It stays as it
  is.

Keys you do not touch are saved as they were, in the same order.

## World modifiers

The same presets, modifiers and switches as in the game's own menu, under the game's own names. Hover one to read what
the game says about it. The card opens on what the world is set to now.

| Setting | What it does |
|---|---|
| Presets (**Easy**, **Hard**, **Hammer Mode**…) | Sets every modifier and switch below at once. The preset the world is on is highlighted, and named in the line above. A world with a mix of its own has none highlighted. |
| **Combat**, **Death penalty**, **Resource Rate**, **Raid Rate**, **Portals** | One choice each. **Set by hand** means that the world has values none of the choices has, written under the list. Choosing one replaces them. |
| Switches (**No Build Cost**, **No Map**…) | On or off. |
| **Reset** | Every modifier and switch back to normal. Greyed out when they all are. |

![Preset Hardcore highlighted: Combat Very Hard, Death penalty Hardcore, Raid Rate More, No Map checked; left, two other global keys](images/world-settings-preset.webp)
*The preset **Hardcore** set the lists and **No Map** in one click. On the left, two keys added by hand, each with what
it stands for.*

> [!IMPORTANT]
> A dedicated server started with `-preset`, `-modifier`, `-resetmodifiers` or `-setkey` sets the modifiers again each
> time it starts. Take those out of its start command, or change them there instead.

## Time

The card shows the world's day and hour. The sun rises at 6:00 and sets at 18:00.

| Setting | What it does |
|---|---|
| **Day**, **at** | The day and the hour to put the world at. |
| **Set** | Puts the world there. |
| **Go to the next morning** | Puts the world at 6:00 of its next morning, as sleeping does. |

**The time only goes on, never back.** Every plant, barrel and spawn point remembers the time it started at. Put the
clock back, and all of them would stand still until it caught up again.

Moving on is like leaving the world alone for that long. When somebody comes near:

- crops and saplings are grown, and meads are ready;
- creatures, berries and mushrooms are back;
- fires and torches have burnt their fuel, and tamed animals are hungry;
- items left on the ground far from a base can be gone, and timed events can be over.

## Shortcuts

| Key | What it does |
|---|---|
| `Ctrl+Z` | Take back the last change made on this page. |
| `Ctrl+Y` or `Ctrl+Shift+Z` | Make it again. |
| `Ctrl+S` | Save to world. |

## Tips and limits

- **Undo works after a save too.** Undo the change on this page, then save again. The page's undo is its own: the
  changes are not in an area's [History](concepts/saving-and-history.md#history), and the list is empty again when you
  open the world anew.
- **After a crash** the changes not saved yet are offered again, with those made in the 3D editor: see
  [After a crash](concepts/saving-and-history.md#after-a-crash).
- **Discard** drops every change not saved yet, those made in the 3D editor included, after asking.
- **The settings are back as they were in game?** See
  [World settings go back in game](help/troubleshooting.md#world-settings-go-back-in-game).
- **Before a big step in time,** [make a copy of the world](guides/back-up-a-world.md) of your own, beside the one the
  editor makes before your first save: once players have been in the
  world, what grew or burnt cannot be put back.
- **Live,** the page shows the running game's settings and changes nothing.
- **Worlds of Expand World Data:** what **Regrow nature** plants, and what grows in the zones the map's
  [Generate](map.md#generate-zones) makes, follows the bosses as you have them on this page.

## Related

- [World map](map.md)
- [Back up a world before editing](guides/back-up-a-world.md)
- [Saving and history](concepts/saving-and-history.md)
- [A new world](new-world.md)
