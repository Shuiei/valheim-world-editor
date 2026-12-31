# Edit a rented or panel-hosted server

Edit the world of a server you rent from a game host, or one that a game panel such as Pterodactyl or Pelican runs
in a container on your own machine.

**Live editing needs SSH access to the machine that runs the server**: a login to its shell, not only SFTP or a file
manager. The editor reaches the plugin through SSH, on the server's own `127.0.0.1` (see
[Edit a dedicated server while people play](edit-a-server-live.md)). Before you rent a server to edit it live, ask
the host whether the plan includes SSH access. Two kinds of servers do not fit that:

- **A game server rented from a host** (you get a web panel and a file manager or FTP/SFTP, but no SSH access to the
  machine): the editor cannot reach the plugin there. The editor downloads and uploads the world's files instead: see
  [A rented game server](#a-rented-game-server).
- **A game panel on your own machine** (Pterodactyl, Pelican, or any server running in a Docker container): live
  editing works, through a tunnel you open yourself. See [A server in a container](#a-server-in-a-container).

If your host gives you a real SSH login to the machine that runs the game (a rented VPS or dedicated machine, not
only a game server), follow [Edit a dedicated server while people play](edit-a-server-live.md) instead.

## A rented game server

**You need:** the SFTP access of your host's panel (address, port, user and password, or a key), and the right to stop
and start the server. Nothing to install: no mod on the server, none in your game, none for the players. The world stays
a normal Valheim world.

Live mode is not possible: the plugin only answers on the machine itself, and the host gives no way in. A panel's
SFTP login (often on port 2022) only hands out files. The editor uses it to download the world, opens it as a saved
world, and uploads it when you save:

1. In the host's panel, **stop** the server, and leave it stopped until your last save. What players do in between is
   not in the world you edit, and a running server does not see what you upload.
2. In the editor: **A dedicated server** → **A rented server, by its files only (SFTP)**. Copy **Server address**,
   **SFTP port**, **User** and **Password** from the panel's SFTP page. Leave **World's folder on the server** empty:
   the editor looks for the worlds. Tick **Save password** to open it again in one click: your
   system's password store keeps it, never the editor's own files
   (see [Passwords and tokens](../concepts/safety.md#passwords-and-tokens)).

   ![The form for a rented server filled in: name, server address, SFTP port 2022, user and password, the world's folder left empty](../images/rented-server-form.webp)
   *The login is what the host's panel shows; the world's folder stays empty. The **?** opens this page.*

3. Press **Find the worlds**. The only world opens; if there are several, press **Open** on yours.

   ![Two worlds listed under the form for a rented server, each with its folder on the server, when it was saved, and Open](../images/rented-server-worlds.webp)
   *Each world with its folder on the server and when it was last saved, the newest first.*

4. Make your changes and press **Save to world**. The question names the server the save goes to. The editor writes and
   checks the save on your computer, looks at the server's world again, uploads what changed, reads it back, and only
   then makes it the server's save. [World settings](../world-settings.md) and
   [zones you generate](../map.md#generate-zones) go up the same way.

   ![The question before a save to a rented server: what will be saved, the server's name, the world's folder there, a reminder to stop the server](../images/rented-server-save.webp)
   *The question names the server and the folder the save goes to. Nothing is saved or uploaded until you click **Save**.*

5. When the status bar says "Uploaded to … and checked", start the server.

The server is then in the list of saved servers, and on **Home** when its password or key file is saved.

**If the connection drops** while you save, the server still has a complete save, the old one or the new one, and your
work is saved on your computer: the top bar says "Not uploaded yet". Press **Save to world** again to upload it. If you
leave before that, the editor asks when you open the world again: **Go on with my save**, or **Open the server's
world** (your save is then put among the backups).

**If the server saved its world meanwhile** (it was not stopped), nothing is uploaded. Stop it, then choose **Bring my
changes over**: the editor downloads the newer save and makes your changes again on it (see
[The game saved since you opened it](../concepts/saving-and-history.md#the-game-saved-since-you-opened-it)).

**Your backups.** Each save you download is kept untouched on your computer, the last five of each world, in
`server-worlds` in the [editor's data folder](../concepts/safety.md#what-the-editor-writes). **Region** → **Back to a
backup** lists them, to put a part of the world back.

### With FTP only, or by hand

The editor does not speak plain FTP (it sends passwords unencrypted). With a host that has no SFTP:

1. **Stop** the server in the panel.
2. With the panel's file manager or an FTP program (FileZilla, WinSCP), download the world's folder,
   `worlds_local/<World>` in the server's save folder. Keep a copy of it untouched: it is your backup.
3. In the editor, open that folder: **A saved world** → **Another world folder** → **Browse…** (see
   [Open a world that is not in the list](open-a-world.md)).
4. Make your changes and press **Save to world**.
5. Upload the folder back to the same place, replacing the files there, then start the server.

## A server in a container

**You need:** an SSH login to the machine the panel runs on (your VPS, as root or a user allowed to run `docker`),
and the right to edit the game server's files in the panel.

A panel runs each game server in its own Docker container, which has its own `127.0.0.1`. The plugin listens there,
inside the container, while the editor's own tunnel reaches the machine's `127.0.0.1`, where nothing answers: the
editor says the plugin does not answer, though the server runs with it. The way in is a tunnel to the container's own
address:

```text
 your computer               your VPS          the server's container
┌───────────────────────┐   ┌───────────┐     ┌───────────────────────┐
│ editor                │SSH│           │     │ WorldEditorBridge     │
│ 127.0.0.1:15182 ══════╪═══╪═► sshd ───┼────►│ 172.18.0.x:5182       │
└───────────────────────┘   └───────────┘     └───────────────────────┘
```

1. In the panel, install BepInEx and WorldEditorBridge in the server, as for any dedicated server (steps 1 to 3 of
   [Edit a dedicated server while people play](edit-a-server-live.md)), and start it once.
2. In the panel's file manager, open `BepInEx/config/Tie.WorldEditorBridge.cfg`. Set `BindAddress = +` and copy the
   value of the `Token` line.
3. Restart the server. Its console or `BepInEx/LogOutput.log` says `WorldEditorBridge <version> listening on
   http://+:5182/`, then a warning that the token travels unencrypted: inside the container, that is only the panel's
   own network.
4. Log in to the VPS over SSH and find the container's address. The container is named after the server's id (the
   panel shows it in the server's settings); `docker ps` lists them all:

   ```sh
   docker inspect -f '{{range .NetworkSettings.Networks}}{{.IPAddress}}{{end}}' <server id>
   ```

   It answers an address such as `172.18.0.5`.
5. On your computer, open a tunnel to it and leave it open while you edit (replace the address and the login):

   ```sh
   ssh -N -L 15182:172.18.0.5:5182 user@your-vps
   ```

   With PuTTY: **Connection** → **SSH** → **Tunnels**, **Source port** `15182`, **Destination** `172.18.0.5:5182`,
   **Add**, then open the session.
6. In the editor's start page: **A dedicated server** → **More options** → **I made my own tunnel**. Type
   `127.0.0.1:15182` as **Bridge address**, paste the token, and press **Connect**.

Then edit as on any server: see [Live mode](../live-mode.md#use-it).

**Keep in mind:**

- `+`, not the container's address nor `0.0.0.0`: with the container's address the plugin refuses every request
  that comes through a tunnel, and with `0.0.0.0` every request ("The server answered with an error (400)").
- Do not add the plugin's port (5182) to the server's ports (allocations) in the panel: that opens it to the
  internet.
- The container's address can change when the server is rebuilt or reinstalled. If the tunnel stops answering, look
  it up again (step 4).
- Keep `BindAddress = 127.0.0.1` on a server that does not run in a container: there, `+` makes the plugin listen on
  every network the machine is on (callers from the internet are still refused).

## Check it worked

- **A rented game server:** the server starts, and your changes are there in game.
- **A server in a container:** the top bar shows **LIVE**, and after **Apply live**, "All applied".

If the editor shows a message instead, see [A server will not connect](../help/troubleshooting.md#a-server-will-not-connect).

## Undo it

- **A rented game server:** with the world still open, undo the steps (`Ctrl+Z`), then **Save to world** again. Later:
  stop the server, open its world, and put the area back from a backup (**Region** → **Back to a backup**). To put the
  whole world back, empty the world's folder on the server and upload the files of the backup's folder with the panel's
  file manager.
- **A server in a container:** `Ctrl+Z`, then **Apply live** again. To close the plugin again, set `BindAddress =
  127.0.0.1` and restart the server.

## Related

- [Edit a dedicated server while people play](edit-a-server-live.md)
- [Plugin settings](../live-mode.md#plugin-settings): `BindAddress`, `Port`, `Token`
- [Open a world that is not in the list](open-a-world.md)
- [Back up a world before editing](back-up-a-world.md)
