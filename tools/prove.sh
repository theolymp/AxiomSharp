#!/usr/bin/env bash
# Proves the specs in tools/prove with DotNetProve (docs/articles/extending.md). Fails if a proof fails or is skipped, or
# if the set of checks and their status differ from tools/prove/expected.txt.
# Needs the .NET 10 SDK, bash and, on the first run, nuget.org. The tool is installed below the user's cache.
set -euo pipefail
version=0.1.32
root=$(cd "$(dirname "$0")/.." && pwd)
tool=${XDG_CACHE_HOME:-$HOME/.cache}/dotnetprove/$version

# Build in a scratch directory with its own global.json: the repository's selects SDK 11, the proofs use SDK 10.
out=$(mktemp -d)
trap 'rm -rf "$out"' EXIT
printf '{ "sdk": { "version": "10.0.100", "rollForward": "latestFeature" } }\n' > "$out/global.json"
cd "$out"
[ -x "$tool/dotnet-prove" ] || dotnet tool install DotNetProve --version "$version" --tool-path "$tool"

failed=0
# The solver gets 2 GB per process: the default gave 384 MB on a machine with 40 cores, too little for the gcd proofs.
# prove <pass> <dotnet-prove arguments>...
prove() {
    local pass=$1
    shift
    rm -rf "$root/tools/prove/obj" "$root/tools/prove/bin"
    dotnet build "$root/tools/prove/Specs.csproj" -c Release -v:q --nologo --disable-build-servers -p:ProofPass="$pass" -o "$out/$pass"
    "$tool/dotnet-prove" "$out/$pass/Specs.dll" --timeout 150 --budget 900000 --solver-memory 2048 "$@" | tee "$out/$pass.log" || failed=1
    sed -nE -e "s/ \(nint [0-9]+\): / /" -e "t next" -e ":next" \
        -e "s/^(ok|FAIL) +([A-Za-z0-9_]+) proved \(the contract is possible.*/$pass \2 contract-only/p; t" \
        -e "s/^(ok|FAIL) +([A-Za-z0-9_]+) proved .*\(conditional.*/$pass \2 conditional/p; t" \
        -e "s/^ok +([A-Za-z0-9_]+) proved \[.*/$pass \1 proved/p; t" \
        -e "s/^ok +([A-Za-z0-9_]+) proved \(software path.*/$pass \1 software-path/p; t" \
        -e "s/^ok +([A-Za-z0-9_]+) fails, as it must.*/$pass \1 refuted-as-expected/p; t" \
        -e "s/^(ok|FAIL) +([A-Za-z0-9_]+) .*/$pass \2 NOT-PROVED/p" "$out/$pass.log" >> "$out/actual.txt"
}

prove plain --require-unconditional
# A pass with a trusted contract: its results are conditional. --only also checks the contracts relied on.
prove modular --only AddSmallValue

if ! diff <(grep -v '^#' "$root/tools/prove/expected.txt" | sort) <(sort "$out/actual.txt"); then
    echo "prove: the checks differ from tools/prove/expected.txt (< expected, > actual)" >&2
    failed=1
fi
exit "$failed"
