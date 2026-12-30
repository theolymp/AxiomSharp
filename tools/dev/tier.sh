#!/usr/bin/env bash
# Tiered dev loop. Defaults of the normal build and of CI are untouched; every switch below is opt-in.
#
#   tools/dev/tier.sh t0 <TestProjectDir> [filter]   Tier 0, fastest: tests only, no build (project already built, net10.0).
#   tools/dev/tier.sh t1 <TestProjectDir> [filter]   Tier 1, inner loop: net10.0 only, without the analyzers (the source
#                                                    generator stays on), no style analysis, no XML docs, own artifacts
#                                                    tree ~/.axiom-art/<name>; runs the tests without OwnSymbolTests
#                                                    unless a filter is given. AXIOM_SLOWEST=<n> also lists the n
#                                                    longest tests (wall time, from a trx log).
#   tools/dev/tier.sh t2                             Tier 2, before a commit or merge: the full solution with analyzers on
#                                                    both frameworks, then net10.0 tests, net11.0 tests and DocFX
#                                                    concurrently (separate artifacts trees), then check-latex and
#                                                    check-anchors. Prints Passed/Failed and the DocFX warning count.
#                                                    AXIOM_SKIP_DOCFX=1 stops after the tests.
#
# <name> (artifacts tree, log folder) defaults to the current git branch name; override with AXIOM_TIER_NAME=<x>.
# Example: tools/dev/tier.sh t1 tests/AxiomSharp.Control.Tests 'FullyQualifiedName~Routh'
set -uo pipefail
cd "$(dirname "$0")/../.."
MODE="${1:?usage: tier.sh t0|t1 <TestProjectDir> [filter] | t2}"
NAME="${AXIOM_TIER_NAME:-$(git rev-parse --abbrev-ref HEAD | tr '/' '-')}"
ART="$HOME/.axiom-art/$NAME"
LOGS="$ART/logs"; mkdir -p "$LOGS"

proj() { local d="${1%/}"; echo "$d/$(basename "$d").csproj"; }
slowest() {   # <trx file> <count>: the longest tests by wall time, "seconds  name"
  [[ -f "$1" ]] || return 0
  grep -oE '<UnitTestResult [^>]*>' "$1" \
    | sed -nE 's/.* testName="([^"]*)".* duration="([0-9]+):([0-9]+):([0-9.]+)".*/\2 \3 \4 \1/p' \
    | awk '{ t = $1 * 3600 + $2 * 60 + $3; $1 = $2 = $3 = ""; sub(/^ +/, ""); printf "%9.2f  %s\n", t, $0 }' \
    | sort -rn | head -"$2"
}
summary() { grep -E "Passed!|Failed!|^\s+Failed [A-Z]|error CS" | sort -u | head -${2:-40}; }

case "$MODE" in
  t0)
    P="$(proj "${2:?test project dir}")"; F="${3:-}"
    FILTER=(); [[ -n "$F" ]] && FILTER=(--filter "$F")
    dotnet test "$P" --no-build --no-restore -f net10.0 -v q "${FILTER[@]}" 2>&1 | summary ;;
  t1)
    P="$(proj "${2:?test project dir}")"; F="${3:-}"
    if [[ -n "$F" ]]; then FILTER=(--filter "$F"); else FILTER=(--filter "FullyQualifiedName!~OwnSymbolTests"); fi
    OPTS=(-p:DevTfm=net10.0 -p:AxiomNoAnalyzers=true -p:AxiomFast=true -p:AxiomArtifacts="$ART")
    dotnet build "$P" -v q -nologo "${OPTS[@]}" 2>&1 | grep -E " error |rror\(s\)" | sed -E 's/ \[.*//' | sort -u
    built=${PIPESTATUS[0]}
    # without this check the tests would run the previous build and report success
    [[ $built == 0 ]] || { echo "BUILD FAILED, tests not run"; exit "$built"; }
    LOG=(); TRX="$LOGS/$(basename "${2%/}").trx"
    if [[ -n "${AXIOM_SLOWEST:-}" ]]; then rm -f "$TRX"; LOG=(--logger "trx;LogFileName=$TRX"); fi
    dotnet test "$P" --no-build -v q "${OPTS[@]}" -f net10.0 "${FILTER[@]}" "${LOG[@]}" 2>&1 | summary
    if [[ -n "${AXIOM_SLOWEST:-}" ]]; then slowest "$TRX" "$AXIOM_SLOWEST"; fi ;;
  t2)
    A10="$ART/net10"; A11="$ART/net11"; AD="$ART/docfx"
    echo "== build solution (analyzers on, net10.0 + net11.0)"
    dotnet build AxiomSharp.slnx -v q -nologo -nodeReuse:false 2>&1 | grep -E " error |warning AXS|rror\(s\)" | sed -E 's/ \[.*//' | sort -u
    built=${PIPESTATUS[0]}
    [[ $built == 0 ]] || { echo "BUILD FAILED, tests not run"; exit "$built"; }
    echo "== net10 tests, net11 tests, docfx (concurrent)"
    ( dotnet test AxiomSharp.slnx --no-build -f net10.0 -v q > "$LOGS/net10.full.log" 2>&1; grep -E "Passed!|Failed!" "$LOGS/net10.full.log" > "$LOGS/net10.log" ) &
    ( dotnet test AxiomSharp.slnx --no-build -f net11.0 -v q > "$LOGS/net11.full.log" 2>&1; grep -E "Passed!|Failed!" "$LOGS/net11.full.log" > "$LOGS/net11.log" ) &
    [[ "${AXIOM_SKIP_DOCFX:-}" == "1" ]] || ( for p in Analyzers Generators; do   # DocFX loads both from the output of its own tree
        dotnet build "src/AxiomSharp.$p/AxiomSharp.$p.csproj" -c Release -v q -nologo -nodeReuse:false -p:AxiomArtifacts="$AD" > /dev/null 2>&1; done
      AxiomArtifacts="$AD" MSBUILDDISABLENODEREUSE=1 dotnet docfx docfx.json --warningsAsErrors > "$LOGS/docfx.log" 2>&1 ) &
    wait
    for t in net10 net11; do
      pass=$(grep -oE "Passed: +[0-9]+" "$LOGS/$t.log" | awk '{s+=$2} END{print s+0}')
      fail=$(grep -oE "Failed: +[0-9]+" "$LOGS/$t.log" | awk '{s+=$2} END{print s+0}')
      echo "$t: Passed $pass, Failed $fail"
      # an aborted test host reports neither Passed! nor Failed!; its reason is only in the full log
      grep -E "\[FAIL\]|[Aa]borted|[Cc]rashed|Could not connect|Unhandled exception" "$LOGS/$t.full.log" | sort -u | head -10
    done
    [[ "${AXIOM_SKIP_DOCFX:-}" == "1" ]] && exit 0
    echo "docfx: $(grep -ciE 'warning' "$LOGS/docfx.log") warning lines"
    echo "== check-latex / check-anchors / check-abbreviations"
    node tools/docs/check-abbreviations.mjs 2>&1 | tail -5
    node tools/docs/check-latex.mjs 2>&1 | tail -3
    node tools/docs/check-anchors.mjs 2>&1 | tail -3 ;;
  *) echo "unknown mode $MODE"; exit 2 ;;
esac
