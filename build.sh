#!/usr/bin/env bash
# Publishes single-file, self-contained builds for Windows and Linux into ./publish as BeatRecorder-<version>-<rid>[.exe] and opens the folder.
# Usage: ./build.sh [--win] [--linux] [--no-open]   (no platform flag builds both)
set -euo pipefail

cd "$(dirname "$0")"

open=1
rids=()
for arg in "$@"; do
  case "$arg" in
    --no-open) open=0 ;;
    --win) rids+=(win-x64) ;;
    --linux) rids+=(linux-x64) ;;
    *) echo "Unknown option: $arg" >&2; exit 1 ;;
  esac
done
[[ ${#rids[@]} -eq 0 ]] && rids=(win-x64 linux-x64)

out="$PWD/publish"
version=$(sed -n 's/.*Version = "\([^"]*\)".*/\1/p' BeatRecorder/Program.cs | head -1)
[[ -n "$version" ]] || { echo "Version not found in Program.cs" >&2; exit 1; }

for rid in "${rids[@]}"; do
  echo "==> $rid"
  tmp="$out/.tmp-$rid"
  rm -rf "$tmp"
  # Old versions of this platform's binary only; configs and logs next to them stay
  rm -f "$out"/BeatRecorder-*-"$rid" "$out"/BeatRecorder-*-"$rid".exe
  dotnet publish BeatRecorder/BeatRecorder.csproj \
    -c Release -r "$rid" \
    -p:PublishSingleFile=true -p:DebugType=None -p:DebugSymbols=false \
    -p:EnableWindowsTargeting=true \
    -o "$tmp"
  ext=""
  [[ $rid == win-* ]] && ext=".exe"
  mv -f "$tmp/BeatRecorder$ext" "$out/BeatRecorder-$version-$rid$ext"
  rm -rf "$tmp"
done

echo "Done: $out"
if [[ $open == 1 ]]; then
  xdg-open "$out" >/dev/null 2>&1 || echo "xdg-open failed, open $out manually"
fi
