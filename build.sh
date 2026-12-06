#!/usr/bin/env bash
# Publishes single-file, self-contained builds for Windows and Linux into ./publish and opens the folder.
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

for rid in "${rids[@]}"; do
  echo "==> $rid"
  rm -rf "$out/$rid"
  dotnet publish BeatRecorder/BeatRecorder.csproj \
    -c Release -r "$rid" \
    -p:PublishSingleFile=true -p:DebugType=None -p:DebugSymbols=false \
    -p:EnableWindowsTargeting=true \
    -o "$out/$rid"
done

# Native SkiaSharp symbols get copied along and weigh 100 MB
find "$out" -name "*.pdb" -delete

echo "Done: $out"
if [[ $open == 1 ]]; then
  xdg-open "$out" >/dev/null 2>&1 || echo "xdg-open failed, open $out manually"
fi
