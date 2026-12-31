# .NET 10 and .NET 11

All libraries and tests multi-target **`net10.0`** (LTS, C# 14) and **`net11.0`** (STS, C# 15); samples
and tools target `net10.0` only. The SDK is pinned to 11.0.100 in `global.json` because only SDK 11 can
build `net11.0`.

```xml
<!-- Directory.Build.props -->
<TargetFrameworks>net10.0;net11.0</TargetFrameworks>
```

## Rules for shared code

* Shared code must compile as **C# 14** – the `net10.0` build uses it. C# 15 features need a guard.
* APIs that only exist in .NET 11 are used behind `#if NET11_0_OR_GREATER` with an equivalent fallback,
  and **only where they make a measurable or semantic difference**. Both paths are covered by the
  tests, which run on both target frameworks.

## Where .NET 11 is used

Only for the generic `System.Numerics.Complex<T>`, which exists from .NET 11 on: conversions with `ComplexOf<T>`, the
witness `ApproxComplexField<T>` and matrices over it. There are no speed-only paths. `Rational.Floor`, `Ceiling` and `Round` used
`IBinaryInteger<T>.DivRem(a, b, DivisionRounding.Floor)` on .NET 11; for `BigInteger` that generic path
measured about 20 % slower (≈ 150 ns vs. ≈ 125 ns for a 160-bit by 72-bit division) than the truncating
`BigInteger.DivRem` plus a sign correction, so both targets now use the latter.

The API surface of .NET 10 and .NET 11 was compared by reflection (`BigInteger`, `Math`, `Int128`,
`Vector128/256/512`, `MemoryExtensions`, `Enumerable`, …). Most other additions (span `Min`/`Max`, `Log10`
on integer types, generic `System.Numerics.Complex<T>` (IEEE components only; the exact `ComplexOf<T>` converts to it), `Random.NextInteger<T>`) do not speed up this library:
LINQ `Min`/`Max` on arrays is already vectorized since .NET 8. Code is therefore not branched for them.

## Runtime differences that matter

* **Large `BigInteger` values are faster on .NET 11.** The new implementation stores 64-bit limbs
  (`nuint[]` instead of `uint[]`); multiplication and division of numbers with dozens of limbs run up to
  2.5× faster, and accumulating huge rationals (`SumOfSquares`, `GenericSum`) gains 2–2.4×.
* **Small `BigInteger` operations are slower on .NET 11** – see the next section. This made the
  arbitrary-precision functions of `RationalMath` 1.5–2× slower than on .NET 10 until their series were
  moved to a limb kernel (see [Performance](performance.md)).
* The JIT removes more bounds checks (for example in `while (span.Length >= N) { …; span = span[N..]; }`
  loops); `Int128` multiplication/division is about 2.5× faster.

### Known regression: fixed cost per `BigInteger` operation (.NET 11.0.0)

Every arithmetic operator of the .NET 11 `BigInteger` obtains its result buffer from an internal
`RentedBuffer`: a `ref struct` with a 64-limb inline array (512 bytes) and an `nuint[]` field for the
pooled fallback. Because the struct contains a GC reference it is zero-initialised, and after inlining
several of them share one frame. The optimised (Tier 1) code of `BigInteger.op_Multiply` on x64 starts with

```text
sub      rsp, 0x868
...                              ; zero 0x840 bytes of stack in 48-byte steps
G_M000_IG41:
       vmovdqa  xmmword ptr [rbp+rax-0x30], xmm8
       vmovdqa  xmmword ptr [rbp+rax-0x20], xmm8
       vmovdqa  xmmword ptr [rbp+rax-0x10], xmm8
       add      rax, 48
       jne      SHORT G_M000_IG41
...                              ; and later `rentedBuffer = default`: another 512 bytes, 8 at a time
G_M000_IG10:
       mov      qword ptr [rsi+r8], rdi
       sub      r8, 8
       jne      SHORT G_M000_IG10
```

(.NET 10 used `stackalloc uint[64]` in an assembly compiled with `SkipLocalsInit`, i.e. no zeroing.)
The cost is per operation, independent of the operand size, so it dominates for values of 2–8 limbs.
Minimal repro: a console app (`net10.0;net11.0`) that fills an array with 256 random 400-bit `BigInteger`
values and times `v[i] + v[i - 1]`, `v[i] / (2 * i + 1)`, `2 * v[i]` or `v[i] >> 37` in a loop of a few million
iterations, run with `dotnet run -c Release -f net10.0` and `-f net11.0`.

Measured on the benchmark machine (best of 9 runs, ns per operation):

| Operation | .NET 10.0.15 | .NET 11.0.0 |
|---|---:|---:|
| 64-bit + 64-bit | 19 | 40 |
| 64-bit × 64-bit | 25 | 34 |
| 128-bit `DivRem` | 106 | 190 |
| 400-bit + 400-bit | 22 | 39 |
| 400-bit ÷ small `int` | 67 | 96 |
| 400-bit × small `int` | 21 | 32 |
| 2048-bit × 2048-bit | 2586 | 1574 |
| 2048-bit `DivRem` | 8434 | 3254 |

Checked and ruled out: the runtime knobs `TieredPGO`, `TieredCompilation`, `ReadyToRun`, `TC_QuickJitForLoops`,
AVX-512/AVX2 and guarded devirtualization change both runtimes alike; GC pauses are below 1 % of the run
time on both (workstation GC, DATAS is not involved); running the `net10.0` build of the same code on the
.NET 11 runtime reproduces the slowdown, so it is not caused by the C# 15 compiler or `#if` code.

Work-arounds in this library: the power series of `RationalMath` (`Exp`, `Ln`, `Sin`/`Cos`, `Atan`, and the
`π` series) run in an internal fixed-point limb kernel and no longer call `BigInteger` per term, and polynomial
signs in Sturm sequences are decided by a certified `double` filter first. The inequality solver avoids most of its
medium-sized `BigInteger` work: root formulas are matched to isolating intervals without bisecting them to
$10^{-25}$, rational powers $x^{p/q}$ use one integer root instead of $\exp(\tfrac pq \ln x)$, and the polynomial
arithmetic no longer copies coefficient arrays; $(x-1)^2(x+2)(x^2-3) \ge 0$ went from 243 µs / 396 µs to
63 µs / 75 µs (.NET 10 / .NET 11), so the gap shrank from 1.65× to about 1.2× (details in
[Performance](performance.md)). Code that does general rational arithmetic on medium-sized values (sorting huge
rationals) still pays the per-operation cost on .NET 11.

### `Rational<Integer>` kernels (generic numeric foundation)

`Rational<Integer>` calls `IntegerRationalKernel` for add, multiply, divide and compare: operands below $2^{31}$
run in plain `long` arithmetic, below $2^{62}$ in `Int128`, everything else takes the general path (the same
techniques as `Rational`). `Integer` is 16 bytes (a `long` plus one reference that holds the boxed `BigInteger`
only for values outside the `long` range). Measured with `GenericRationalBenchmarks` (1024 operations on values
below 1000, `--inProcess`, mean time relative to `Rational`; compare is given as full class run / compare run alone):

| | .NET 10 add / mul / compare | .NET 11 add / mul / compare |
|---|---|---|
| `Rational<Integer>` before the kernels | 5.2 / 4.8 / 3.4 | not measured |
| `Rational<Integer>` | 0.57 / 0.65 / 1.16 (alone 1.20) | 0.83 / 1.29 / 3.36 (alone 1.10) |
| `Rational<long>` | 0.47 / 0.70 / 0.63 | 0.56 / 0.76 / 0.58 |

Findings: the kernels must be `NoInlining` (inlined into callers they made .NET 11 copy the large `Integer`
operands through zero-initialised stack slots); the generic code reaches them with `(Integer)(object)x`, which the
JIT elides for struct instantiations. On .NET 11 the compare still depends on JIT/PGO state: alone it is 1.10 times
`Rational`, inside the full benchmark class 3.4 times (the `BigInteger` instantiation shows the same effect there,
so it is partly a harness artefact); making `CompareTo` itself `NoInlining` did not change that.

The ratios above were measured against `Rational` with `BigInteger` fields. `Rational` has since moved its
word-sized parts into two `long` (see [performance](performance.md#rational-arithmetic)), so the same
operations of the generic type compare less favourably now; the kernels themselves use the Euclidean GCD too.

On .NET 11.0.0 the words also matter because no `BigInteger` is created for word-sized values at all; values
beyond the words allocate 48 bytes more on both runtimes.

## Behaviour changes to know about

* **`double` → `decimal` is exact on .NET 11.** `(decimal)123.45678901` yields
  `123.45678900999999427767761517` instead of the 15-digit rounded `123.45678901`. Tests that passed
  `double` literals to `decimal` parameters were changed to parse decimal text.
* BenchmarkDotNet 0.15 did not know the `net11.0` moniker; the suite now uses 0.16 (preview), where
  `--runtimes net10.0 net11.0` benchmarks both runtimes out of process in one run. The tables below were
  measured earlier with separate `--inProcess` runs.
