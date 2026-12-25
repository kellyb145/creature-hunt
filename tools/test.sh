#!/usr/bin/env bash
# Runs the tests on this PC and prints a short result. Usage: tools/test.sh [name filter]
set -euo pipefail
root="$(cd "$(dirname "$0")/.." && pwd -W 2>/dev/null || pwd)"
unity="${UNITY:-/c/Program Files/Unity/Hub/Editor/6000.3.30f1/Editor/Unity.exe}"
mkdir -p "$root/build"
rm -f "$root/build/tests.xml"
args=(-batchmode -projectPath "$root/unity/CreatureHunt" -buildTarget iOS -runTests -testPlatform EditMode
      -testResults "$root/build/tests.xml" -logFile "$root/build/tests.log")
if [ $# -gt 0 ]; then args+=(-testFilter "$1"); fi
code=0
"$unity" "${args[@]}" 2>/dev/null || code=$?
if [ ! -f "$root/build/tests.xml" ]; then
  echo "The tests did not run (Unity exit code $code). Compile errors:"
  grep -E 'error CS' "$root/build/tests.log" | sort -u | head -20 || tail -20 "$root/build/tests.log"
  exit 1
fi
python - "$root/build/tests.xml" <<'PY'
import sys, xml.etree.ElementTree as ET
r = ET.parse(sys.argv[1]).getroot()
for c in r.iter("test-case"):
    if c.get("result") != "Passed":
        m = c.find("./failure/message")
        print("SKIPPED" if c.get("result") == "Skipped" else "FAILED", c.get("fullname"), "-", (m.text or "").strip()[:300] if m is not None else c.get("result"))
print(f'{r.get("passed")} passed, {r.get("failed")} failed, {r.get("total")} total')
PY
exit "$code"
