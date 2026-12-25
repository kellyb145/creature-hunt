#!/usr/bin/env bash
# The game in a made-up room on this PC. Usage:
#   tools/pretend.sh         make the program if any code is newer, and start it
#   tools/pretend.sh shots   a robot plays a round in each room and saves pictures to build/pretend/shots
#   tools/pretend.sh shots hints   only one part of that: rooms, hints, mouse, controls, screens or gallery
#   tools/pretend.sh memory  how much new memory a hunt makes in each frame, in a program of its own with Unity's counters
# Keys: right mouse button looks about, W A S D walk, left click is a finger, 1 to 6 change the room, T loses tracking, C turns the camera off.
set -euo pipefail
root="$(cd "$(dirname "$0")/.." && pwd -W 2>/dev/null || pwd)"
unity="${UNITY:-/c/Program Files/Unity/Hub/Editor/6000.3.30f1/Editor/Unity.exe}"
out="$root/build/pretend"
if [ "${1:-}" = memory ]; then out="$root/build/pretend-measure"; export CREATURE_HUNT_MEASURE=1; else unset CREATURE_HUNT_MEASURE; fi
exe="$out/CreatureHuntPretend.exe"
stamp="$out/built.stamp"
log="$root/build/pretend.log"
project="$root/unity/CreatureHunt"
mkdir -p "$out"

case "${1:-}" in ''|shots|memory) ;; *) echo "Usage: tools/pretend.sh [shots [part] | memory]" >&2; exit 2;; esac

# The generated scene and the project settings are left out: every build writes them again.
if [ ! -f "$exe" ] || [ ! -f "$stamp" ] || [ -n "$(find "$project/Assets" "$project/Packages" \
    -path '*/CreatureHunt/Scenes' -prune -o -type f -newer "$stamp" -print -quit)" ]; then
  echo "Making the program. The first time takes several minutes."
  rm -f "$stamp"
  touch "$out/started"
  "$unity" -batchmode -quit -projectPath "$project" -buildTarget Win64 \
    -executeMethod CreatureHunt.Editor.BuildPretend.Build -logFile "$log" >/dev/null 2>&1 \
    || { grep -E 'error CS|Exception:|^Error' "$log" | sort -u | head -20 >&2 || true; echo "STOPPED: the build failed. See build/pretend.log." >&2; exit 1; }
  mv -f "$out/started" "$stamp"
fi

# The shape of an iPad's screen.
window=(-screen-fullscreen 0 -screen-width 1080 -screen-height 810 -logFile "$out/player.log")
if [ "${1:-}" = shots ]; then
  part=()
  if [ -n "${2:-}" ]; then part=(-only "$2"); else rm -f "$out"/shots/*.png; fi
  code=0
  "$exe" "${window[@]}" -shots "$out/shots" ${part[@]+"${part[@]}"} >/dev/null || code=$?
  grep -E '^SHOTS|Exception' "$out/player.log" || true
  echo "$(ls "$out/shots" 2>/dev/null | wc -l) pictures in build/pretend/shots"
  exit "$code"
fi
if [ "${1:-}" = memory ]; then
  code=0
  "$exe" "${window[@]}" -shots "$out/shots" -only memory >/dev/null || code=$?
  grep -E '^SHOTS|Exception' "$out/player.log" || true
  exit "$code"
fi
"$exe" "${window[@]}" >/dev/null
