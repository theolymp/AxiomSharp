#!/usr/bin/env bash
# Serialized build (+ optional test run) for parallel workers sharing one working tree.
#   tools/build-locked.sh <project.csproj> [test-filter|-] [extra dotnet build args...]
# Builds the project (and its dependencies) under a global lock; with a second argument also runs its
# tests ("-" = all tests of the project). Prints only errors, CS15xx doc warnings and test summaries.
# Environment: AXIOM_LOCK (lock file, default /tmp/axiomsharp-docs-build.lock),
#              AXIOM_NODE_REUSE=1 (shared compiler server and node reuse: faster, but the lock may stay held by them),
#              DevTfm=net10.0 (also passed to the test run as -f net10.0).
set -euo pipefail
cd "$(dirname "$0")/.."
PROJECT="${1:?usage: tools/build-locked.sh <project.csproj> [test-filter|-] [dotnet build args]}"
LOCK="${AXIOM_LOCK:-/tmp/axiomsharp-docs-build.lock}"   # same lock as tools/docs/build-docs-tests.sh
exec 9>"$LOCK"
flock 9
if [[ "${AXIOM_NODE_REUSE:-}" == "1" ]]; then NODE=(-nodeReuse:true); else NODE=(-nodeReuse:false); fi
dotnet build "$PROJECT" -v q -nologo "${NODE[@]}" "${@:3}" 9>&- 2>&1 | grep -E " error |warning CS15|rror\(s\)" | sed -E 's/ \[.*//' | sort -u
if [[ $# -gt 1 ]]; then
  if [[ "$2" == "-" ]]; then FILTER=(); else FILTER=(--filter "$2"); fi
  FW=(); if [[ "${DevTfm:-}" == "net10.0" ]]; then FW=(-f net10.0); fi
  timeout 900 dotnet test "$PROJECT" --no-build -v q "${FW[@]}" "${FILTER[@]}" --logger "console;verbosity=normal" 9>&- 2>&1 \
    | grep -E "Passed!|Failed!|Total tests:|^\s+(Passed|Failed|Skipped):|^\s+Failed [A-Z]|Assert|Expected|Actual|Exception:" | head -60
fi
