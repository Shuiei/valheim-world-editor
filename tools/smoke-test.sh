#!/usr/bin/env bash
# Starts a packaged editor the way a player does (the program file from the release package) and
# checks it really works, through its test driver: it starts, loads SPIRV-Cross (spirv), takes the
# game's data from the tests' copies beside the world (CI has no Valheim, without which no world
# opens), opens the test world, opens an area in the 3D editor, draws frames with no OpenGL error, and Claude's
# server answers what the editor shows (the packages leave out the parts of ASP.NET Core it does not use). CI runs it on the Linux package (under Xvfb,
# with Mesa's software OpenGL); tools/smoke-test.ps1 does the same with the Windows one.
# Given the folder with the packages, the editor then also updates itself with its own package, while it runs.
# Usage: tools/smoke-test.sh <program file> <world folder> [folder with the packages]
set -euo pipefail
prog=$(realpath "${1:?program file}")
world=$(realpath "${2:?world folder}")
data=$(dirname "$world")
packages=${3:+$(realpath "$3")}
home=$(mktemp -d); trap 'rm -rf "$home"' EXIT

# Claude's connection on, on a port of its own (not the usual 5731: the user's editor may have it).
port=$((20000 + RANDOM % 20000)); pass="smoke-$RANDOM-$RANDOM"
mkdir -p "$home/.local/share/ValheimWorldEditor"
printf '{"ClaudeConnect":true,"ClaudePort":%s,"ClaudeToken":"%s"}' "$port" "$pass" > "$home/.local/share/ValheimWorldEditor/settings.json"
ask_claudes_server() {
  curl -sS --max-time 60 --retry 30 --retry-delay 1 --retry-connrefused "http://127.0.0.1:$port/mcp" \
    -H "Authorization: Bearer $pass" -H 'Content-Type: application/json' -H 'Accept: application/json, text/event-stream' \
    -d '{"jsonrpc":"2.0","id":1,"method":"tools/call","params":{"name":"editor_state","arguments":{}}}' > "$home/claude.txt" 2>&1 || true
}

# A home of its own: no settings, worlds or game look of this computer's (plain colours then).
out=$( { printf 'spirv\ngamedata %s\nworld %s\narea 0 0 1\nwait 2000\nstate\n' "$data" "$world"; ask_claudes_server; echo quit; } \
  | HOME="$home" XDG_DATA_HOME="$home/.local/share" XDG_CONFIG_HOME="$home/.config" timeout 180 "$prog" --driver 2>&1 ) || true
printf '%s\n' "$out" | grep '^@@' | cut -c1-200
# When it fails: what the app said besides the driver, and its log (which says how it draws).
show_why() {
  echo "--- the app's other output:"; printf '%s\n' "$out" | grep -v '^@@' | tail -40
  echo "--- its log:"; tail -40 "$home/.local/share/ValheimWorldEditor/ValheimWorldEditor.log" 2>/dev/null || echo "(none)"
}

# The driver's answers: it got ready, said no error, and its last state shows the 3D editor drawing
# frames with no OpenGL error. The state is one line of JSON; its few numbers are read with sed.
answers=$(printf '%s\n' "$out" | grep '^@@ ' || true)
fail() { echo "smoke test: $1"; show_why; exit 1; }
grep -qx '@@ ready' <<< "$answers" || fail "the editor never got ready"
err=$(grep -m1 '^@@ error' <<< "$answers" || true)
[[ -z $err ]] || fail "$err"
state=$(grep '^@@ ok ' <<< "$answers" | tail -1)
[[ -n $state ]] || fail "no answer from the editor"
field() { sed -nE "s/.*\"$1\":(\"([^\"]*)\"|([0-9]+)).*/\\2\\3/p" <<< "$state"; }
page=$(field page); frames=$(field frames); gl=$(field glErrors); objects=$(field objects)
problems=()
grep -q '"result"' "$home/claude.txt" || problems+=("Claude's server answered: $(head -c 300 "$home/claude.txt")")
[[ $page == editor ]] || problems+=("page is '$page', not the 3D editor")
(( ${frames:-0} > 0 )) || problems+=("no frame drawn")
(( ${gl:-0} == 0 )) || problems+=("$gl OpenGL error(s)")
if (( ${#problems[@]} )); then
  joined=$(printf '; %s' "${problems[@]}")
  fail "${joined:2}"
fi
if [[ -n $packages ]]; then
  folder=$(dirname "$prog")
  echo "the user's" > "$folder/addons/mine.txt"
  before=$(stat -c %i "$prog")
  out=$(printf 'update %s\nquit\n' "$packages" | HOME="$home" XDG_DATA_HOME="$home/.local/share" XDG_CONFIG_HOME="$home/.config" timeout 180 "$prog" --driver 2>&1) || true
  grep -q '^@@ ok updated ' <<< "$out" || { printf '%s\n' "$out" | tail -20; fail "the editor did not update itself"; }
  [[ $(stat -c %i "$prog") != "$before" ]] || fail "the update left the old program in place"
  [[ -f $folder/addons/mine.txt ]] || fail "the update removed a file of the user's"
  "$prog" --version | grep -qx '[0-9.]*' || fail "the program put in place does not start"
  echo "smoke test: the editor updated itself"
fi
echo "smoke test: ok ($frames frames, ${objects:-0} objects, no OpenGL error, Claude's server answers)"
