#!/usr/bin/env bash
# Puts the DrawnWorlds mod into the editor's packages, so whoever downloads the editor has the mod drawn worlds need in
# the game: ValheimWorldEditor/DrawnWorlds/ (plugins/DrawnWorlds.dll and README.txt, what DrawnWorlds-<number>.zip
# holds). Run after tools/release.sh and tools/thunderstore.sh, before tools/sign-windows.sh (which signs it there too).
# DrawnWorlds-<number>.zip stays on the release page as well, for a server.
# Usage: tools/bundle-drawn.sh <dist>   (needs unzip, zip, tar and gzip)
set -euo pipefail
dist=$(realpath "${1:?the folder with the packages}")
repo=$(cd "$(dirname "$0")/.." && pwd)
number=$(tr -d '[:space:]' < "$repo/VERSION")
drawn="$dist/DrawnWorlds-$number.zip"
[ -f "$drawn" ] || { echo "No $drawn: run tools/thunderstore.sh first." >&2; exit 1; }
work=$(mktemp -d); trap 'rm -rf "$work"' EXIT
# One copy per kind of system: Windows readers get Windows line ends, as the editor's own READMEs.
for kind in unix windows; do
  mkdir -p "$work/$kind/ValheimWorldEditor/DrawnWorlds"
  unzip -q "$drawn" plugins/DrawnWorlds.dll README.txt -d "$work/$kind/ValheimWorldEditor/DrawnWorlds"
done
sed -i 's/$/\r/' "$work/windows/ValheimWorldEditor/DrawnWorlds/README.txt"

holds() { echo "$1 already holds DrawnWorlds." >&2; exit 1; }
for package in "$dist/ValheimWorldEditor-v$number-win-x64.zip" "$dist/ValheimWorldEditor-v$number"-macos-*.zip; do
  [ -f "$package" ] || { echo "No $package: run tools/release.sh first." >&2; exit 1; }
  if unzip -Z1 "$package" | grep -q '^ValheimWorldEditor/DrawnWorlds/'; then holds "$package"; fi
  case "$package" in *-win-x64.zip) kind=windows ;; *) kind=unix ;; esac
  (cd "$work/$kind" && zip -qr "$package" ValheimWorldEditor/DrawnWorlds)
done

linux="$dist/ValheimWorldEditor-v$number-linux-x64.tar.gz"
[ -f "$linux" ] || { echo "No $linux: run tools/release.sh first." >&2; exit 1; }
gunzip -c "$linux" > "$work/linux.tar"
if tar -tf "$work/linux.tar" | grep -q '^ValheimWorldEditor/DrawnWorlds/'; then holds "$linux"; fi
tar -C "$work/unix" -rf "$work/linux.tar" ValheimWorldEditor/DrawnWorlds
gzip -c "$work/linux.tar" > "$linux"
echo "DrawnWorlds $number put into the editor's packages."
