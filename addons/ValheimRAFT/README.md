# ValheimRAFT add-on

An add-on for the Valheim World Editor that teaches it about [ValheimRAFT](https://thunderstore.io/c/valheim/p/zolantris/ValheimRAFT/),
the mod that builds ships and land vehicles out of building pieces. The editor draws each vehicle whole, as the mod
builds it, and moves, copies and deletes it as one, in a saved world or live.

Not made by ValheimRAFT's author: the add-on only reads what the mod keeps in a world, following what the mod does
with it. ValheimRAFT itself is unchanged and stays in `BepInEx/plugins`; this repository holds none of its code.

## What it does

- **Draws vehicles whole.** The game saves every piece of a vehicle at the vehicle's place and the mod builds it again
  from where it sits on the vehicle; the editor draws each piece there, turned and tilted with the vehicle:
  - the pieces on a **swivel** on its platform, as the mod left it: turned by its angles,
    moved by its offset or both, from the place and turn it starts at;
  - a **sail on a custom mast** on the mast's yard, where the mod hangs it;
  - a **land vehicle parked on a ship** where the mod builds it when the world loads: at the ship's place, with its
    own turn;
  - what a vehicle **carries** (a cart, an animal) where it was saved.

  Checked on a server running ValheimRAFT 6.0.4, as on 5.1.3, 5.1.1 and 5.0.9 before it (on tilted ships): every piece the
  editor draws stands where the mod built it, to a few hundredths of a millimetre.
- **Moves, copies and deletes them whole.** Selecting any piece takes the whole vehicle, as with any
  [linked objects](../../docs/select.md#ships-and-other-linked-objects): moving, turning, deleting (from the
  Region tool's selection too), copies and blueprints. What a vehicle carries goes with it. Each pasted vehicle gets ids of its own;
  its ropes, sails, switches and plants follow the copy, and a rope to something that was not copied is let go. A
  pasted vehicle is not docked (the mod would hold it at the original's dock clamp) and the mod works out its hull
  shape again (a mirrored copy's would be the original's) and lists its pieces again (the original's list would claim
  the original's pieces). Pasted rail vehicles, stations, relay spires and logistics crates get ids of their own from
  the mod, and keep their names and settings.
- **Live too.** Connected to a game or server, moving, turning, pasting and deleting a vehicle reach the game as any
  other change. Checked on a server running the mod: it builds a moved or pasted ship where the editor draws it, the
  pasted ship's ropes tied to its own pieces and what it carries with it; a deleted ship leaves nothing behind. Needs
  WorldEditorBridge 1.110.0 or later in the game, so that the mod finds a pasted ship's pieces by their ids at once.
- **Draws what the mod makes while the game runs**, which the game's files have no model of: custom sails as their
  cloth between their corners, in their picture, colour and pattern; ropes from each rope anchor to the tie point the
  mod picks on what it is tied to (another anchor, the dock, a Karve's or a longship's rope points, an animal's neck);
  rope ladders with their ropes and rungs, down to the ground or 2 m into the water. They have the materials the mod
  gives them, read from the installed Valheim and the mod (with the editor 1.151.0 or later; in an older one, plain
  colours). With the editor 1.156.0, a sail is clicked anywhere on its cloth and a rope selects its anchor.

  ![A sail and a rope anchor selected, before and since the editor 1.156.0](images/outline.jpg)

  ![Custom sails before and since version 0.4.0: the mod's cloth, the game's sails, patterns and moved corners](images/sails.jpg)
- **Gives the mod's pieces their models** (with the editor 1.156.0). The mod registers many of its pieces under other names
  than its files have; the add-on says which is which, so hulls, anchors, cannons and the first rung of a ladder are drawn
  without a running game.

  ![ValheimRAFT's pieces as grey boxes, and with their models since version 0.4.0](images/pieces.jpg)
- **Names the mod's values** in the inspector (the vehicle a piece is built on, its place there, a swivel's settings,
  a sail's corners, mast, cloth and colours, a vehicle's build mode, hull shape and the dock clamp it is docked at),
  with a rope anchor's ropes and a sail's colours in words. Values the mod sets itself are read-only.
- **Sorts the mod's pieces** in the Build dock's **Mod pieces** tab (in a world and in the Workshop) under the vehicle hammer's own headings:
  Hull, Structure, Propulsion, Power and mechanisms, Vehicles, Storage, Rail system, Tools and Old hull pieces. The
  hull boundary tools, the erasers and the build mode and water mask toggles, which delete themselves once placed, are
  not offered.

## Limits

What the game's saved data cannot tell:

- **A swivel following the wind** is drawn at rest: the mod turns it to the wind while the game runs, and saves no
  angle.
- **A rope ladder** stops at the ground or 2 m into the water. The mod stops it at anything below, pieces and rocks
  too, which the editor does not test.
- **Sails** are drawn flat: the mod's is a cloth that hangs and moves while the game runs. The mod's four patterns are
  drawn, one of yours (`Assets/Patterns`) as the stripe. Its skull and stag logos need the editor 1.156.0; a logo of yours
  is read from `Assets/Logos`. The mod mixes picture, pattern and logo into one cloth; the editor lays the pattern and the
  logo a few millimetres over it, which looks the same.
- **Pieces still drawn as a grey box** until a running game has told the editor how they look (WorldEditorBridge):
  - the hull pieces turned upside down (`..._inverse`): the mod turns, swaps and lifts another piece's model;
  - the raft's, Karve's, longship's and Drakkar's masts, which the mod cuts out of the game's ships, and the dirt floor,
    which it stretches;
  - the boarding ramps and the water masks, which it puts together while the game runs;
  - the vehicles' own objects (`WaterVehicleShip`, `VehicleLand`, `RailVehicle`): what they show in a world is what is
    built on them.

  A pier's pole or stone has its top only: the mod adds the rest down to the ground while the game runs. A piece that
  another version of the mod has than the one installed is a box as well.
- **Colours of ValheimRAFT 5's sails** are drawn as that version shows them; ValheimRAFT 6 shows such a sail white
  until it is painted again.
- **Ropes** are round here; the game draws them as flat ribbons turned to the player.
- **A rope tied to an animal** ends at its neck as the animal stands at rest; the game moves it as the animal walks.
- **Ropes kept the old way** (by an object's id, before version 2 of the mod's ropes) are not drawn and a copy leaves
  them out: Valheim gives every object a new id each time a world loads, so such a rope names nothing once the world
  has been loaded again. The mod drops them too.
- **A land vehicle parked on a ship** is drawn where the mod builds it when the world loads, not where it stood
  aboard when the world was saved, and keeps its own turn when the ship is turned, as in the game.
- **Deleting a vehicle** deletes what it carries too.
- **A docked vehicle** names its dock clamp by the id the game gives that object while the world runs, given again
  each time the world loads: the inspector shows it, the editor does not follow it.
- **Live, with a player near the vehicle**: not checked (there was no game client). The bridge then makes the objects
  again where they go instead of moving them, as for a paste; with ValheimRAFT 5.1.3, that was checked on a server
  holding the vehicle's area loaded: the mod built the moved ship where the editor draws it.

- **Rails** are not drawn: the mod works their beams out between stations and relay spires while the game runs. A pasted
  station or spire keeps the name of the original's line and network.
- **Old hull pieces.** ValheimRAFT 6 removed most of the hull pieces of its older versions (all but the iron slabs and
  walls): place them only for a world whose mod still has them.

The first rafts (`MBRaft`, removed from the mod in 3.0) are not loaded by the mod any more. Pieces whose turn older
versions kept as a quaternion are read.

## Install

1. The Valheim World Editor 1.110.0 or later, 1.151.0 for the materials of sails and ropes, 1.156.0 for the pieces'
   models and the logos (and WorldEditorBridge 1.110.0 or later for live editing).
2. From the editor's [Releases](https://github.com/Shuiei/valheim-world-editor/releases) page,
   `ValheimWorldEditor-addon-ValheimRAFT-<version>.zip`: unpack it into the `addons` folder next to the editor (on
   macOS, next to `ValheimWorldEditor.app`), so that you have `addons/ValheimRAFT/worldeditor.json`.
3. The add-on is used while ValheimRAFT (`ValheimRAFT.dll`) is in one of the BepInEx plugins folders the editor knows
   (**Settings**, BepInEx folders). Settings lists it under **Add-ons**, with its state.

## Building and testing

From the repository's root, with the .NET 10 SDK:

```
dotnet build addons/ValheimRAFT/src/ValheimRAFT.WorldEditor/ValheimRAFT.WorldEditor.csproj
dotnet test --project addons/ValheimRAFT/tests/ValheimRAFT.WorldEditor.Tests
tools/addons.sh dist                    # dist/ValheimWorldEditor-addon-ValheimRAFT-<version>.zip
```

The tests read two ships the real mod built, saved and built again on a local server
(`tests/ValheimRAFT.WorldEditor.Tests/fixtures/`: `valheimraft-reference.txt`, with ropes and a sail;
`valheimraft-swivels.txt`, with turned and moved swivels, a sail on a turned mast, a cart and a parked land vehicle);
the editor's own tests (`editor/tests/AddOns.Tests/ValheimRAFT`) check that the editor draws each of their pieces
where the mod built it. Both were recorded on ValheimRAFT 5.0.9. On 5.1.1, the same probe had the mod build the same
two ships on a local server, which saved the world and loaded it again: every piece stood where the add-on puts it
(within 0.04 mm), on the swivels' platforms, the sail on its mast's yard and the parked land vehicle too; the rope
anchor's, dock clamp's, rope ladder's and swivel's prefab values, and the tie points on a Karve and a boar, were
unchanged. The first ship's ropes were not tied: 5.1.1 saves and loads ropes as before, but no longer ties a new rope
from an anchor on a vehicle to a piece on a vehicle. On 5.1.3, which ties them again (it refuses only a dock clamp's
rope between two vehicles), the same two ships and a copy the editor pasted were built and loaded again the same way,
every piece within 0.07 mm of where the editor draws it, saved and live; the first ship's ropes were tied to the chest
and the other anchor, where the add-on draws them, and the copy's to its own pieces. On 6.0.4, which no longer has the
first ship's old hull, the same two ships were built on its new hull floors and loaded again the same way: every piece
within 0.06 mm of the add-on's place, on the swivels' platforms and the sail on its mast's yard too, and the prefab
values unchanged. Swivels with a start place or turn, or that turn and move, rail vehicles, stations and crates were
not built there: the add-on follows the mod's code for them, and no copy the editor pasted was tried on 6.0.4. The
sails', ropes' and ladders' materials follow the mod's code and the materials in its files and the game's: they were
not compared with a running game. The add-on's version is `VERSION`
here, its changes `CHANGELOG.md`: it goes out with every editor release, under its own version.
