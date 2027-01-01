#!/usr/bin/env bash
# Publishes tools/aot/probe with NativeAOT for linux-x64 and runs it (docs/articles/performance.md). Fails on an IL
# (trimming or AOT) warning, a missing native binary, wrong output, or a binary above the size limit.
# Needs the SDK of global.json, clang and the zlib development files.
# "tools/aot/probe.sh write" rewrites the exported sources in tools/aot/probe/Generated.
set -euo pipefail
root=$(cd "$(dirname "$0")/../.." && pwd)
project=$root/tools/aot/probe/AotProbe.csproj
# measured 4 900 024 bytes (linux-x64, .NET 10 ILCompiler, 2027-01-01) plus about 15 %; the first measurement was 4 278 520,
# the largest part of the growth are the special functions to any number of digits (211 KB)
limit=5600000

out=$(mktemp -d)
trap 'rm -rf "$out"' EXIT
# own artifacts: nothing of an earlier build is reused, and the repository stays clean
properties=(-p:AxiomArtifacts="$out/artifacts" -p:AxiomNoAnalyzers=true)

if [ "${1:-}" = write ]; then
    dotnet run --project "$project" -c Release --disable-build-servers "${properties[@]}" -p:PublishAot=false -- write "$root/tools/aot/probe/Generated"
    exit
fi

dotnet publish "$project" -r linux-x64 -c Release -o "$out/publish" --disable-build-servers "${properties[@]}" 2>&1 | tee "$out/publish.log" |
    grep -E "Generating native code|error|IL[0-9]{4}" || true
grep -q "AotProbe -> $out/publish" "$out/publish.log" || { tail -20 "$out/publish.log"; echo "FAIL: publish failed"; exit 1; }
if grep -E "(warning|error) IL[0-9]{4}" "$out/publish.log" >/dev/null; then
    echo "FAIL: trimming or AOT warnings"; exit 1
fi

binary=$out/publish/AotProbe
# a skipped native step leaves a normal application: managed assembly and runtime next to the host
if ! grep -q "Generating native code" "$out/publish.log" || [ ! -x "$binary" ] || [ -e "$out/publish/AotProbe.dll" ]; then
    echo "FAIL: no native binary"; exit 1
fi

"$binary"
size=$(stat -c %s "$binary")
echo "binary size: $size bytes (limit $limit)"
[ "$size" -le "$limit" ] || { echo "FAIL: binary above the size limit"; exit 1; }
