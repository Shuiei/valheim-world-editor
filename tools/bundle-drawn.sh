#!/usr/bin/env bash
# Puts the WorldEditorDrawnWorlds mod into the editor's packages, so whoever downloads the editor has the mod drawn worlds need in
# the game: ValheimWorldEditor/WorldEditorDrawnWorlds/ (plugins/WorldEditorDrawnWorlds.dll and README.txt, what WorldEditorDrawnWorlds-<number>.zip
# holds). Run after tools/release.sh and tools/thunderstore.sh, before tools/sign-windows.sh (which signs it there too).
# WorldEditorDrawnWorlds-<number>.zip stays on the release page as well, for a server.
# Usage: tools/bundle-drawn.sh <dist>   (needs unzip, zip, tar and gzip)
set -euo pipefail
dist=$(realpath "${1:?the folder with the packages}")
repo=$(cd "$(dirname "$0")/.." && pwd)
number=$(tr -d '[:space:]' < "$repo/VERSION")
drawn="$dist/WorldEditorDrawnWorlds-$number.zip"
[ -f "$drawn" ] || { echo "No $drawn: run tools/thunderstore.sh first." >&2; exit 1; }
work=$(mktemp -d); trap 'rm -rf "$work"' EXIT
# One copy per kind of system: Windows readers get Windows line ends, as the editor's own READMEs.
for kind in unix windows; do
  mkdir -p "$work/$kind/ValheimWorldEditor/WorldEditorDrawnWorlds"
  unzip -q "$drawn" plugins/WorldEditorDrawnWorlds.dll README.txt -d "$work/$kind/ValheimWorldEditor/WorldEditorDrawnWorlds"
done
sed -i 's/$/\r/' "$work/windows/ValheimWorldEditor/WorldEditorDrawnWorlds/README.txt"

# Every package is there and none holds the mod yet, before any is changed: a refusal leaves them all as they were.
# grep without -q reads the whole listing, so the lister never stops on a closed pipe (pipefail would take that as no
# match).
holds() { grep '^ValheimWorldEditor/WorldEditorDrawnWorlds/' > /dev/null; }
linux="$dist/ValheimWorldEditor-v$number-linux-x64.tar.gz"
zips=("$dist/ValheimWorldEditor-v$number-win-x64.zip" "$dist/ValheimWorldEditor-v$number"-macos-*.zip)
for package in "${zips[@]}" "$linux"; do
  [ -f "$package" ] || { echo "No $package: run tools/release.sh first." >&2; exit 1; }
done
gunzip -c "$linux" > "$work/linux.tar"
for package in "${zips[@]}"; do
  if unzip -Z1 "$package" | holds; then echo "$package already holds WorldEditorDrawnWorlds." >&2; exit 1; fi
done
if tar -tf "$work/linux.tar" | holds; then echo "$linux already holds WorldEditorDrawnWorlds." >&2; exit 1; fi

for package in "${zips[@]}"; do
  case "$package" in *-win-x64.zip) kind=windows ;; *) kind=unix ;; esac
  (cd "$work/$kind" && zip -qr "$package" ValheimWorldEditor/WorldEditorDrawnWorlds)
done
tar -C "$work/unix" -rf "$work/linux.tar" ValheimWorldEditor/WorldEditorDrawnWorlds
gzip -c "$work/linux.tar" > "$linux"
echo "WorldEditorDrawnWorlds $number put into the editor's packages."
