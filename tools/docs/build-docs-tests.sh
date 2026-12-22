#!/usr/bin/env bash
# Builds (and optionally tests) the executable documentation project under a global lock,
# so parallel writers don't clobber shared obj/ folders.
#   tools/docs/build-docs-tests.sh                 # build only
#   tools/docs/build-docs-tests.sh 'FullyQualifiedName~Statistics'   # build + run filtered tests; further args go to dotnet build
# Environment: AXIOM_LOCK, AXIOM_NODE_REUSE=1, DevTfm (see tools/build-locked.sh)
set -euo pipefail
cd "$(dirname "$0")/../.."
LOCK="${AXIOM_LOCK:-/tmp/axiomsharp-docs-build.lock}"
exec 9>"$LOCK"
flock 9
if [[ "${AXIOM_NODE_REUSE:-}" == "1" ]]; then NODE=(-nodeReuse:true); else NODE=(-nodeReuse:false); fi
dotnet build tests/AxiomSharp.Docs.Tests/AxiomSharp.Docs.Tests.csproj -v q -nologo "${NODE[@]}" "${@:2}" 9>&- 2>&1 \
  | grep -E " error |warning CS15|rror\(s\)" | sed -E 's/ \[.*//' | sort -u
if [[ $# -gt 0 ]]; then
  FW=(); if [[ "${DevTfm:-}" == "net10.0" ]]; then FW=(-f net10.0); fi
  dotnet test tests/AxiomSharp.Docs.Tests/AxiomSharp.Docs.Tests.csproj --no-build -v q "${FW[@]}" --filter "$1" 9>&- 2>&1 \
    | grep -E "Passed!|Failed!|^\s+Failed |Assert|Expected|Actual" | head -40
fi
