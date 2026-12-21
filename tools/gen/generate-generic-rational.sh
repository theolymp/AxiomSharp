#!/usr/bin/env bash
# Generates src/AxiomSharp.Core/NumberSystems/Rational{OfT,OfTNumTDen}.cs from tools/gen/RationalGeneric.template.cs.
# Rational<TNum, TDen> keeps the //@2 lines, Rational<T> (TNum = TDen = T) the //@1 lines.
set -euo pipefail
cd "$(dirname "$0")/../.."
T=tools/gen/RationalGeneric.template.cs
OUT=src/AxiomSharp.Core/NumberSystems
sed -e '/\/\/@1$/d' -e 's|[[:space:]]*//@2$||' "$T" > "$OUT/RationalOfTNumTDen.cs"
sed -e '/\/\/@2$/d' -e 's|[[:space:]]*//@1$||' \
    -e 's/Rational<TNum, TDen>/Rational<T>/g' -e 's/\bTNum\b/T/g' -e 's/\bTDen\b/T/g' \
    -e 's/IRational<Rational<T>, T, T>/IRational<Rational<T>, T, T>/' "$T" > "$OUT/RationalOfT.cs"
