# Changelog

Changes to the Expand World add-on for the Valheim World Editor. Newest first. It goes out with every editor release,
as its own zip and under its own version.

## v0.6.0 — 2026-12-27

### Added
- **Follows Expand World Data 1.87.** A vegetation rule's "groundOffsetJitter" is read: each object goes up or down as
  the mod works it out from where it stands. Needs the editor 1.138.0, which also follows the mod's other changes: a
  vegetation rule's distance from a centre of its own is measured along the ground, and the sea past a moved Ashlands'
  edge boils where the biome ends.
- **Follows Expand World Size 1.51.** With Worldhalla, a stretched world's forests are where Size (from 1.49) puts them.

## v0.5.0 — 2026-12-10

### Added
- **Follows Expand World Size 1.47.** Its "Swap poles" setting is read, from the world's keys as its other settings:
  with it on, the Ashlands are in the north and the Deep North in the south. Needs the editor 1.137.0.
- **Follows Expand World Size 1.48.** Its "Scale wobble with world size" setting is read: without it the Ashlands'
  and the Deep North's edges swing by the game's 100 m whatever the world's size, as Size 1.48 does by default.
- **Follows Expand World Data 1.86.** Its pole settings are read: "Swap poles", and the Deep North's and the
  Ashlands' radius, offset, wobble and wobble frequency, which lay each pole's edge circle out from the world's radius.

### Fixed
- **Follows Expand World Size 1.47 and 1.48.** In a world wider or narrower than the game's, the Ashlands' and the
  Deep North's circles are worked out as the mod now does (they were a millimetre off at some radii), and the sea
  boils past the Ashlands' edge where the biome ends, as 1.48 fixed it (it boiled a little off the edge). With Expand World Data installed, Size leaves the circles and
  the swap to Data.

## v0.4.1 — 2026-12-06

### Fixed
- **Follows Expand World Data 1.85.** A prefab rule's spawn or swap with a chance of 0 is never made, as Data 1.85
  makes it. Before, it could be made, very rarely.
- **Follows Expand World Data 1.84.** Its data switches ("Location data", "World data", ...) are now On, Automatic or
  Off instead of true or false. A switch set to On was read as off, so a world's locations, biomes and other data
  files were left out once the mod had rewritten its settings. A kind's files are read when its switch is On, or
  `true` in a settings file not yet rewritten, as the mod reads them.
- **Follows Expand World Size 1.46.** With Expand World Data installed, Size now leaves the Ashlands' limits and the
  Ashlands and Deep North gaps to Data: the editor reads them from Data's settings alone then, and from Size's only
  without Data. Before, a gap either mod turned off, or a limit set in Size, was taken.

## v0.4.0 — 2026-11-29

### Added
- **Expand World Prefabs' rules shown.** The new **Prefab rules** tool (under **Mods** on the 3D editor's rail) lists
  the rules of `expand_world/expand_prefabs*.yaml`, says what starts each one, what it does and which of its
  conditions only the game can check, and marks the objects of the open area a rule acts on: green when every
  condition holds, amber when some are the game's. Clicking an object lists the rules on it.
- **Expand World Prefabs' "create" rules applied.** The objects you place, paste or regrow go through the rules as
  the game would put them through: an object is swapped, removed or given data,
  and objects are spawned beside it. Only rules whose every condition the editor can check are applied; the tool's
  card says which, and why not. Needs the editor 1.127.0.

### Fixed
- **Follows Expand World Data 1.82.** A location's `clearArea` given as a radius (`clearArea: 25`) keeps that circle
  clear of vegetation instead of its exterior radius, from the zones around it too, as the mod does; it was read as
  false. A blueprint's chance that names a group (`0.5_a`, Data 1.81) makes one object of the group, the chances
  their weights; such a file was not read. Needs the editor 1.126.2.

## v0.3.0 — 2026-11-17

### Added
- **Custom objects placed and edited.** The new **Custom object** tool (under **Mods** on the 3D editor's rail) lists
  the data entries of `BepInEx/config/data/*.yaml`, `expand_world/expand_data*.yaml` and those written among Expand
  World Prefabs' rules (`expand_world/expand_prefabs*.yaml`), and gives the one chosen to an object: a new one placed
  where you click, among the objects the rules use an entry on, or any object you click. Its values are written as the
  game reads them, a component's fields ("Piece.m_name") and a size by axis ("scale") included. Values the mod works
  out as it makes an object (a parameter, a list, a range, items) are left out, and the card names them. Needs the
  editor 1.126.0.
## v0.2.0 — 2026-11-17

### Added
- **Persistent events placed where you want them.** The new **Persistent event** tool (under **Mods** on the 3D
  editor's rail) lists the events of Expand World Data's `expand_persistent_events.yaml` and starts the one chosen
  where you click, at a size between its smallest and largest radius: the world's save then holds it as active, as
  if the game had started it there. The objects the event makes when it starts are placed round it as the file
  says (their counts, distances, spacing, slope and water), inside the area open. A click inside an active event
  can stop it instead. Needs the editor 1.125.0, a saved world (not live mode) and the mod's "Persistent event
  data" switch on. The event's location, its start messages and commands, object data and blueprints are left
  out.

## v0.1.0 — 2026-10-21

### Added
- **Expand World worlds in the editor, as an add-on.** Worlds made with Expand World Size, Rivers and Data are
  generated, drawn and predicted as the mods make them, live too, from the mods' settings and data files, as the
  editor did by itself before: it now comes as this add-on, turned off or on in Settings like any other.
