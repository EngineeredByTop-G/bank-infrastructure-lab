#!/usr/bin/env bash
# Build a new source tree without touching the user's index, history or run data.
set -euo pipefail
root=$(mktemp -d)
mkdir "$root/source"
if git rev-parse --git-dir >/dev/null 2>&1; then
  export GIT_INDEX_FILE="$root/index"
  git -c core.autocrlf=false add --all -- .
  git checkout-index --all --prefix="$root/source/"
  unset GIT_INDEX_FILE
else
  echo 'Run in the original Git workspace.' >&2
  exit 1
fi
echo "$root/source"
cd "$root/source"
make doctor bootstrap verify sanitize recompute
