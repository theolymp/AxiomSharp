#!/usr/bin/env bash
# Builds (and optionally tests) the executable documentation project under a global lock,
# so parallel writers don't clobber shared obj/ folders.
#   tools/docs/build-docs-tests.sh                 # build only
#   tools/docs/build-docs-tests.sh 'FullyQualifiedName~Statistics'   # build + run filtered tests
set -euo pipefail
cd "$(dirname "$0")/../.."
LOCK="${TMPDIR:-/tmp}/axiomsharp-docs-build.lock"
exec 9>"$LOCK"
flock 9
dotnet build tests/AxiomSharp.Docs.Tests/AxiomSharp.Docs.Tests.csproj -v q -nologo -nodeReuse:false 9>&- 2>&1 \
  | grep -E " error |warning CS15|rror\(s\)" | sed -E 's/ \[.*//' | sort -u
if [[ $# -gt 0 ]]; then
  dotnet test tests/AxiomSharp.Docs.Tests/AxiomSharp.Docs.Tests.csproj --no-build -v q --filter "$1" 9>&- 2>&1 \
    | grep -E "Passed!|Failed!|^\s+Failed |Assert|Expected|Actual" | head -40
fi
