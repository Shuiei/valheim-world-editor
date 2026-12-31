# Safety and privacy

The editor is a program on your computer. It writes to your worlds only when you press **Save to world**, sends
nothing anywhere unless you connect it to a server or to Claude, and keeps secrets out of its log. This page says
what it writes, what can leave your computer, and what runs with your rights.

## What the editor writes

**Your worlds**, only when you save. Until then every change is pending and lives in the editor's memory (see
[Pending changes](saving-and-history.md#pending-changes)). A save adds a new numbered save to the world's folder and
removes nothing old until it has read the new one back correctly (see
[Saving a world](saving-and-history.md#saving-a-world)). A new world goes into a new folder, never over a world of
the same name. Close the game first: a running game writes over the files the editor saved.

**A rented server's world**, only when you save: the save is uploaded beside the old one, read back, and made the
server's by its last file; the old one is removed after that. Cut short at any point, the server has a complete save, the
old or the new one. Only the world's own files are touched (see
[Edit a rented or panel-hosted server](../guides/edit-a-rented-server.md)).

**A live game**, only when you apply. The game then saves the changes itself, as it saves what players build.

**Your blueprints**: a `.blueprint` file and its `.png` picture in Homestead's folder in Valheim's save folder, when you
save a blueprint. **Delete** removes both, after asking.

**Its own data folder**: `~/.local/share/ValheimWorldEditor` on Linux, `%LOCALAPPDATA%\ValheimWorldEditor` on Windows,
`~/Library/Application Support/ValheimWorldEditor` on macOS (the bottom of the start page's menu shows it). It holds:

| What | Files |
|---|---|
| Your settings and choices | `settings.json`, `prefs.json`, `place.json` (Place presets, favourites, recent kinds), `stamps.json`, `selections.json`, `bookmarks.json` |
| Saved servers | `servers.cfg`: address, user, the server's identity. Passwords and tokens are not in it (see [Passwords and tokens](#passwords-and-tokens)) |
| Passwords and tokens, on Windows only | `secrets.json`, encrypted by Windows for your account |
| History | `history/`, one file per world (see [History](saving-and-history.md#history)) |
| Rented servers' worlds | `server-worlds/`: the working copy of each world opened by its files, its last five downloads, and the saves of yours that were never uploaded (delete those you do not need) |
| Your work | `scripts/` (saved scripts), `heightmaps/` (exported heightmaps), `blueprints/export` (`.vbuild` files) |
| What it learned from your game | `game-index.json` and other `game-*.json` files (where things are in Valheim's files), `mod-catalogue.json` (mods' objects seen in a live game), `mod-bundles/` (mods' models, copied out of their DLLs) |
| The log | `ValheimWorldEditor.log`, a new one each run; `perf-native.log` only while **Record frame rates** is on |

**What it never changes.** The editor reads your Valheim game folder, your BepInEx folders and your mods' files (models,
textures, the game's rules, the plugin's settings) and writes nothing there. It reads your characters' files for their
names, and never changes them: what a character remembers, bosses included, stays as it is. It reads mods' code to learn
the names of their values, and never runs it.

## Passwords and tokens

A server's password (when you tick **Save password**), its plugin token, and the token
[Claude](../claude.md) connects with are kept by your system's password store, for your account:

| System | Where |
|---|---|
| Windows | Encrypted by Windows itself for your account (DPAPI), in `secrets.json` in the editor's data folder |
| Mac | The Keychain, under "Valheim World Editor" |
| Linux | The Secret Service: GNOME Keyring, KWallet (KDE), KeePassXC. Each entry starts with "Valheim World Editor" |

Opening, copying or sharing `servers.cfg` or `settings.json` gives none of them away. The store may ask you to unlock
it; the editor waits a minute at most, and you can type the password instead.

- **A computer with no password store** (some Linux desktops): the editor says so, and saves no password or plugin
  token. You type them each time; a key file still works. Only the token for Claude then stays in `settings.json`, or
  Claude could not connect again: the editor made it, it opens nothing but this editor, and Settings says where it is.
- **Passwords saved by an older editor** move to the store when the editor starts. Each leaves `servers.cfg` only once
  the store has given it back. If the store is missing or stays locked they stay where they are, the page
  **A dedicated server** says so, and the editor tries again at its next start.
- **Written by hand:** a `Password` or `Token` line you write in `servers.cfg` is taken into the store, then out of the
  file, the next time the editor starts.
- **Another computer:** a copied `servers.cfg` brings your servers without their passwords and tokens. Type them once
  there.
- **An older editor** (before 1.150) does not look in the store: it asks for the passwords and tokens again.
- **forget** next to a saved server removes its password and token from the store too. If the store does not let go of
  them, the server stays in the list, so you can try again.
- A key file's passphrase is never saved.

**What this does not stop.** A program that runs under your own account can ask the same store, as the editor does.
And the store protects nothing that was copied before: a backup of the data folder made with an older editor still
holds the passwords in plain text. Delete it, or change those passwords. An SSH key with a passphrase stays the safest
way in.

## Nothing leaves your computer

The editor has no account and no tracking. It talks to the outside only in the cases below. All but the first happen
only when you choose them, and you can turn the first off:

| When | What goes where |
|---|---|
| The editor **starts** | It asks GitHub, over HTTPS, for the number of the latest version, to tell you when a newer one is out. It sends only the name "ValheimWorldEditor"; GitHub sees your address, as any website does. Nothing is downloaded. Turn it off in Settings, under **New versions**. |
| You click **Update now** | The editor downloads its new version from its own releases on GitHub, over HTTPS. It checks the file against the size and checksum GitHub gives for it, and starts the new program once to check it works, before it replaces the old one. See [New versions](../editor-basics.md#new-versions). |
| You connect to a **dedicated server** | An SSH connection, encrypted, to that server only, with the account you give. The plugin is reached through it, never over the open internet (see [How it connects](live-editing.md#how-it-connects)). |
| You open a **rented server** by its files | An SFTP connection, encrypted, to that server only. The world comes down, and each save goes up. |
| You edit **your own game** live | Nothing leaves the computer: the editor talks to the plugin on `127.0.0.1`. |
| You connect **Claude** | Claude's app on your computer talks to the editor on `127.0.0.1`. What the editor answers (the area's data, pictures of the 3D view) goes to Claude, as anything you give Claude does. |
| You download the **Help in your language** | The editor asks GitHub for that file of its own release, over HTTPS, once you click **Download**. GitHub sees your address, as for any download. The editor checks that the file is the one its version was made with, and refuses any other. See [The Help in your language](../editor-basics.md#the-help-in-your-language). |
| You click a link | **Get Homestead**, or a help page opened on GitHub, opens in your web browser. |

**The plugin stays private.** WorldEditorBridge listens only on the computer it runs on, and answers only requests
that carry its secret token. For a server you type the token yourself; the editor never reads it from the server, so
an SSH login alone cannot change the world. Keep the token private: anyone with it and access to the port can change
the world. Empty the `Token` line of `Tie.WorldEditorBridge.cfg` and restart the game to get a new one.

**The server's identity is checked.** The editor remembers a server's identity on the first connection. If it ever
changes, the editor refuses to connect, because someone could be pretending to be your server. After you reinstall a
server, empty its `HostKey` line in `servers.cfg` to accept the new one.

## Scripts and Claude

**Scripts are programs.** A [script](../scripting.md) is C# code, and the editor runs it with your rights, like any
program you start. It runs in a separate process so that **Stop** can always end it, but that process is not a
sandbox: a script can read and write your files and do anything else your account can. Run only scripts you wrote or
trust, the same as you would with a mod.

**Claude works for you, under limits.** With **Allow Claude to connect** on in Settings, [Claude](../claude.md) can use
the editor's tools. The editor holds it to this:

- **This computer only, with a token.** The editor listens on `127.0.0.1` only, refuses requests addressed to another
  name (so a web page cannot reach it under a made-up address), and refuses any request without its token (48 random
  characters). Another **Address** in Settings (`0.0.0.0`, or one of this computer's) lets other computers on that
  network connect, with the token, which then travels unencrypted: only computers with a local address on this
  computer's own network, never the internet's, and never scripts (they stay this computer's Claude's). **New token**
  makes another; turn the switch off and nothing can connect.
- **Pending only.** Whatever Claude changes stays pending, one step each, tagged **Claude** in History. Claude never
  saves, applies live, discards, reloads, writes or deletes your files, or connects to a live game: those stay yours.
  It does not open another world while yours has unsaved changes.
- **Nothing live with Auto on.** While a live world has **Auto** on, each change would reach the players at once, so
  Claude changes nothing and asks you to turn Auto off.
- **No scripts without your leave.** Claude's scripts are refused until you turn on **Claude may run scripts** in
  Settings (off by default). Even then, each script Claude writes is shown to you before it runs, to run or refuse:
  text in a world (a sign, a tag written by another player) could talk Claude into writing a harmful one. Its other
  tools run the editor's own code and are not asked.
- **Easy to take back.** **Take back Claude's changes** in History removes every step Claude made in the open area
  and keeps yours (see [History](saving-and-history.md#history)).

## Mods' extensions and add-ons

A mod can ship an **editor extension**: a small piece of code the editor loads to read and draw that mod's objects.
Like a script, it runs with your rights, so you decide. Each extension is **off** until you turn it on in **Settings →
Mod extensions**, and only that exact file: the editor remembers its fingerprint (SHA-256), so a changed file, such as
a mod update, is off again until you turn it on again.

**Add-ons**, which you download and unpack into the editor's `addons` folder yourself, run as installed, since
installing one is already your choice. **Settings → Add-ons** turns any of them off.

## What the log keeps out

The editor writes what it does, and every error it handles, to `ValheimWorldEditor.log`. **Open log** at the bottom
of the start page's menu opens it, so you can attach it to a bug report. Before a line is written, personal data is
taken out:

- your home folder is written `~`, and other file paths, web addresses, `user@host` names, IP and server addresses
  and your account name are replaced by placeholders such as `<path>`;
- the saved servers' accounts, passwords, passphrases and tokens never reach it.

The WorldEditorBridge plugin writes to the game's own `BepInEx/LogOutput.log`, with the server's home folder written
`~` too.

Still, read a log before you post it publicly. And keep your own copies of the worlds you care about (see
[Back up a world before editing](../guides/back-up-a-world.md)).
