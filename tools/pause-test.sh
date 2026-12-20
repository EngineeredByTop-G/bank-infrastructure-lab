#!/usr/bin/env bash
set -euo pipefail
log=$(mktemp)
trap 'rm -f "$log"' EXIT
PAUSE=1 dotnet bin/Release/net10.0/Portfolio.dll story > "$log" 2>&1 &
job=$!
for ((n=0;n<900;n++)); do
  if grep -q 'Resume with touch' "$log"; then break;fi
  if ! kill -0 "$job" 2>/dev/null; then cat "$log";exit 1;fi
  sleep .1
done
marker=$(awk '/^Inspect .*Resume with touch/{print $6}' "$log")
if ! [[ "$marker" =~ ^runs/[0-9]+T[0-9]+-[a-f0-9]+/resume.ready$ ]];then
  cat "$log"; kill -TERM "$job" 2>/dev/null || true;exit 1
fi
dir=$(dirname "$marker")
test ! -e "$dir/resume"
grep -q 'PENDING_SYNC' "$dir/paused.json"
touch "$marker"
if ! wait "$job";then cat "$log";exit 1;fi
cat "$log"
test -s "$dir/resume/ordered.csv"
grep -q 'ELIGIBLE' "$dir/story.md"
echo 'PASS manual pause marker and receiver output coexist'
