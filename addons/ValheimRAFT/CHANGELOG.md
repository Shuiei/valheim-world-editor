# Changelog

Changes to the ValheimRAFT add-on for the Valheim World Editor. Newest first. It goes out with every editor release,
as its own zip and under its own version.

## v0.4.0 — unreleased

### Added
- **The mod's pieces have their models without a running game.** ValheimRAFT names many of its pieces otherwise in a world
  than in its files, so they were grey boxes until a running game had told the editor how they look. 155 of them now say
  which model they are: rope and dock anchors, hulls, windows, rudders and wheels, cannons, custom masts and the rest. Needs
  the editor 1.156.0. What is still a box is listed in the README.
- **Rope ladders start at their first rung** instead of a grey box, with the editor 1.156.0.

### Changed
- **Sails, ropes and rope ladders in the mod's materials.** A custom sail has the cloth it was given (the mod's own, the
  longship's, the Drakkar's or the raft's hide, or a picture of yours in the mod's `Assets/Sails` folder), in its colour,
  with its pattern painted on it, laid between its corners as the mod lays it. Ropes are round, as thick as the mod's and in
  the game's rope; a ladder's rungs are its flat wooden planks. All read from your installed Valheim and mod. Needs the
  editor 1.151.0; in an older one, or without Valheim on the computer, they keep their plain colours.
- **Sail logos** are drawn: ValheimRAFT 6's skull and stag from the mod's files (needs the editor 1.156.0), and any whose
  picture is in the mod's `Assets/Logos` folder, as up to ValheimRAFT 5 or for a logo of yours.
- **A sail is clicked anywhere on its cloth, and a rope selects its anchor**, with the editor 1.156.0. Each is outlined by
  its shape.
- **The inspector names** a sail's cloth and the scale, offset and turn of its picture, pattern and logo.

### Fixed
- **No grey box at each sail.** Until a running game had told the editor how ValheimRAFT's sail looks, a box stood in at
  every sail's place, over its cloth. A sail with nothing saved on it, as in the Place and Paste previews, is a plain cloth
  2 m high.
- **The colours of ValheimRAFT 6's sails.** The mod saves them in a new form since version 6, which the add-on did not read:
  its sails were all drawn undyed, and the inspector did not say their colours.

## v0.3.0 — 2026-12-27

### Added
- **ValheimRAFT 6.0.4.** Checked on a server running it: vehicles are drawn where 6.0.4 builds them, as with 5.1.3.
- **Swivels with a start place and turn, and swivels that turn and move.** Both new in 6.0.4, they are drawn as the mod
  leaves them, with what is built on them.
- **The new pieces** are listed in the Build panel: the rail vehicle, the vehicle station, relay spire and rail
  controller, the 4 logistics crates, the harness, the power pylon, the water mask cubes and the small hull floors and
  walls. The new erasers and the water mask edit toggle, which delete themselves once placed, are not offered. The
  inspector names the new values.

### Fixed
- **A pasted vehicle does not claim the original's pieces.** ValheimRAFT 6.0.4 keeps a list of a vehicle's pieces: a
  copy leaves it out, and the mod lists the copy's own again. Copied rail vehicles, stations, relay spires and crates
  get ids of their own, and a copied rail vehicle is not on the original's trip.

## v0.2.0 — 2026-10-26

### Added
- **ValheimRAFT 5.1.1.** Checked on a server running it: vehicles are drawn where 5.1.1 builds them, as with 5.0.9.
  Its new iron centre bows are listed under Hull in the Build panel; its build mode toggle, which deletes itself once
  placed, is not offered. The inspector names a vehicle's build mode, its hull shape and the dock clamp it is docked
  at.

### Fixed
- **A pasted vehicle is not docked.** With ValheimRAFT 5.1, a copy of a docked vehicle named the original's dock
  clamp, where the mod would hold it while the original stays. A copy also leaves out the hull shape the mod saved,
  which the mod works out again: a mirrored copy kept the original's.

## v0.1.0 — 2026-10-23

### Added
- **Vehicles are drawn whole.** Each piece of a ValheimRAFT ship or land vehicle is drawn where the mod builds it on
  the vehicle, turned and tilted with it: the pieces on a swivel on its platform as the mod turned or moved it, a sail
  on its mast's yard, a land vehicle parked on a ship where the mod builds it, and what a vehicle carries where it was
  saved; checked against the mod's own building on a server.
- **Vehicles move, copy and delete as one**, live too. Any piece selected takes the whole vehicle, with what it
  carries; a pasted vehicle gets ids of its own, and its ropes, sails, switches and plants follow the copy.
- **Sails, ropes and rope ladders.** Custom sails are drawn between their corners in their colour, ropes from each
  rope anchor to the tie point the mod picks, rope ladders with their ropes and rungs down to the ground or the water.
- **The mod's values in words** in the inspector, and its pieces under the vehicle hammer's headings in the Build
  panel.
