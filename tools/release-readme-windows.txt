Valheim World Editor @VERSION@ for Windows
==========================================

A world editor for Valheim: shape the ground, paint it, build paths, place and move trees, rocks,
crops and building pieces, copy and paste areas, and more.
Documentation: https://github.com/Shuiei/valheim-world-editor


1. Start the editor
-------------------
  1. Unzip this folder anywhere (for example on the Desktop). Do not run it from inside the zip, and
     keep its files together: ValheimWorldEditor.exe needs the four .dll files beside it.
  2. Double-click ValheimWorldEditor.exe.
     Windows may show "Windows protected your PC" the first time, until SmartScreen knows the
     editor's signature: click "More info" (it names the publisher), then "Run anyway".
  3. The editor opens in its own window, on the start page. It lists the worlds of this computer.
     It reads the game's look (textures and models) from your Valheim install, nothing is copied:
     the first time (and after a Valheim update) it reads the game's files for a few seconds.
     If Valheim is not found, the start page asks for its folder: the one Steam installed it into, with
     valheim_Data, usually C:\Program Files (x86)\Steam\steamapps\common\Valheim.

  Nothing else to install. The editor draws with your graphics card's OpenGL, or through Direct3D
  when the driver has no OpenGL.


2. Choose how to edit
--------------------
  The start page offers three ways.

  MY GAME (live): edit the world you are playing in, single player or the one you host, and see
  the changes in game right away.
    1. Once: install BepInEx for Valheim (BepInExPack for Valheim,
       https://thunderstore.io/c/valheim/p/denikson/BepInExPack_Valheim/ ), with a mod manager such
       as r2modman or by hand, following its page.
    2. Once: the WorldEditorBridge plugin: install it with a mod manager (Tie-WorldEditorBridge on
       Thunderstore or Hexium), or copy WorldEditorBridge.dll from WorldEditorBridge-@NUMBER@.zip
       (on the same releases page as this download) into BepInEx\plugins of your Valheim.
    3. Start Valheim with BepInEx and load your world. The start page then shows
       "Valheim is running with the world ...": click "Edit live".

  A DEDICATED SERVER (live): edit your server's world while people play.
    1. Once, on the server: BepInEx and WorldEditorBridge.dll (from WorldEditorBridge-@NUMBER@.zip on
       the releases page, or Tie-WorldEditorBridge in a mod manager's server profile).
    2. Enter the server's address, your SSH user and password (or SSH key file), and the plugin's
       token (the Token line of BepInEx/config/Tie.WorldEditorBridge.cfg on the server).
       Tick "Save password" to not type it again.
    3. Connect. The editor logs in and makes its own encrypted tunnel: no ssh command needed.
       The server is then saved in the list: next time it is one click.

  A SAVED WORLD (offline): edit world files with the game closed.
    1. Close Valheim first (or stop the server): a running game writes over the files.
    2. Click the world. Single-player worlds are in %USERPROFILE%\AppData\LocalLow\IronGate\Valheim\worlds_local
       and are listed by themselves; "Another world folder" opens any other (it holds
       _main.<n>.chunks files).
    3. Copy the world folder first (your own backup: the editor keeps none). "Save to world" writes
       the changes and checks they read back before letting the old save go. Start the game again
       to see them.

  In every way the world map opens first: click a spot and choose "Edit in 3D". "Worlds" (on the
  map page) goes back to the start page. Live changes are sent with "Apply live" (or "Auto").


Good to know
------------
  - Game, BepInEx profile or worlds somewhere unusual? "Settings" on the start page. For a server,
    "Server's Valheim folder" on its form gives precise errors when the plugin does not answer.
  - Every control explains itself when you hover it; "?" lists the keyboard shortcuts.
  - Settings, saved servers (servers.cfg), the copied game files and the log: %LOCALAPPDATA%\ValheimWorldEditor
  - The Windows version has only been tried under Wine so far. Reports welcome.
  - The help inside the editor is in English. In German, Spanish, Filipino, French, Brazilian Portuguese or Thai it is
    a small download the editor offers, kept in the folder lang next to the program. By hand: unpack
    ValheimWorldEditor-@VERSION@-help-<language>.zip (on the releases page) in that folder.
  - Add-ons (editor support for a mod, each its own download) go in the addons folder next to the program:
    see addons/README.txt.
  - WorldEditorDrawnWorlds, the mod a world made with Draw a world needs in the game (on the server and every player's
    game), is in the WorldEditorDrawnWorlds folder: see WorldEditorDrawnWorlds/README.txt.
  - Keep your own backups of worlds you care about.
