#!/usr/bin/env bash
# Makes build/CreatureHunt-<commit>.ipa from the current commit: export here, compile on GitHub's cloud Mac, download.
# Usage: tools/build-ipad.sh
set -euo pipefail
cd "$(dirname "$0")/.."
root="$(pwd -W 2>/dev/null || pwd)"
unity="${UNITY:-/c/Program Files/Unity/Hub/Editor/6000.3.30f1/Editor/Unity.exe}"

# GitHub cancels a job after about 15 minutes when it has no free Mac. Such a job has no steps at all.
never_started() {
  [ "$(gh api "repos/{owner}/{repo}/actions/runs/$1/jobs" --jq '[.jobs[].steps | length] | add // 0')" = 0 ]
}

say() { echo "$(date +%T) $*"; }
stop() { echo "STOPPED: $*" >&2; exit 1; }

[ -z "$(git status --porcelain)" ] || stop "there are uncommitted changes. Commit them first."
git fetch -q origin
[ "$(git rev-parse HEAD)" = "$(git rev-parse '@{upstream}')" ] || stop "this commit is not what GitHub has. Push first."

sha="$(git rev-parse --short=7 HEAD)"
tag="build-$sha"
app="build/CreatureHunt-$sha.ipa"
# Somebody may be testing an earlier file, so no file is ever written over.
[ ! -e "$app" ] || stop "$app is there already."
mkdir -p build
rm -rf build/ios build/ios-export.tar.gz

say "Exporting $sha from Unity"
CREATURE_HUNT_SHA="$sha" "$unity" -batchmode -quit -projectPath "$root/unity/CreatureHunt" -buildTarget iOS \
  -executeMethod CreatureHunt.Editor.BuildIos.Export -logFile "$root/build/export.log" 2>/dev/null \
  || { grep -E 'error CS|^BuildFailedException' build/export.log | sort -u >&2 || true; stop "the Unity export failed. See build/export.log."; }

say "Packing"
tar -C build -cf - ios | gzip -1 > build/ios-export.tar.gz

# The export holds Unity's own code, so it goes up as a draft that only the owner can see, and is always removed.
trap 'gh release delete "$tag" --yes >/dev/null 2>&1 || true' EXIT
say "Uploading $(du -h build/ios-export.tar.gz | cut -f1)"
gh release create "$tag" --draft --title "$tag" --notes "Temporary. Removed by tools/build-ipad.sh." build/ios-export.tar.gz >/dev/null

# The newest run for this commit is ours once its number differs from what was there before.
newest_run() {
  gh run list --workflow ios-build.yml --limit 20 --json databaseId,displayTitle \
    --jq "[.[] | select(.displayTitle == \"iPad build $tag\")][0].databaseId // empty" 2>/dev/null || true
}
before="$(newest_run)"
gh workflow run ios-build.yml -f tag="$tag" >/dev/null
run=""
for _ in $(seq 1 30); do
  sleep 3
  run="$(newest_run)"
  [ -n "$run" ] && [ "$run" != "$before" ] && break
  run=""
done
[ -n "$run" ] || stop "GitHub did not start the build."
say "Building on the cloud Mac: $(gh run view "$run" --json url --jq .url)"
for attempt in 1 2 3 4; do
  if gh run watch "$run" --exit-status --interval 15 >/dev/null; then break; fi
  if ! never_started "$run"; then
    gh run view "$run" --log-failed | tail -80 >&2
    stop "the cloud build failed."
  fi
  [ "$attempt" -lt 4 ] || stop "GitHub had no free Mac in $attempt tries. Nothing is wrong with the game. Try again later."
  say "GitHub had no free Mac (try $attempt of 4). Asking again."
  gh run rerun "$run" >/dev/null
  sleep 10
done

rm -rf build/download
gh run download "$run" --name CreatureHunt-ipa --dir build/download
mv -n build/download/CreatureHunt.ipa "$app"
rmdir build/download
say "Done: $app"
