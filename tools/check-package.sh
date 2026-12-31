#!/usr/bin/env bash
# Checks a release package: what must be in it, and what must never be (source code, debug files,
# files extracted from the game, the plugin: it is released on its own). The SDK's zip (tools/sdk.sh) is checked for
# its layout: both builds of the SDK (netstandard2.0 at the root, net10.0 in net10.0/), the bridge API, the samples.
# A translated Help's zip (ValheimWorldEditor-<version>-help-<language>.zip) is checked to be that language's folder and
# nothing else. The editor's packages carry the English Help only, and know every translated one beside them.
# Usage: tools/check-package.sh <package.tar.xz|.zip>   (the editor's: beside the translated Help's zips)
set -euo pipefail
pkg=${1:?package}
if [[ "$(basename "$pkg")" == ValheimWorldEditor.Sdk-*.zip ]]; then
  list=$(unzip -Z1 "$pkg"); fail=0
  for f in ValheimWorldEditor.Sdk.dll ValheimWorldEditor.Sdk.xml net10.0/ValheimWorldEditor.Sdk.dll net10.0/ValheimWorldEditor.Sdk.xml \
    WorldEditorBridge.Api.dll WorldEditorBridge.Api.xml README.md LICENSE samples/ExampleVehicles.WorldEditor/worldeditor.json \
    samples/ExampleVehicles.Bridge/ExampleVehicles.Bridge.csproj; do
    grep -qx "$f" <<<"$list" || { echo "MISSING  $f"; fail=1; }
  done
  bad=$(grep -E '\.pdb$|/obj/|/bin/' <<<"$list" || true)
  if [ -n "$bad" ]; then echo "FORBIDDEN in the SDK:"; echo "$bad" | head -20; fail=1; fi
  [ $fail = 0 ] && echo "ok  $(basename "$pkg") ($(wc -l <<<"$list") entries)"
  exit $fail
fi
if [[ "$(basename "$pkg")" =~ ^ValheimWorldEditor-(v.*)-help-(.+)\.zip$ ]]; then
  version=${BASH_REMATCH[1]} code=${BASH_REMATCH[2]}
  list=$(unzip -Z1 "$pkg"); fail=0
  for f in README.md version.txt map.md; do grep -qxF "$code/$f" <<<"$list" || { echo "MISSING  $code/$f"; fail=1; }; done
  bad=$(grep -vE "^$code/([a-z-]+/)?[A-Za-z0-9-]+\.(md|webp)\$|^$code/version\.txt\$" <<<"$list" || true)
  if [ -n "$bad" ]; then echo "FORBIDDEN in a translated Help:"; echo "$bad" | head -20; fail=1; fi
  said=$(unzip -p "$pkg" "$code/version.txt")
  if [ "v$said" != "$version" ]; then echo "WRONG  version.txt says $said"; fail=1; fi
  [ $fail = 0 ] && echo "ok  $(basename "$pkg") ($(wc -c < "$pkg") bytes, $(wc -l <<<"$list") entries)"
  exit $fail
fi
case "$pkg" in
  *.tar.xz) list=$(tar -tJf "$pkg"); exe=ValheimWorldEditor/ValheimWorldEditor ;;
  *-macos-*.zip) list=$(unzip -Z1 "$pkg"); exe=ValheimWorldEditor/ValheimWorldEditor.app/Contents/MacOS/ValheimWorldEditor ;;
  *.zip) list=$(unzip -Z1 "$pkg"); exe=ValheimWorldEditor/ValheimWorldEditor.exe ;;
  *) echo "unknown package type: $pkg" >&2; exit 2 ;;
esac
fail=0
need() { grep -qx "$1" <<<"$list" || { echo "MISSING  $1"; fail=1; }; }
for f in "$exe" ValheimWorldEditor/README.txt ValheimWorldEditor/addons/README.txt; do need "$f"; done
# macOS: the app's description, icon and signature, and its native libraries beside the program.
if [[ "$pkg" == *-macos-*.zip ]]; then
  app=ValheimWorldEditor/ValheimWorldEditor.app/Contents
  for f in Info.plist Resources/icon.icns _CodeSignature/CodeResources MacOS/libAvaloniaNative.dylib MacOS/libSkiaSharp.dylib \
    MacOS/libHarfBuzzSharp.dylib MacOS/libspirv-cross.dylib; do need "$app/$f"; done
# Windows: the program's native libraries beside it (they are not unpacked at start).
elif [[ "$pkg" == *.zip ]]; then
  for f in av_libglesv2.dll libHarfBuzzSharp.dll libSkiaSharp.dll spirv-cross.dll; do need "ValheimWorldEditor/$f"; done
  # ASP.NET Core's module for IIS: never loaded by the editor, one more native DLL for antivirus heuristics.
  if grep -qx ValheimWorldEditor/aspnetcorev2_inprocess.dll <<<"$list"; then echo "FORBIDDEN  ValheimWorldEditor/aspnetcorev2_inprocess.dll"; fail=1; fi
fi
bad=$(grep -E '\.cs$|\.csproj$|\.pdb$|/obj/|/bin/Release|wwwroot/|^ValheimWorldEditor/(models|maptex|terrain|game-look|plugin|export-game-files)/|heightmap\.frag\.glsl$|\.git/' <<<"$list" || true)
if [ -n "$bad" ]; then echo "FORBIDDEN in the package:"; echo "$bad" | head -20; fail=1; fi
# The Help inside the program: English only, and the size and SHA-256 of every translated one beside the package (a file
# of the release the program does not know could not be downloaded, one it knows that is not there neither).
repo=$(cd "$(dirname "$0")/.." && pwd)
work=$(mktemp -d); trap 'rm -rf "$work"' EXIT
case "$pkg" in
  *.tar.xz) tar -xJOf "$pkg" "$exe" > "$work/program" ;;
  *-macos-*.zip) unzip -p "$pkg" "${exe%/*}/ValheimWorldEditor.dll" > "$work/program" ;;
  *.zip) unzip -p "$pkg" "$exe" > "$work/program" ;;
esac
grep -qaF Docs/README.md "$work/program" || { echo "MISSING  the English Help in the program"; fail=1; }
for page in "$repo"/docs/*/README.md; do
  code=$(basename "$(dirname "$page")")
  if grep -qaF "Docs/$code/" "$work/program"; then echo "FORBIDDEN  the translated Help ($code) in the program"; fail=1; fi
  help=$(basename "$pkg"); help="$(dirname "$pkg")/$(sed -E 's/-(linux|win|macos)-.*//' <<<"$help")-help-$code.zip"
  if [ ! -f "$help" ]; then echo "MISSING  $help"; fail=1; continue; fi
  grep -qaF "$code $(wc -c < "$help") $(sha256sum "$help" | cut -d' ' -f1)" "$work/program" \
    || { echo "WRONG  the program does not know $(basename "$help") as it is"; fail=1; }
done
# The file's own size, not du's: du counts the blocks the file system holds for it, and a file just rewritten
# (tools/bundle-drawn.sh) can hold far more than its size for a while (it read 256 MB for a 150 MB package).
size=$(( ($(wc -c < "$pkg") + 1048575) / 1048576 ))
# 120 MB: the app with the English Help (60 to 80 MB), with room to spare.
if [ "$size" -gt 120 ]; then echo "TOO BIG  ${size} MB"; fail=1; fi
[ $fail = 0 ] && echo "ok  $(basename "$pkg") (${size} MB, $(wc -l <<<"$list") entries)"
exit $fail
