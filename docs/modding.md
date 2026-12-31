# For mod authors

The editor works with building mods without anything from their authors: connected to a modded
game, it learns the mods' objects, draws them with their own models and names the data they keep.
This page is for mod authors who want more: an optional `worldeditor.json` file for what the editor
cannot guess, **linked objects** for mods that build one thing out of many objects, **editor
extensions** (a small DLL built against the editor's SDK) for what a file cannot say, **add-ons**
(the same, made by anyone for someone else's mod), and **bridge hooks** for a mod's own plugin to
take part in live mode.

Everything here is optional, and each step adds to the one before. The editor ships nothing for any
mod: supporting a mod in the editor is its author's to do, with these. The examples on this page
are those of a made-up mod, "Example Vehicles", whose full sample comes with the SDK (see
[The Example Vehicles sample](#the-example-vehicles-sample)).

## What the editor learns by itself

| What | How the editor learns it |
|---|---|
| The mods' objects: names, building pieces, costs, crafting stations, the tool that builds each | Connected to a game (live mode, WorldEditorBridge 1.26.0 or newer), the editor asks the game for every object it knows and keeps those that are not Valheim's own. They are kept in `mod-catalogue.json` in the editor's data folder, so a modded server's world opened later from its files, offline, shows them too. A mod's newer report of a piece replaces the older one; a mod never changes one of Valheim's own objects. |
| How they look | The game tells what it draws of each mod object (WorldEditorBridge 1.27.0 or newer); the editor finds those meshes, materials and textures in the mods' own files on the player's computer (their asset bundles, copied out of the DLLs once into `mod-bundles` in the data folder). The pieces of the mods installed on this computer need no game: the editor reads them from the same files when a world or the Workshop opens. Materials, textures and meshes that only stand in for the game's (Jötunn's `JVLmock_` names, PieceManager's `_REPLACE_` ones) are the game's. Meshes a mod builds in code while the game runs cannot be found: those objects show untextured, unless an [extension](#extensions) draws them. |
| The names of the data mods keep on objects | The game saves only a hash of each data key. The editor finds the names among the text written in the mods' DLLs (read as bytes, never run) in the plugins folders it knows, and keeps them in `mod-zdo-keys.json` until a DLL changes. A key whose name is put together while the game runs (`"Corner" + i`) cannot be found this way: name it under `data` in your `worldeditor.json` (below), else the inspector shows it as `#` and its hash. |
| Which mod an object comes from | The inspector says so (with Jötunn installed, which knows; else "From a mod"). The [Build](build.md) dock, in a world and in the Workshop, lists the mods' pieces on its **Mod pieces** tab, one mod at a time. |

See [Modded games](live-mode.md#modded-games) for the player's side.

## worldeditor.json

A few things the editor cannot guess. A mod can tell them in a `worldeditor.json` file shipped with
it, anywhere in its folder under `BepInEx/plugins` (next to its DLL is fine). This is Example
Vehicles' file:

```json
{
  "$schema": "https://raw.githubusercontent.com/Shuiei/valheim-world-editor/main/docs/worldeditor.schema.json",
  "version": 1,
  "extension": "ExampleVehicles.WorldEditor.dll",
  "gameComponents": ["Ship"],
  "data": {
    "ExampleVehicles_Vehicle": { "label": "Vehicle", "readOnly": true, "help": "The vehicle this part is built on." },
    "ExampleVehicles_Offset": { "label": "Place on the vehicle", "readOnly": true },
    "ExampleVehicles_Packed": { "label": "Linked objects", "help": "The objects this one is tied to." }
  },
  "prefabs": {
    "example_boundary": { "hidden": true },
    "example_fleet": { "hidden": true, "data": true },
    "example_canal": { "hidden": true, "data": true },
    "example_hull": { "group": "Hulls" },
    "example_sail": { "group": "Sails and cables" },
    "example_post": { "group": "Sails and cables" },
    "example_pit": { "group": "Digging" }
  }
}
```

| Key | What the editor does with it |
|---|---|
| `version` | The format's version: `1`. A file of a later version, or without one, is skipped whole. |
| `data` | By data key, as your code names it (the name whose hash the game saves; a key named here is known by its name even when your DLL does not hold it as text): `label`, how the [inspector](select.md#inspector) names the value (else its key; the editor's own names for the game's keys come first); `readOnly`, the inspector shows the value but does not let it be changed (values your mod sets itself and that would break if edited); `help`, what it is, shown when pointing at the value. |
| `prefabs` | By prefab name (a prefab named here, even with nothing to say of it, `{}`, is known by its name instead of a number everywhere in the editor): `hidden`, not offered in the [Place](place.md) list or the [Build](build.md) dock (your tools, effects, helpers; objects of it already in a world still show); `group`, the heading your piece is listed under in the Build dock's **Mod pieces** tab, after the mod's name ("*mod name* · Hulls"). Without a group, a piece is listed under its crafting station, else under "No station needed". `group` counts only for the mods' own pieces. `data`: objects of it only hold your mod's data (a register, what was dug in an area) and have nothing to see: the editor never draws, picks or lists them in an area (your extension still reads them), and a [zone reset](area.md) keeps them when it keeps the buildings, removing them with everything else otherwise. `piece`: a build piece your mod makes in code, which no bundle holds: `{ "name": "Track 2 m", "cost": { "Stone": 4 }, "station": "Stonecutter" }` (`name` required, 64 characters at most; `cost` by item prefab name, 16 items at most; `station` by its English name). The Build dock's **Mod pieces** tab lists it under your mod even without a live game (a live game's word on it wins). Pieces in your bundles need none: the editor finds them by their `Piece`, or by their snap points when you add the `Piece` in code. `front`: the side of your prefab that is its [front](build.md#which-side-is-the-front), in whole degrees from 0 to 359, clockwise seen from above: `0` its own +z, `90` its +x, `180` its -z, `270` its -x. The arrow shown while placing it and Claude's tools use it. Seats, smelters, cooking stations, fermenters and signs in your bundles need none: the editor reads it from their scripts. `model` (editor 1.156.0 on): the prefab yours is drawn as when the editor finds no model under its own name, for a piece your mod makes from another prefab or registers under another name than its bundle's: `"MyMod_Anchor": { "model": "anchor_rope" }`. It is looked up in the game's files, then in the mods' bundles, and drawn as it is there: a piece your code turns, scales or puts together from parts cannot be told this way. What a running game reported of your prefab comes first. Older editors skip it and draw the box. |
| `links` | How your objects link into one: see [Linked objects](#linked-objects). |
| `ties` | How your objects are tied to one that names them (a train's wagons): see [Tied objects](#tied-objects). |
| `extension` | Your editor extension's DLL, relative to the file's folder and inside it: see [Extensions](#extensions). |
| `gameComponents` | Class names of the game's own scripts whose fields your extension needs (`"TerrainOp"`, `"Ship"`; 32 at most): while your extension runs, the editor reads every component of them in the game's prefabs from the player's Valheim (once, then kept until the game changes) and hands them to it as `Host.Game` (see [Hooks](#hooks)). |
| `settingsFiles` | File names of your mod's BepInEx settings files your extension reads (`"author.mod.cfg"`, in `BepInEx/config`; 8 at most): as a world opens, the editor reads them from the first of the player's BepInEx folders that has each and, live, from the connected game's own through its bridge (a server's, whose synced settings its players get). Your extension reads one setting with `Host.Setting(file, section, key)` (see [Hooks](#hooks)). |
| `worldGenerators` | The world generators your extension registers (see [World generators](#world-generators)), by the id their worlds' files name, each with your mod's name for the player: `{ "author.mod": "Some Mod" }` (8 at most). The editor reads it even while your extension does not run, so that a world your mod made says why it cannot open: the add-on turned off, waiting for your mod, not running, or your mod's extension not turned on. |

### How the editor reads it

- **Where.** In every `plugins` folder the editor knows: the Valheim folder's `BepInEx`, the mod
  manager profile the editor itself was installed in, the folders added in **Settings → BepInEx
  folders**, and every r2modman and Thunderstore Mod Manager profile. Every file named
  `worldeditor.json` there counts, at any depth.
- **When.** Each time a world or the Workshop opens, and when **Settings** opens. A file changed
  while a world is open counts the next time.
- **Which mod.** A file belongs to the mod whose folder lies right under `plugins` (the
  `ExampleVehicles` of `plugins/ExampleVehicles/worldeditor.json`). Settings names extensions by it.
- **Two files, one name.** Files are read oldest first (by the time they were last changed): when
  two say something of the same data key, prefab or link `id`, the newest file wins.
- **Forgiving.** Comments and trailing commas are allowed. Texts are 1 to 200 characters; lists
  hold at most 32 names; a file is at most 1 MB. An entry not in this form is left out and the rest
  of the file still counts. A file that is not JSON, or not of a version the editor reads, is
  skipped; the editor's log says so ("mod manifest …: not a worldeditor.json this editor reads,
  skipped.").

The [schema](worldeditor.schema.json) describes the file: with the `$schema` line above, code
editors check the file and complete its keys as you type.

## Linked objects

If your mod builds objects out of others (a ship and the pieces built on it, a cart and its load),
the game saves each piece apart, and the editor sees loose pieces, piled where the game saved them.
Tell it how they link and it draws them as your mod builds them, and moves, copies and deletes each
group whole (see [Linked objects](select.md#ships-and-other-linked-objects) for what
the player sees). It works for mods that link the common way: the root (and any part others hang
on) holds an int id of its own; each part keeps, in its data, the id of what it hangs on and its
offset and turn in that one's frame.

```json
{
  "version": 1,
  "links": [
    {
      "name": "vehicle",
      "id": "ExampleVehicles_Id",
      "parents": ["ExampleVehicles_Mount", "ExampleVehicles_Vehicle"],
      "offset": "ExampleVehicles_Offset",
      "rotation": "ExampleVehicles_Turn",
      "rotationQuaternion": "ExampleVehicles_TurnQ",
      "storedAt": "root",
      "references": ["ExampleVehicles_Target", "ExampleVehicles_Drives"],
      "dropOnCopy": ["ExampleVehicles_Packed", "ExampleVehicles_Aboard"]
    }
  ]
}
```

| Key | |
|---|---|
| `id` | Int data key of an object's own id, which its parts name. Required. |
| `parents` | Int data keys naming what a part hangs on, the first one set winning (a piece on a swivel names the swivel before the vehicle). At least one. Required. |
| `offset` | Vec3 data key of a part's place in the frame of what it hangs on, in metres. Required. |
| `rotation` | Vec3 data key of its turn in that frame, as Unity Euler angles in degrees. |
| `rotationQuaternion` | Quaternion data key of that turn, used when `rotation` is not stored. With neither, a part is not turned in its parent's frame. |
| `storedAt` | Where the game saves a part: `root` (at its group's root; your mod builds it from its offset when the group loads; the default) or `own` (where it stands). The editor saves moved parts the same way. |
| `references` | Other int data keys naming an object's id (a sail's mast, a switch's target): in a pasted copy they follow the copy's new ids, and are taken away when what they name was not copied. |
| `dropOnCopy` | Data keys a pasted copy leaves out: ids packed in a way the editor cannot rewrite (a byte array), ties that must not carry over (what was aboard). |
| `placements` | By parent key (one of `parents`), how a part hanging on it is placed when not as the rule says: its own `offset`, `rotation` and `rotationQuaternion` keys and `storedAt` (each one not given: the rule's), as a sail keeps its place on its mast apart from its place on the ship; or `"carried": true` (and none of those), a part the group carries where the game saved it (a cart aboard): it keeps no offset, is drawn where it is saved relative to what carries it, and is moved, turned, copied and deleted with the group and saved where it stands. |
| `name` | What one group is called in the editor's messages ("a whole vehicle"). Default: `group`. |

### How the editor uses the links

- **Drawing.** A part is drawn at its offset in its parent's frame, the parent where its own parent
  puts it, and so on up to the root, which stands where it is saved: a ship's pieces turn and lean
  with the hull. A carried part stays where it is saved relative to what carries it. An extension can
  turn the frame a parent's parts hang in, or place a part itself (`AddLinkPlacer`, see
  [Hooks](#hooks)). A part whose parent (or any parent up its chain) is not in the world, or whose
  chain loops or is more than 16 deep (damaged data), stays where it is saved.
- **Which rule.** An object takes the first rule whose `id` or `parents` keys it holds. Prefab
  names do not matter: only the data. A newer file's rule with the same `id` replaces an older
  one's, in its place in the order.
- **Moving and deleting.** Selecting any part and moving, turning or deleting takes the whole
  group. A moved group keeps its height and does not snap; its parts are saved as `storedAt` says.
- **Copying.** A copy takes the whole group. Each paste (and each of its repeats) gets new ids that
  no object in the world holds, even deleted ones, so the game never takes two copies for one; every
  parent and `references` value follows. A part copied without its parent is pasted as an ordinary
  object (its links taken away), where it was pasted. A mirrored paste mirrors the parts' offsets and
  turns too. Values in `dropOnCopy` go, unless an extension's copy rewriter handles them.
- Data keys are named as your code names them, as in `data`.

## Tied objects

Some mods tie objects together without keeping where each stands from the other: a train names the wagons it pulls,
a deck names nothing but what is built on it names the deck. The game saves each object where it stands, and your
mod puts them together again while it runs. Tell the editor how they are tied and it keeps them one group:

```json
{
  "version": 1,
  "ties": [
    { "name": "train", "root": "ExampleVehicles_Wagons", "member": "ExampleVehicles_Self", "idBytes": 12 },
    { "name": "deck", "root": "ExampleVehicles_DeckId", "member": "ExampleVehicles_OnDeck" }
  ]
}
```

| Key | |
|---|---|
| `root` | Data key of the ids a root names: an int, a long, or a byte array holding several ids one after the other. Required. |
| `member` | Data key of a member's own id, of the same kind (an int, a long, or a byte array). Required. |
| `idBytes` | For a byte array, how many bytes one id is (1 to 64; 12 for the game's object ids). Without it, the whole value is one id. |
| `name` | What one group is called in the editor's messages. Default: `group`. |

A member is in a root's group when its own id is one the root names. The ids are compared as the bytes they are,
whatever they mean to your mod: the editor never looks them up in the game. Groups that share an object are one
group: a train whose flatbed is a deck's root takes what is built on the deck along.

- **Selecting, moving and deleting.** Selecting any object of a group and moving or turning takes the whole group,
  as one block: each member keeps where it stands from the others, and is saved where it stands. Deleting the root
  takes its members; deleting a member takes only it.
- **Copying.** A copy takes the whole group. Each paste (and each of its repeats) gets new ids of the same kind and
  size, random, in the root and in the members it names, so a copy never takes the original's members: a list keeps
  the ids of the members copied, a single id is always new, and a member whose root was not copied loses its id.
- **Live and saved.** The new ids are your mod's to resolve: it finds a pasted root's members by the ids they hold, as
  it does after the game loads a world (the game gives every object a new object id at each load).
- **Several roots for one member key.** Ties may share a `member` key, when a root names its members under more than one
  key (the wagons a train pulls and those it pushes): a member any of them names is in the group and keeps its tie in a
  copy. A whole number under `root` that is not as long as `idBytes` says is not an id: the editor leaves it as it is.
- A rule with the same `root` and `member` keys in a newer file replaces an older one's, in its place in the order.

## Extensions

What a file cannot say, code can. A mod can ship an **editor extension**: a small DLL, built
against the editor's SDK, that the editor loads to read and draw the mod's objects. It does not run
in the game, and it never sees the game's or Unity's code: only the objects' data, as the editor has
it. It can:

- show a byte-array value in words in the inspector;
- rewrite ids your mod packs in its own form in pasted copies;
- set what your mod works out from where an object stands whenever the editor places, pastes, moves or turns it (the
  track under a vehicle, a turn your mod keeps);
- draw what your mod builds in code while the game runs (a sail from its corners, a cable from post
  to post);
- place the parts of your linked objects where your mod builds them when their data alone does not
  say it (the parts on a swivel your mod has turned);
- leave the ground undrawn where your mod digs (the mouth of a tunnel, a pit);
- draw what your mod makes of an area as a whole (a canal, rock dug out of a hill) with the game's ground look, in place
  of the editor's ground;
- read the game's own scripts' settings (its `gameComponents`), as the player's Valheim has them;
- read your mod's own settings (its `settingsFiles`), as the world's game has them;
- add a tool of your own to the 3D editor's rail, with its settings card, its preview and its edits
  in the history (digging a canal where the player clicks);
- for a world generation mod, read and draw the worlds it makes, and make new ones with it;
- in live mode, ask your mod's own plugin in the game for what only the game knows (see
  [Live mode](#live-mode)).

### Making one

1. **Get the SDK** from a [release](https://github.com/Shuiei/valheim-world-editor/releases):
   `ValheimWorldEditor.Sdk-<version>.zip` holds `ValheimWorldEditor.Sdk.dll` (netstandard2.0, what an
   extension builds against; its net10.0 build in `net10.0/` also holds the world-rules model, for an extension on
   the editor's .NET that makes world rules) and `WorldEditorBridge.Api.dll` (what a mod's plugin builds against for
   [live mode](#live-mode)), each with its documentation file for code editors, this page as
   `README.md`, and the whole Example Vehicles sample in `sdk/samples/` (it builds as it is).
2. **Build a netstandard2.0 class library** (net10.0, against `net10.0/ValheimWorldEditor.Sdk.dll`, for one that makes
   world rules) referencing `ValheimWorldEditor.Sdk.dll` without copying
   it to your output (`Private="false"`): the editor gives its own. Use nothing else but the
   framework (the sample's project also references the `System.Numerics.Vectors` package, for
   `Vector3` and `Quaternion`). An extension is **one DLL**: the editor loads no other file from your
   folder, so a helper library next to it is never found.
3. **Mark the assembly** and give it an entry: a public class with a constructor without
   parameters, implementing `IWorldEditorExtension`. The editor makes it once and calls `Register`
   once, before any hook is used. This is the sample's:

   ```csharp
   [assembly: WorldEditorExtension(typeof(ExampleVehicles.WorldEditor.Extension))]

   public sealed class Extension : IWorldEditorExtension
   {
       public void Register(IExtensionRegistry registry)
       {
           var packed = new PackedIds();
           registry.AddDecoder(Keys.Packed, packed);           // inspector
           registry.AddCopyRewriter(packed, Keys.Packed);      // paste
           registry.AddShapes(new Sails(), Keys.Sail);         // 3D view
           registry.AddShapes(new Cables(), Keys.Post);
           registry.AddGroundCuts(new Pits(), Keys.Pit);       // the ground
           registry.AddScene(new Canals());                    // the area as a whole
           registry.AddTool(new CanalTool());                  // a tool on the rail
           registry.AddAreaCopier("canals", new CanalCopies()); // copy and paste
           registry.AddLiveListener(new LiveLink(registry));   // live mode
           registry.Log($"ready (editor {registry.EditorVersion}, API {registry.ApiVersion})");
       }
   }
   ```

4. **Ship it** with your mod, inside its folder, and name it in your `worldeditor.json`:
   `"extension": "ExampleVehicles.WorldEditor.dll"`. A path that leaves the file's folder, or a file
   that does not end in `.dll`, is not offered.

### Turning it on: Settings → Mod extensions

An extension is code that runs in the editor with the player's rights, so **the player decides**.
The editor finds the extensions offered by the mods in its plugins folders and lists them in
**Settings**, under **Mod extensions**: a switch per extension, named after the mod's folder and the
file ("ExampleVehicles · ExampleVehicles.WorldEditor.dll"). Pointing at it shows the file's path and
its SHA-256. Under each switch the editor says what became of it: "Running.", "Not running: …" with
the reason, or "Off: the file cannot be read.". When no mod offers one: "No mod in the folders above
offers one."

- **Off by default.** An extension runs only once the player turns it on and presses **Save**; it
  runs from then on, and those turned off stop.
- **That file only.** The editor remembers the file's SHA-256. A changed DLL (a mod update) is other
  code: it is off until the player turns it on again. The bytes checked are the bytes loaded.
- **Why it is not running.** "it is not marked as an extension ([assembly: WorldEditorExtension])",
  "it needs a newer editor (API …; this one has …)", "its entry … is not an IWorldEditorExtension",
  or the exception `Register` threw.

### Hooks

| Hook | What the editor does with it |
|---|---|
| `AddDecoder(key, IDataDecoder)` | The inspector shows a byte-array value in your words, under the value (instead of only its size). `Describe` returns a few short lines, or `null` when the bytes are not in a form it reads. When two extensions read one key, the first that gives text wins. |
| `AddCopyRewriter(ICopyRewriter, keys)` | Each object of a pasted copy holding one of the keys is handed to you (`ICopy`), after the editor's own linking (`links`), with the copy's new ids for the originals' (`IIdMap.TryGetNew`; false when the object holding the old id was not copied). Change its values in place (`SetInt`, `SetQuaternion`, `SetBytes`…; `null` takes a value away). The keys are yours: `dropOnCopy` no longer takes them out. |
| `AddAreaCopier(id, IAreaCopier)` | What your mod holds of a place that no copied object carries (a record of rock dug out, in data holders the editor never copies) goes with the editor's copies. When the player copies (the Region tool's selection, or the Select tool's objects), `Copy(area, region)` gets the area and what is copied (`CopyRegion`: its `Outline` and `Contains(x, z)`, world metres, and its `Middle`) and returns bytes of your own (or `null`): keep places as offsets from the middle, since the copy may be pasted anywhere, turned and mirrored, in another world too. The bytes go with the copy and into blueprint files, under your mod's name and the `id` (letters, digits, dots, dashes and underscores). When it is pasted, `Paste(area, bytes, copies)` is called once with every copy the paste lands (`CopyPlacement`: its `Middle`, `Turn` and `Mirror`; `Place(offset)` turns an offset from the old middle into the world point where it lands, `Yaw(yaw)` a turn), and the area as the paste leaves its ground; the `ToolEdit` you return is part of the paste's undo step. Bytes whose copier is not running (your extension not installed) are left out of the paste. |
| `AddPlacer(IObjectPlacer, prefabs)` | Objects of the prefabs the editor puts at a place of its own (placed, pasted, moved or turned, by any tool, a script or Claude) are handed to you once a step, all together (`ICopy`, each in its new place, its values as they will be made, a pasted copy's after the copy rewriters), with the area as it stands before the step without the objects it moves: set what your mod works out from where an object stands (a turn it keeps apart from the object's, the track a vehicle stands on, the stop a sign names), as your mod would when a player builds it. What you set is saved with the step and applied live with it. `SetTurn` turns the object as it will be made, for a mod that keeps its objects unturned and their shape in their values (turn the values, then the object back; editor 1.119.0 on). Objects changed where they stand (the inspector, a tool's edit) are no placement. |
| `AddCreationRules(ICreationRules)` | What your mod does to objects as the game creates them. The objects a step of the editor adds (placed, pasted or regrown, by any tool, a script or Claude) are saved as they are and never created by the game, so the editor hands them to you as it makes them. Objects moved or changed where they stand are not made. `Covers(prefab)` says which prefabs you look at; it is asked once a prefab a batch, so keep it quick. `Created(made)` gets each batch (`ICreation`): set values on `Objects`, `Remove` one, or `Add` one beside it (set its values on the copy returned, `SetTurn` to turn it). The objects you add are not handed back to you. `Seed` is the world's: mix in an object's place so that a draw comes out the same when the step is made again. `Biome` and `GroundHeight` answer for any point. What you do is saved with the step and applied live with it. Runs before the placers, so an object you add is placed too. Editor 1.127.0 on. |
| `AddShapes(IShapeProvider, prefabs)` | Objects of the prefabs are drawn with your shapes too: `Shape`s, triangles in the object's frame (metres; x right, y up, z forward; the object's place, turn and size applied) or in the world's (`WorldSpace = true`), one colour each (red, green, blue, alpha from 0 to 1; alpha below 1: see-through), or one of the game's materials (see [Shapes that look like the game's](#shapes-that-look-like-the-games)), wound clockwise seen from the front as in Unity, or seen from both sides (`BothSides = true`, for a sail or a cloth). They are drawn with the object's kind (hidden when the View panel hides it). An object is clicked, box-selected and outlined by what is drawn of it: its model, and your shapes for that very object. A shape in the world's frame (a rope to another object) selects the object you gave it for. An object the editor has no model of has a stand-in box only where you give no shape in its own frame. (Before editor 1.156.0, it was clicked and outlined by one box for all objects of its kind: that of the shapes you give for one of its prefab with no data.) A shape with a triangle naming a corner it lacks, or a corner that is not a number, is not drawn. Before editor 1.151.0, shapes seen from one side showed their inside; see [Which side shows](#which-side-shows). |
| `AddLinkPlacer(ILinkPlacer, prefabs)` | Linked parts (your manifest's `links`) placed where your mod builds them when their data alone does not say it. `FrameOf(obj)`, for an object of the prefabs that has parts: the frame they hang in, in its own frame (`LinkFrame`: an offset and a turn; a swivel's platform as your mod turned or moved it), or `null` for its own frame. `PlaceOf(part, parent)`, for a part of the prefabs: where it stands in the frame of what it hangs on, in place of its offset and turn (the part at the place and turn the game saved it, its parent as drawn; the parent's frame is not applied then), or `null` for its links' place. Moving, copying and deleting still follow the links. |
| `AddGroundCuts(IGroundCutter, prefabs)` | The ground is not drawn inside the outlines (`GroundCut`) you give for objects of the prefabs: points on the ground (x, z) in the object's frame, or in the world's (`WorldSpace = true`); at least three, in any direction round (a self-crossing outline cuts by the even-odd rule). A click there goes through the hole. The editor's ground is a height map with a point every metre: the cut leaves out the ground between the points inside the outline, so its edge follows that 1 m grid, and what shows through is what you draw below (shapes) and the underside of the ground. |
| `AddScene(ISceneProvider)` | What your mod makes of an area as a whole, drawn in it: `Build(area)` is called on a worker each time an area opens and again whenever its objects, its ground or the game change (or you call `Host.Redraw()`), and returns a `SceneLayer` (or `null`). Its `Meshes` (`SceneMesh`: corners and their normals in the world's frame, metres, triangles wound clockwise seen from the front as in Unity) are drawn with the game's ground look when they have `BiomeColors` (each corner's terrain colour, as `area.BiomeColor` gives it) and painted from their `Mask` (a small texture of the terrain's paint mask, `MaskTexture`) at `MaskUvs`; without biome colours, in `Color`. Clicks land on them (unless `Pickable = false`). Its `Holes` (`GroundHole`: rectangles in whole metres) leave the editor's ground undrawn, cell by cell, exactly to their edges: draw what replaces it. The `area` (`IAreaView`) gives its bounds, its objects of a prefab as they are with the changes not saved yet (`ObjectsOf`, your data holders included), the ground's height as the game shows it (`GroundHeight`, between the points a metre apart along the game's own triangles), the biome, whether a point is in the Deep North or the Ashlands, and the terrain's colour and paint at a whole metre (`BiomeColor`, `GroundMask`). Work everything out from the area each time; keep nothing between calls. |
| `AddTool(IEditorTool)` | A tool of your own on the 3D editor's rail, under **Mods**, with its `Info` (`ToolInfo`: an id, unique in your extension; its name on the rail; a line of help in its tooltip; `Icon`, an SVG path drawn 16 × 16, else your name's first letter). Chosen, it shows a card of its `Controls`: `SliderControl` (min, max, value, `Step`, `Unit`), `ChoiceControl` (a list), `ToggleControl`, `ButtonControl` and `TextControl` (a line you change with `SetText`); the player's values are remembered from one run to the next. The editor calls `OnChosen` and `OnLeft` as it is chosen and left, `OnControl(id)` as a value changes or a button is pressed, `OnPointer` with each move, press, drag and release over the 3D view (`PointerInput`: the ray, the keys held, and what it points at: the ground, your scene layer, or a thing, with the point and the ground's normal there), and `OnKey` with each key pressed (the key's name, as "Enter", "Escape", "Back" or "A"; return true when you used it, false leaves it to the editor, so Ctrl+Z still undoes). The `IToolContext` handed to each call gives the area (`Area`, as for scene layers), your controls' values (`Number`, `Choice`, `IsOn`), shapes drawn over the area until you change them (`Preview`, in the world's frame: a shape with only a colour flat, over everything; one with a material, a picture or normals lit, and hidden by what stands in front of it), a line on the status bar (`Status`) and `Commit(label, ToolEdit)`: objects added (a prefab, a place, a turn and its data set through an `ICopy`, which `SetTurn` may turn), changed (a copy of an object the area gave you, with your changes) and removed, in one step of the area's history, undone and saved like any other edit. An edit can also start and stop the game's persistent events (`StartEvent(source, position, radius, duration)`, `StopEvent(id)`): long lasting events over a part of the world, as the Jotun invasion, which the world's save lists while they are active. The area lists the active ones when it is an `IWorldEvents` (`ctx.Area is IWorldEvents events`: `Active`, each with its `Id`, its `Source` (its place in the game's list of events, or in a mod's file that sets them), its `Position`, `Radius` and `Duration`, those started and not saved yet included; `CanEdit` is false in live mode and in the Workshop, where event edits are left out and the status bar says so). The game makes an event's objects only when it starts the event itself: add them in the same edit. Your data holders are kept with the history as other objects are, though they are never drawn; an object you did not get from the area is left alone. |
| `AddLiveListener(ILiveListener)` | Told when the editor connects to a game (`OnConnected`, with the game) and when that ends (`OnDisconnected`: the world was closed, or another opened). See [Live mode](#live-mode). |
| `AddWorldGenerator(IWorldGenerator)` | Your world generation mod's worlds (see [World generators](#world-generators)). |
| `AddWorldRules(IWorldRulesProvider)` | The rules worlds are generated with, from your world generation mod's settings and data files (see [World rules](#world-rules)). |
| `Host` | The editor, outside the hooks: `Host.Live`, the game connected (null when there is none: a saved world, the Workshop); `Host.Game`, the game's components your manifest's `gameComponents` asks for (`Components("Ship")`: each with its prefab, the object it is on and its fields by name, as the game saves them; ready once a world or the Workshop is open, so ask from your hooks, not from `Register`); `Host.Setting(file, section, key)`, a setting from a file your manifest's `settingsFiles` names, as the text the file holds (null when the file or the setting is not there: use your mod's default; ready, like `Host.Game`, once a world or the Workshop is open); `Host.BepInExFolders`, the player's BepInEx folders the editor knows, in the order it looks at them (each with its `Path` and where it is, for the player); `Host.DataFolder`, the editor's data folder (keep your own files in a folder of yours there); `Host.World` (net10.0 extensions), the game's own world rules and objects (see [World rules](#world-rules)); and `Host.Redraw()`, for your shapes and cuts to be made again at the next frame (after the game told you something new). |
| `Log(message)` | Writes a line, named after your mod ("extension ExampleVehicles: …"), to the editor's log, `ValheimWorldEditor.log` in its data folder (**Open log** on the start page; started over at each run). |

Shape and cut hooks get the world around the object too (`IWorldView`): `TryFind(idKey, id, out
obj)` finds another object by an id it holds, for a rope or a cable reaching it. Only ids under a
key that a `links` rule names as its `id` are found (the editor indexes those). In the 3D editor that
world is also an `IGroundView` (`world is IGroundView ground`): `TryGroundHeight(x, z, out height)`
gives the ground's height there as the editor draws it, for a shape reaching down to it (a rope
ladder), false outside the area.

Objects come as `IObjectView`: the prefab's name ("" when the editor does not know it), the place,
turn (Unity Euler angles in degrees, and `Orientation`, a quaternion) and size as drawn (for a linked
part, where your mod builds it, not where the game saves it), and every value of its data by key:
`TryGetInt`, `TryGetLong`, `TryGetFloat`, `TryGetVector3`, `TryGetQuaternion`, `TryGetString`,
`TryGetBytes`. Keys and prefabs are named as your code names them; the editor hashes them as the
game does.

### Shapes that look like the game's

A `Shape` has one flat colour. From editor 1.151.0 on it can also be drawn as the game's own pieces are, with their
texture and smooth shading. All of it is optional; a shape without it looks as before.

| Member | What it does |
|---|---|
| `Material` | The name in Unity of a material of the game's: `woodwall` (the wood of walls and beams), `stone_mat` (the stone wall's), `Ironbeam_mat` (the iron beam's), `sail_white`. The editor reads it from the player's own Valheim, with its texture, its colour, and what it cuts out or lets through. A material in the mods' asset bundles is found too when the game has none of that name. When several have the name, the editor always takes the same one: the first with a texture, in the order of the bundles' names. |
| `Uvs` | Each corner's place on the texture, as Unity has it: `0, 0` is the bottom left, `1, 1` the top right, and the texture repeats beyond. The material's own scale and offset come on top, as in the game. As many as the corners. |
| `Normals` | The way the surface faces at each corner, for smooth shading. As many as the corners. Without them, each triangle is flat. |
| `Color` | Now a **tint**: it multiplies the material, so a red plank still shows its grain. White leaves the material as the game has it. A number above 1 brightens. Alpha below 1 makes it see-through. |
| `PlainColor` | The colour to draw when the material cannot be read: no Valheim on the computer, a name the game no longer has, or **Game look** switched off. Without it, `Color` is drawn. Give one whenever `Color` is a tint: without its texture, a white tint is a white object. |
| `Texture` | From editor 1.156.0 on. The name in Unity of a texture of the game's, or in the mods' asset bundles when the game has none of that name: drawn in place of the material's own texture, or without any material. Pixels less than half opaque are then cut out, for an emblem or a grille. For a texture your mod keeps in its bundle and puts on a material while the game runs. |
| `Picture` | A picture of your mod's own (`ShapePicture`, the bytes of a PNG, JPEG or WebP file, 16 MB at most), in place of the material's texture and of `Texture`, or without any material. Pixels less than half opaque are cut out. Make it once and give the same one to every shape. |

```csharp
yield return new Shape(corners, triangles, new Vector4(0.95f, 0.4f, 0.32f, 1)) // painted red
{
    Normals = normals,
    Uvs = uvs,
    Material = "woodwall",
    PlainColor = new Vector4(0.6f, 0.25f, 0.2f, 1),
};
```

Materials are read in the background. The shape is drawn in its plain colour until its material is there, a few
seconds the first time after a game update. A material or texture that is not found is noted once in the editor's log. A shape
with a number that is not one, or with more or fewer normals or texture places than corners, is not drawn. The editor
draws no shadows cast by objects, the game's pieces included. Shapes with the same material are drawn together, so use
few materials and as many shapes as you like.

**Older editors.** The new members do not exist before 1.151.0, nor `Texture` before 1.156.0. Setting one there throws, and the editor turns your
extension off. If your extension must also run in older editors, look at `registry.EditorVersion` first, and set the
members in a method of their own marked `[MethodImpl(MethodImplOptions.NoInlining)]`, since .NET looks for them as soon as it
compiles the method that names them (`Texture` in another one than the rest, for the editors that have only those). Keep `ShapePicture` out of your fields too. The shapes are then drawn in their
colour, as before. The sample's `GameMaterials.cs` does this. An extension built against an older SDK runs
unchanged.

### Which side shows

A shape shows from the side where its triangles turn clockwise, as in Unity. Before editor 1.151.0 it was the other
side: a closed box showed its inside. If your extension turned its triangles the other way to make up for that, turn
them back. Shapes with `BothSides` look the same in both.

![A mod's locomotive drawn by an add-on, before editor 1.151.0 with its inner faces showing, and since with its outside](images/addon-shapes-side.webp)

### World generators

A world generation mod replaces the game's ground, and marks the worlds it makes: their world file starts with -1
where the game's file version goes, then the generator's id (a string), then whatever the mod keeps (Riverheim before
1.3: the game's file version, then its preset). The editor refuses such a world unless a running extension registers a
generator with that id, as the game without the mod refuses it: listed, greyed out, with why (name the ids in your
manifest's `worldGenerators` for the editor to say what is missing).

A mod that plugs into [Worldhalla](https://thunderstore.io/c/valheim/p/Gurebu/Worldhalla/) (Riverheim since 1.3) has its
worlds marked by Worldhalla instead, with the generator's id and settings in Worldhalla's own header. Register a
generator for them with the id `worldhalla:` followed by your generator's id in Worldhalla (Riverheim's:
`worldhalla:dev.gurebu.riverheim`): its `ReadHeader` is given the game's file version, then your settings as Worldhalla
keeps them, and must read them whole. A world whose Worldhalla header is of a newer Worldhalla than 1.0 (its format, or
settings of Worldhalla's own) is refused with why. Your `IWorldGenerator` gives:

- `Id`, `PluginId` (the mod's BepInEx GUID: in live mode you are told the version the game runs) and `Name`;
- `ReadHeader(file, out fileVersion)` and `WriteHeader(file, fileVersion, settings)`: what follows the id, read and
  written in the game's forms (`IWorldFileReader`, `IWorldFileWriter`), your settings kept as a `GeneratorSettings` (a
  description for the player, and a value of your own). Throw `InvalidDataException` with why for the player for a
  header you cannot read;
- `Problem(settings)`: why such a world cannot be drawn, quickly (asked for every world the start page lists), or null;
- `Open(settings, gamePluginVersion)`: ready to lay worlds out, as a world opens (`IWorldLayout`: your `Version`,
  whether laying out is `Slow`, and `LayOut(seed)`); throw `InvalidOperationException` with why when you cannot;
- `LayOut(seed)` gives an `IGroundLayout`: the biome (the game's value), the height with its mask and the forest
  factor at a point, in place of the bodies of the game's GetBiome, GetBiomeHeight, GetAshlandsHeight and
  GetForestFactor (asked from many threads). Expand World's stretch still comes before your answers, its depth and
  forest multipliers after, as the mods' patches meet in the game; the editor lays out no water of the game's. When the game asks Worldhalla for your ground, give an
  `IWorldhallaGround` (`ThroughWorldhalla` true): Expand World Size and Data treat such a ground their own way, and the
  editor follows them;
- `NewWorldSettings()`: the settings a new world gets (the New world page offers your generator, chosen first), or
  null;
- `Notes(settings, expandWorld)`: what Expand World's settings (`ExpandWorldSettings`) do otherwise to your worlds, for
  the log.

Anything else your generator throws is a fault: its extension is turned off, and the player is told the add-on failed.

### World rules

A world generation mod that changes the game's own generation through settings and data files (a larger world, its
own biomes, locations and vegetation, as Expand World does) does not lay the world out itself: the editor's generator
follows the rules it is given. Build your extension for net10.0 (the SDK's `net10.0` build holds the rules model,
`WorldRules` and the types it holds, in the `ValheimGen` namespace) and register an `IWorldRulesProvider`:

- `ForWorld(world)`: the rules a world opens with. The `WorldRulesRequest` gives its `Name`, the
  `StartingGlobalKeys` its world file keeps (a mod's settings stored there), the `LoadedGlobalKeys` its save holds,
  the `GridWidth` its chunk files lie on, and the game it runs in when it is live (`Live`, else null): read the
  mod's files from the game then, through `Live.Plugins()`, `Live.ConfigFile(path)` and `Live.ConfigFolder(path)`
  (under its BepInEx/config; null from a WorldEditorBridge older than 1.54.0), else from `Host.BepInExFolders`;
- `ForNewWorld()`: the rules a new world is made and looked at with (the New world page).

Return null (or `WorldRules.Vanilla`) when your mod does not change the world (not installed, or at its defaults): the
next provider is asked, and with none the world is the game's own. Location, vegetation and room rules are made
against the game's own (`Host.World`: its `Locations` once `ReadLocations()` has read them, its `Vegetation`,
`HasPrefab(name)` and `IsGameRoom(name)`). `WorldRulesText.Describe(rules)` says what rules change in a few words, for
your log lines. A provider that throws is a fault: its extension is turned off, and the next is asked.

### Rules

- **Be quick, keep no state.** Hooks are called from several threads at once and often (every
  redraw of the shapes and cuts, every pasted object): keep no state between calls (or lock it),
  and return fast.
- **Never throw.** A hook that throws turns the extension off until the editor starts again
  (Settings says why, and the log); the editor goes on without it. In code that goes on after a
  hook returns (an `async` call to the game), catch everything yourself, as the sample's `LiveLink`
  does.
- **Versions.** `SdkInfo.ApiVersion` is the API's version (now 1), and the attribute records the one
  you built against. An editor runs extensions built against its version or an earlier one. New
  hooks come as additions; the version changes only when the API breaks.

## Add-ons

An extension ships with its mod. When a mod's author has not made one (or the mod is no longer
kept up), anyone can: an **add-on** is a `worldeditor.json` and an extension for **someone else's
mod**, released on its own, that the player installs next to the editor. The mod itself stays as it
is, in `BepInEx/plugins`; the add-on only teaches the editor about it.

```
ValheimWorldEditor/                the editor's folder (on macOS: the folder holding ValheimWorldEditor.app)
  ValheimWorldEditor(.exe)
  addons/
    Tunnels/                       one folder per add-on, named as you like
      worldeditor.json
      Tunnels.WorldEditor.dll
```

- **Its file** is a `worldeditor.json` as above (data labels, prefabs, links, `extension`,
  `gameComponents`), with one more key: `"serves": "TheirMod.dll"`, the file name of the mod's DLL.
  The add-on is used while a DLL of that name is in one of the plugins folders the editor knows
  (Settings, BepInEx folders), anywhere under `plugins`, and left alone otherwise. Without `serves`
  it is always used (a tool of your own, for no mod in particular). A `serves` that is not a plain
  file name ending in `.dll`, or a file of a version this editor does not read, leaves the add-on
  out (the log says why).
- **Its extension** is made as any other (see [Making one](#making-one)): one DLL, inside the
  add-on's folder, every hook and rule the same.
- **On as installed.** Installing an add-on is the player's choice, so it runs without being turned
  on in Settings. Settings lists the add-ons under **Add-ons**, each with a switch that turns it off
  without removing it (nothing of it is used then), and with what became of each: "Waiting for its
  mod: TheirMod.dll is not in the plugins folders above.", "Running.", "Not running: …", that it only
  brings notes, or that it is off.
- **The mod's own word wins.** The add-ons' files are read before the mods' own: should the mod
  ship a `worldeditor.json` of its own one day, what it says replaces what the add-on said (an
  extension of its own then needs the player's switch, as always).
- **Release it as a `.zip` holding its folder**, for players to unpack into `addons`. The editor's
  packages come with that folder, empty but for a `README.txt`.
- **The editor's own repository keeps a few add-ons** (`addons/`, each released as its own zip beside
  the editor's packages: see [development.md](development.md#add-ons-in-this-repository)); yours can
  live anywhere.

## Live mode

Connected to a running game (live mode), the editor applies its changes through the
WorldEditorBridge plugin, which destroys, makes and moves objects in the game. A mod that builds
things out of its objects while the game runs (a vehicle from its parts, a tunnel from what was dug)
only sees the editor's changes at the next load, unless its own plugin takes part. The bridge offers
mods' plugins two things, through `WorldEditorBridge.Api.dll`: it is shipped with the bridge, in its
`plugins` folder, and in the SDK's zip, and holds no game or Unity type, so a game update cannot
break it.

### Your plugin's side

Register from your plugin's `Awake`, with a soft dependency on the bridge, and keep the code that
touches the API in a class of its own: your plugin then loads without the bridge too. From the
sample's `sdk/samples/ExampleVehicles.Bridge`:

```csharp
[BepInPlugin(PluginId, "ExampleVehicles", "1.0.0")]
[BepInDependency(BridgeApi.BridgeGuid, BepInDependency.DependencyFlags.SoftDependency)]
public sealed class ExampleVehiclesBridgePlugin : BaseUnityPlugin
{
    public const string PluginId = "ExampleVehicles";

    private void Awake()
    {
        if (Chainloader.PluginInfos.ContainsKey(BridgeApi.BridgeGuid))
        {
            BridgeLink.Register(Logger);   // a class of its own: this plugin loads without the bridge
        }
    }

    private void OnDestroy()
    {
        if (Chainloader.PluginInfos.ContainsKey(BridgeApi.BridgeGuid))
        {
            BridgeLink.Unregister();       // BridgeApi.Remove(PluginId)
        }
    }
}

internal static class BridgeLink
{
    public static void Register(BepInEx.Logging.ManualLogSource log)
    {
        BridgeApi.AddRoutes(ExampleVehiclesBridgePlugin.PluginId, new Routes());          // answers the editor's calls
        BridgeApi.AddListener(ExampleVehiclesBridgePlugin.PluginId, new Listener(log));   // told what the editor applied
    }

    public static void Unregister() => BridgeApi.Remove(ExampleVehiclesBridgePlugin.PluginId);
    // Routes and Listener: see the sample.
}
```

| Hook | What the bridge does with it |
|---|---|
| `AddListener(modId, IBridgeListener)` | `OnApplied(AppliedChanges)` is called on the game's main thread right after each of the editor's applies, with what it changed: `Created` and `Destroyed`, the objects made and destroyed (each its ZDOID's `User` and `Id`, its prefab's hash and its position); `Moved`, the objects moved under their own ZDOID (bridge 1.40.0 or newer: `From` where each stood, `To` where it stands now; an object whose old and new places a player has both loaded is made again instead, and is in `Created` and `Destroyed`; from 1.97.0, an object whose data the editor changed is here too, its new data already on it); `TerrainZones`, the zones whose ground was rewritten; `ResetZones`, the zones emptied to be generated again. Put your things together again here. An exception is logged in the game's log and changes nothing of what the editor did. |
| `AddRoutes(modId, IBridgeRoutes)` | `Handle(name, body)` answers `POST /mods/<modId>/<name>` on the game's main thread, in whatever bytes you and your editor extension agree on; `null` answers 404 ("the mod has no route of that name"), an exception 500 with its message. The bridge waits at most 30 seconds for the main thread: be quick, or answer "started" and let the extension ask again. A call's body is at most 16 MB. |
| `Remove(modId)` | Takes your routes and listener away (a plugin shutting down). |

Objects the bridge makes, moves or changes are handed to the game's mods as the game hands them an
object that comes from another game: their data goes through `ZDO.Deserialize` again (the same
values). A mod that learns of objects by patching it (ValheimRAFT's ZdoWatcher, which finds ships and
what ropes are tied to by their ids) knows a pasted object at once, with no listener of its own.

Registering again under the same id replaces what was registered before. The mod id is yours (your
plugin's id is a good one): 1 to 100 letters, digits, dots, dashes and underscores; another id
throws. `BridgeApi.Version` is the API's version (now 1); a bridge runs plugins built against its
version or an earlier one, and additions keep it. `GET /mods` on the bridge lists the API version
and the ids registered.

### Your extension's side

Your extension gets the game through `ILiveGame`: from `registry.Host.Live` at any time (null when
the editor is not connected), or in your live listener's `OnConnected`.

- `Mods`: the ids registered with the bridge, as the bridge reported them when the world was opened
  (a plugin that registers later is seen at the next connection).
- `CallAsync(modId, name, body)`: calls your route and gives back its answer's bytes. It throws when
  the mod or the route is not registered, when the route failed (with the game's message), or when
  the game cannot be reached.
- `Plugins()`, `ConfigFile(path)` and `ConfigFolder(path)`: the BepInEx plugins the game loaded, and a file or a
  folder's entries under its BepInEx/config, read only (null from a bridge older than 1.54.0, and for a path that is
  not there). They throw `InvalidOperationException` when the bridge refuses the path (out of the folder, over 4 MB).

Ask the game for what only it knows (what your mod built in code), keep it, and call
`registry.Host.Redraw()` for your shapes and cuts to be made again. The sample's `LiveLink` calls the
plugin's `ping` route when the editor connects and logs the answer; its plugin also answers
`players` (how many players are in the game).

When a world opens live, the editor's log names the mods registered ("bridge mods: …").

## The Example Vehicles sample

The SDK's zip (and the editor's repository) holds the source of a made-up mod's two halves, to copy
from. Example Vehicles builds vehicles out of a hull and the parts built on it.

| File | What it shows |
|---|---|
| `sdk/samples/ExampleVehicles.WorldEditor/worldeditor.json` | The mod's file: labels, a hidden helper, groups, the `vehicle` link rule, the extension. |
| `sdk/samples/ExampleVehicles.WorldEditor/Extension.cs` | The entry, registering one hook of each kind. |
| `sdk/samples/ExampleVehicles.WorldEditor/Keys.cs` | The mod's data keys and prefabs, as its code names them. |
| `sdk/samples/ExampleVehicles.WorldEditor/PackedIds.cs` | A decoder and copy rewriter for a list of ids packed in a byte array (a version byte, then four bytes per id): shown in the inspector ("Linked to 3 object(s): …"), and in a pasted copy made to name the copy's objects (ids of objects not copied go). |
| `sdk/samples/ExampleVehicles.WorldEditor/Sails.cs` | Shapes: a sail's cloth drawn between three or four corners kept in its data, in the game's sailcloth tinted in its colour, seen from both sides. |
| `sdk/samples/ExampleVehicles.WorldEditor/Posts.cs` | A shape in the object's frame: a square post in the game's own wood, each corner with its place on the texture. |
| `sdk/samples/ExampleVehicles.WorldEditor/GameMaterials.cs` | Shapes with a material of the game's in editors that know them, in a plain colour in older ones. |
| `sdk/samples/ExampleVehicles.WorldEditor/Cables.cs` | Shapes in world space: a cable from the top of one post to the top of the post it names, found with `TryFind`, in the game's rope. |
| `sdk/samples/ExampleVehicles.WorldEditor/Canals.cs` | A scene layer: each canal (a data holder keeping its path, its width and depth) dug as a trench with the game's ground look, its bed painted dirt, the ground left undrawn over it. |
| `sdk/samples/ExampleVehicles.WorldEditor/CanalTool.cs` | A tool: click points on the ground for a canal's path (Backspace takes the last away), its width and depth from sliders, the path previewed with a stake at each point; Enter or **Dig** adds the canal (a data holder), **Clear points** or Escape drops the points. Shift+click fills a canal in (removes it), Ctrl+click gives it the sliders' width and depth (changes it). |
| `sdk/samples/ExampleVehicles.WorldEditor/CanalCopies.cs` | An area copier: canals whose whole path lies in what is copied are kept as offsets from the copy's middle, and dug again where each copy is pasted, turned and mirrored with it, standing on the ground there. |
| `sdk/samples/ExampleVehicles.WorldEditor/Pits.cs` | A ground cut: a round hole as wide as the pit's radius (1.5 m when it keeps none). |
| `sdk/samples/ExampleVehicles.WorldEditor/LiveLink.cs` | The extension's side of live mode: names the game's own ships (`Host.Game`, from the manifest's `gameComponents`), checks that the plugin registered, calls its `ping` route, logs the answer, and catches everything. |
| `sdk/samples/ExampleVehicles.Bridge/ExampleVehiclesBridgePlugin.cs` | The mod's BepInEx plugin taking part in live mode: soft dependency, registration in a class of its own, routes `ping` and `players`, a listener that logs what the editor applied. It builds against the game's and BepInEx's DLLs like any plugin (`-p:ValheimDir=…`, a Valheim dedicated server's folder). |
