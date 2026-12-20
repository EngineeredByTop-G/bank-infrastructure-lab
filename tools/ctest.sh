#!/usr/bin/env bash
set -euo pipefail
# CTest escapes spaces in command paths. Export only assertions and totals.
ctest --test-dir .build -V | tee /dev/stderr | grep -E '^[0-9]+: PASS |^[0-9]+% tests passed|^Total Test time' > "$1/ctest.txt"
grep -q 'PASS F12' "$1/ctest.txt"
grep -q 'PASS seeds 1901..2000' "$1/ctest.txt"
