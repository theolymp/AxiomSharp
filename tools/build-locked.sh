#!/usr/bin/env bash
# Serialized build (+ optional test run) for parallel workers sharing one working tree.
#   tools/build-locked.sh <project.csproj> [test-filter|-]
# Builds the project (and its dependencies) under a global lock; with a second argument also runs its
# tests ("-" = all tests of the project). Prints only errors, CS15xx doc warnings and test summaries.
set -euo pipefail
cd "$(dirname "$0")/.."
PROJECT="${1:?usage: tools/build-locked.sh <project.csproj> [test-filter|-]}"
LOCK="${TMPDIR:-/tmp}/axiomsharp-docs-build.lock"   # same lock as tools/docs/build-docs-tests.sh
exec 9>"$LOCK"
flock 9
dotnet build "$PROJECT" -v q -nologo -nodeReuse:false 9>&- 2>&1 | grep -E " error |warning CS15|rror\(s\)" | sed -E 's/ \[.*//' | sort -u
if [[ $# -gt 1 ]]; then
  if [[ "$2" == "-" ]]; then FILTER=(); else FILTER=(--filter "$2"); fi
  timeout 900 dotnet test "$PROJECT" --no-build -v q "${FILTER[@]}" --logger "console;verbosity=normal" 9>&- 2>&1 \
    | grep -E "Passed!|Failed!|Total tests:|^\s+(Passed|Failed|Skipped):|^\s+Failed [A-Z]|Assert|Expected|Actual|Exception:" | head -60
fi
