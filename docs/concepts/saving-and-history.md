# Saving and history

Nothing you do in the editor touches the world until you say so. Your changes wait as **pending** changes, then go
into the world's files when you **Save to world**, or into the running game when you **Apply live**. The **History**
keeps every step, even after the editor closes, so you can take a change back later.

```text
  your edit ──► pending ──► Save to world ──► a new save in the world's folder   (offline)
                   │
                   └──────► Apply live ─────► the running game, which saves it    (live)
```

## Pending changes

Every stroke, click, paste or script run is one **step**, and it stays pending until it is saved or applied. The top
bar counts what is pending, in amber ("Unsaved: 3 zones, 1 deleted, 12 added, 1 reset", or "Not applied: …" live), and
reads "All saved" or "All applied" in grey when nothing waits:

| Count | What it is |
|---|---|
| **zones** | Zones whose ground (height or paint) really differs from the save. Raising then lowering back to the same height counts nothing. |
| **deleted** | Objects of the world that will be removed. |
| **added** | New objects: placed, pasted, copied or made by a tool. |
| **world setting(s)** | Bosses, world modifiers, global keys and the time changed on the [World settings](../world-settings.md) page. A modifier counts as one, however many keys the game keeps for it. |
| **reset** | Zones marked to be made again by the game (see [Resetting zones](areas-and-zones.md#resetting-zones)). |

Once you have saved, the counts are what differs from that save, so undoing a saved step makes it pending again. In
the 3D view each new object that is not saved yet carries a green dot (**View → Unsaved marks** hides them).

**Pending changes belong to the world.** They stay when you move the area, go back to the map or open another place,
and are all saved together (see [The area](areas-and-zones.md#the-area)). They are lost only when you quit without
saving (the editor asks first), throw them away, or **Reload** a live world (it asks first too). A crash does not lose
them: see [After a crash](#after-a-crash).

**Discard** throws away what is not saved or applied: it undoes the unsaved steps at the end of the history, newest
first, redoes saved or applied steps you undid since, and drops the rest of the redo list. Saved and applied steps
stay.

Some pending changes have no step in the open area's history (made in another area, on the
[World settings](../world-settings.md) page, or before the world was read again). Those can only go by reading the
whole world again from its files or from the game, which drops every pending change, so Discard asks a second time
before it does that.

Read again, the history stays as the world has it: from the files, the history kept at the last save; live (**Discard**
or **Reload**), every step the game has, applied and still undoable, while the steps not applied go with their changes.

## Saving a world

The game keeps a world as a folder of **numbered saves**: each save is a set of files (`_main.<n>.chunks`, `.db2`,
`.fwl2`, and a small `.ok` marker) plus chunk files holding the objects and the ground. **Save to world** works the way
the game does, so a world it saved opens in the game like any other:

1. **It writes a new save** with the next number. Only the chunk files that changed are written again; untouched
   objects are copied byte for byte. The `.ok` marker comes last, because the game only trusts a save that has it, so
   a save cut short is never taken for a good one. Each file keeps the save format it was read in, so worlds from
   Valheim 1.0.20 and later and from older versions both save, and open in the game that made them.
2. **It reads the new save back** and compares it with what it meant to write: the ground of the changed zones, the
   ground of every other zone, the number of objects, the reset zones, the world settings. If anything differs or fails,
   the new files are removed and the message ends with "Nothing changed". The old save has not been touched at that
   point.
3. **It tidies up.** The save you opened the world from is kept while the world is open, because each save is made
   from it. A save you made earlier in the same session is removed when you save again. When you leave the world,
   only the newest save stays.
4. **It writes the history** with the world (see [History](#history)).

**Generated zones** (see [Generate zones](../map.md#generate-zones)) are written by the same steps. The save read back must
hold exactly the zones and objects that were to be made, with every earlier object as it was. Generating is not a step of
the history: to take the zones back, reset them.

**Close the game first.** A running game or server keeps the world in memory and writes over your save the next time
it saves. To change a world while it runs, use [live mode](live-editing.md).

**What cannot be saved** is listed with the reason: edits in a zone no player has been near (the world has no data
there yet: see [Zones](areas-and-zones.md#zones)) and that you chose not to generate, and new ground in a world where nobody ever dug or levelled in game
(the editor makes ground edits by copying one the game made, so dig once anywhere in game first).

### The game saved since you opened it

If the game saved the world after the editor read it (you played between two saves), saving would throw away what
happened in the game, so the editor saves nothing. It offers to **bring your changes over** onto the game's save
instead: it makes each of your pending changes again on that save, finding objects by their kind and place, since
their ids change with every save (see [What an object is](objects.md#what-an-object-is)).

Where the game changed the same thing, it asks once per kind, **Keep mine** or **Keep the game's**:

| What clashes | Keep mine |
|---|---|
| Zones whose ground you both changed | Your changed points and paint go over the game's; the game's ground stays everywhere else in those zones. |
| Objects the game changed (a chest used, a sign, a plant growing) that you deleted, moved or edited | They are deleted, moved or edited as you did. |
| Objects the game removed (taken, destroyed, or a creature or ship that moved away) that you moved or edited | They come back where you put them. One that had only moved is then there twice. |

[World settings](../world-settings.md) you changed go over the game's without a question; the others stay as the game
has them. The clock keeps the later of the two times.

Nothing is written yet: the world is now the game's save with your changes pending on it. Look them over, then save.
History steps that touched something you gave to the game's version can no longer be undone, nor can the steps
before them; the message says how many were dropped. The World settings page starts with an empty undo list.

## Applying live

In [live mode](live-editing.md) the same button is **Apply live**. It sends the pending ground, objects and zone
resets to the running game, which shares them with every player there and saves them itself, like anything players
build. The steps sent are tagged **applied** in History; with **Auto** on, every step is applied as soon as you finish
it.

Applied steps can still be undone: undo (or **Remove** in History), then apply again.

- A **deleted** object comes back as a copy of what it was when the world was read, with its data (a chest with its
  contents as they were). To the game it is a new object.
- A **placed** object is removed again, even when another mod made it again under a new id meanwhile: the plugin
  finds it by its kind and place.
- A **moved** object moves back.
- A **zone reset** cannot be undone once applied.

## History

**History** (`L`) lists every step, newest first: its name ("Raise", "Paste ×3", "Removed: Place"), its time and what
it touched. Tags say a step is **applied** (saved or sent to the game), made by **Claude**, or from an **earlier
session**. It keeps every step by default, as long as they take less than 2 GB of memory (past that the oldest go
first); **Settings → History → Steps kept** keeps only that many instead.

![The History panel after five edits, the last one undone](../images/history.webp)
*The last step was undone with **Back to here**: it is greyed out and offers **Redo to here**.*

There are two ways back:

| | What it does | Example |
|---|---|---|
| **Back to here** | Undoes every step after this one, like `Ctrl+Z` many times. The later steps stay greyed out, to redo. A new change drops them. | You tried three things and want the world as it was before them. |
| **Remove** | Takes out this step only and keeps everything done after it: its height change comes off the points it touched, its paint goes where nothing repainted since, its objects go and the ones it deleted come back, its resets are cancelled. The removal is a new step, so `Ctrl+Z` brings it back. | Remove a tree line planted an hour ago without losing the ground work done since. |

**Take back Claude's changes** does a **Remove** for every step Claude made in the open area's history, and keeps
yours. Claude's steps made in other areas are kept aside (below): open those areas to take them back too.

### The history belongs to the world

The history comes along when you move or resize the area, when Follow grows it, and through the map. A step made
wholly in another area is kept aside while this one is open ("N step(s) made in other areas are kept"); it comes
back, ready to undo, when you open an area that holds it. A step only partly in the open area cannot be undone from
here, nor can the steps before it. Saving or applying from any area marks the steps of every area as saved.

A change made across the world from the map ([Change many results at once](../map.md#change-many-results-at-once)) can
be undone from any area, and from the map itself. Only a later step that touched the same objects must go first: while
that step is kept aside for its area, the change across the world waits with it.

Changes made on the [World settings](../world-settings.md) page belong to no area, so they are not in this list: that
page has its own undo and redo, which work after a save too, until you leave the world.

### Kept after the editor closes

After each **Save to world** or **Apply live**, the history is written to the editor's data folder (`history/`, one
file per world folder; live, one per connection and world). Open the world again, even days later, and the steps are
back, tagged **earlier session**. Undo puts the ground back, a deleted object back with its contents, a placed one away. Changes you neither saved nor
applied are not kept.

The world may have changed since (players built and dug, or the game saved it again), so the editor asks once before
the first step from an earlier session is undone or redone: doing it puts things back as they were, over what changed
since. A world only the editor saved since is not asked about.

### What a step cannot take back

The history is kept through every save and apply, zone resets and [No limit](ground-limits.md#no-limit) ground made
into ground discs included. A few things are past its reach:

- **A zone reset, once saved or applied.** The game makes the zone again: what the steps did there is left out of them
  (a step that was all there goes), and so is the step that marked the reset. Steps elsewhere stay.
- **Trees and rocks taken away under No limit ground**, once applied live or once the world is opened again: an undo
  does not bring them back. Use [Regrow nature](../area.md#regrow-nature).
- **Ground players changed since.** Opened again, the No limit ground of a zone saved as ground discs comes back with
  the history, so an undo puts back all the ground it changed, round the discs too. Where players dug in that zone
  since, the zone keeps what the game has: an undo puts back the step's own ground only.

## After a crash

While changes wait, the editor keeps them in its data folder: a second after you pause, and at least every 15 seconds
while you go on. After a crash, a power cut or a killed editor, open the world again and the editor says how many
steps it kept and when the last one was made:

| Answer | What it does |
|---|---|
| **Bring it back** | Your changes are pending again, with their history. Nothing is written to the world until you save. |
| **Throw it away** | Deletes what was kept. |
| **Not now** | Opens the world as it is. You are asked again the next time you open it. |

![The question shown on opening a world after a crash: how many steps were kept, when the last was made, and Bring it back, Throw it away and Not now](../images/after-crash-offer.webp)
*The question, over the map of the world just opened. Nothing is brought back until you choose.*

![The 3D editor after Bring it back: a raised hill, a patch of dirt and trees, 1 zone and 6 added objects unsaved, their steps in the History panel](../images/after-crash-back.webp)
*Brought back: the changes are pending again (**Unsaved** in the top bar), and History has their steps to undo.*

- **The world was saved since.** The editor makes your changes again on the world as it is now. Where both changed the
  same thing, it asks whose version stays, as **Bring my changes over** does, and it asks once before undoing those
  steps.
- **A live world.** The game went on without you, so it works the same way. Check what is back, then **Apply live**.
- **World settings** changed on [their page](../world-settings.md) come back too, without that page's own undo steps:
  **Discard** drops them, with every other change not saved.
- **The Workshop.** A building you had not saved as a blueprint is offered the next time you open the Workshop.
- Saving, **Discard** and **Leave anyway** remove what was kept: after those there is nothing to bring back.
- Of a very long history the newest steps are kept (about 256 MB of them). The changes themselves are always whole.
- With two editors open, each keeps its own work, and neither offers the other's.

If your changes cannot be kept (a full disk), the status bar says so once, and the editor goes on trying.

## Backups

The editor never touches the old save until the new one has read back correctly, and the save you opened from stays
until you leave the world. That protects you from a save going wrong.

For an edit you regret later, the editor copies the world's folder before your first save each time you open a world.
The copy goes next to the world as `<World>_backup_terraineditor-<date>`, and the message after the save names it. The
two newest are kept for each world: **World backups** in [Settings](../editor-basics.md#settings) changes how many, or
turns them off. The editor deletes only copies it made itself and that nobody changed since. If the copy cannot be made
(a full disk), nothing is saved, and the editor asks whether to save without one. Live there is no copy: the game's
computer keeps the world. Of a [rented server's world](../guides/edit-a-rented-server.md#a-rented-game-server) the
editor keeps the last five downloads instead, whatever that setting says.

![The message after the first save, naming the copy of the world's folder made before it](../images/backup-made.webp)
*After the first save: the message names the copy of the world as it was.*

Two copies do not go far back. Keep your own copy of any world you care about (see
[Back up a world before editing](../guides/back-up-a-world.md)): the editor never deletes it.

The game keeps its own backups next to the world folder too (`<World>_backup_auto-<date>`). The Region tool's **Back
to a backup** puts one selection back as it was in such a copy, without rolling back the whole world (see
[Restore one area from a backup](../guides/restore-from-backup.md)). It matches objects this way:

- An object in the selection now and in the backup, of the same kind, at the same place (within 1 cm) and facing the
  same way, is left alone.
- Every other object of the chosen kinds in the selection now is removed, even when its kind is hidden in View.
- Every object of the backup without a match comes back, with all its data: a chest with its contents, a sign with
  its text.
- Runestones are never touched.

The ground comes back exactly as in the backup, No limit ground included. A copy of another world (another seed) is
refused.
