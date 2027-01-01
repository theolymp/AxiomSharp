# Performance

All numbers on this page were measured with the benchmark suite in `benchmarks/AxiomSharp.Benchmarks`
(BenchmarkDotNet 0.15.8 with separate `--inProcess` runs per target framework, `ShortRun` job, x64 under WSL2). Short runs have error bars of
10–30 %; treat small differences as noise.

```bash
dotnet run -c Release -f net10.0 --project benchmarks/AxiomSharp.Benchmarks -- --filter '*' \
  --runtimes net10.0 net11.0 --memory --disasm
```

The suite uses BenchmarkDotNet 0.16 (a preview: 0.15 did not know `net11.0` and needed one in-process run per
target framework). `--runtimes` runs every benchmark out of process once per runtime, so the table shows
net10.0 and net11.0 next to each other with a ratio column. `--memory` adds allocations per operation,
`--disasm` adds the native code size and writes the JIT assembly of each benchmark to
`BenchmarkDotNet.Artifacts/results/*-asm.md`, which shows whether generic code over a value type was
specialised (static abstract calls inlined) or goes through shared code.

## Rational arithmetic

`Rational` keeps numerator and denominator in lowest terms. While both fit a machine word
($|p|, q \le 2^{63}-1$) they are stored as two `long` and no `BigInteger` exists; otherwise the value
holds a reference to two `BigInteger`, and a result that fits again goes back into the words. A value
takes 24 bytes. The arithmetic takes three paths:

1. **Below $2^{31}$**: cross products and their sums stay in `long`.
2. **Words**: products are formed with `Math.BigMul` or in `Int128`; the overflow of a result is read off
   its upper half, no exception is involved.
3. **Beyond the words**: `BigInteger`, with algorithms that keep intermediates small.

Word-sized fractions are reduced with a 64-bit Euclidean GCD.

Addition reduces via the gcd of the denominators. With $g = \gcd(b, d)$:

$$
\frac{a}{b} + \frac{c}{d} = \frac{t / g_2}{\frac{b}{g}\cdot\frac{d}{g_2}},\qquad
t = a\frac{d}{g} + c\frac{b}{g},\quad g_2 = \gcd(t, g)
$$

When $g = 1$ – the common case – the result $\frac{ad + cb}{bd}$ is already in lowest terms and no
GCD of the large result is needed. Multiplication cancels crosswise before multiplying,
$\frac{a}{b}\cdot\frac{c}{d} = \frac{(a/g_1)(c/g_2)}{(b/g_2)(d/g_1)}$ with $g_1 = \gcd(a, d)$,
$g_2 = \gcd(c, b)$, so the product is reduced by construction. Comparisons check signs and equal
denominators first and cross-multiply in 128 bits otherwise, without allocating.

Against the previous layout (two `BigInteger` fields, 32 bytes), .NET 10, AMD Threadripper 7960X under
WSL2, best of at least three runs, nanoseconds per operation:

| Operation | Operands | Before | After |
|---|---|---:|---:|
| `+` | parts below $10^3$ | 28 | 11 |
| `*` | parts below $10^3$ | 33 | 18 |
| `<` | parts below $10^3$ | 11 | 4.4 |
| sort | parts below $10^3$ | 206 | 56 |
| `+` | parts near $2^{30}$ (allocated 64 bytes before, now none) | 66 | 31 |
| `*` | parts near $2^{30}$ (allocated 64 bytes before, now none) | 87 | 56 |
| `*` | parts near $2^{62}$ (results beyond the words) | 274 | 159 |
| $64 \times 64$ matrix product | integers | 600 µs | 170 µs |

What became slower: a value beyond 64 bits allocates 48 bytes more, so accumulations just beyond the words
lose up to 15 % in some runs; reading `Numerator` or `Denominator` of a word-sized value constructs the
`BigInteger` (1.3 ns before, 3.5 ns now, and 15 ns with an allocation beyond 32 bits).

The integer path of the matrix product adds $\sum x_t y_t$ in vector lanes when all scaled entries stay
below $2^{31}$: every product is split as $2^{32}h_t + l_t$, so neither lane sum can overflow. For a
$64 \times 64$ integer product it takes 170 µs with AVX-512, 280 µs with AVX2 and 680 µs with all intrinsics
switched off (600 µs before).

Tried and dropped, because they gained nothing or no caller would profit: 128-bit parts in the value
(40 bytes, integer addition ten times slower than with words), binary GCD variants (slower than Euclid),
GCD in eight lanes (up to 2.8 times faster for balanced operands, twice as slow for unbalanced ones, which
matrix reductions mostly are), checked sums and range scans in lanes (about 0.3 ns per element at stake).
AVX-512 IFMA has no public API in .NET 10 or 11.

The first port to `BigInteger` with a word-sized path against the implementation before it, .NET 10, 1024
random values per run:

| Benchmark | Range | Old | New | Speed-up |
|---|---|---:|---:|---:|
| $\sum x_i^2$ (accumulation) | huge | 29.5 s | 0.50 s | 58× |
| $\sum x_i^2$ | medium ($<2^{40}$) | 1.22 s | 33 ms | 37× |
| $\sum x_i^2$ | small ($<10^3$) | 9.5 ms | 0.94 ms | 10× |
| pairwise $+, \times, <$ | medium | 726 µs | 325 µs | 2.2× |
| sort | medium | 743 µs / 1.3 MB | 334 µs / 33 KB | 2.2× / 40× less allocation |

Both implementations produce bit-identical results (400 000 random cases covering all three ranges,
equal denominators and the $2^{62}$ boundary).

### .NET 10 vs. .NET 11

Same code, same machine:

| Benchmark | .NET 10 | .NET 11 |
|---|---:|---:|
| `SumOfSquares` huge | 9.35 ms | 3.51 ms |
| `GenericSum` huge | 145 ms | 73 ms |
| `GenericSum` medium | 12.8 ms | 7.2 ms |
| `PairwiseOps` small | 110 µs | 71 µs |
| `Sort` huge | 1.24 ms | 1.43 ms |

`BigInteger`-heavy accumulation profits most from the .NET 11 runtime (1.8–2.7×); the other benchmarks
differ by less than the measurement noise.

## Number theory

The number-theory module computes in 64/128-bit integers (`Math.BigMul`, `UInt128`, Montgomery
multiplication for large odd moduli) instead of overflowing `long` products:

| Operation | Old | New |
|---|---:|---:|
| `IsPrime`, 100 numbers in $[2^{40}, 2^{62})$ | 1055 ms | 0.011 ms |
| `IsPrime`, $10^5$ numbers in $[2^{30}, 2^{31})$ | 125 ms | 14 ms |
| `PrimePi(10^7)` | 22 ms | 4.4 ms |
| `SieveOfEratosthenes(10^7)` | 26 ms | 14 ms |
| `PrimeFactorization`, semiprime $\approx 10^{18}$ | 751 ms | 0.19 ms |
| `ModPow`, $m = 2^{61}-1$ | wrong results (overflow) | 197 ns per call |

Miller–Rabin is deterministic for all 64-bit inputs (witnesses $2, 3, 5, \dots, 37$).

## Exact algorithms in Core

`CoreAlgorithmBenchmarks.cs` covers the arbitrary-precision functions of `RationalMath`, arithmetic in
$\mathbb{Q}(\sqrt d, i)$ (`AlgebraicNumber`), factorisation and certified roots (`PolynomialRoots`), the
equation and inequality solvers and the expression pipeline (simplify, evaluate, compile, worked
solutions, LaTeX):

```bash
dotnet run -c Release -f net10.0 --project benchmarks/AxiomSharp.Benchmarks -- \
  --filter '*RationalMathBenchmarks*' '*AlgebraicNumberBenchmarks*' '*PolynomialRootsBenchmarks*' \
           '*EquationSolverBenchmarks*' '*InequalitySolverBenchmarks*' '*ExpressionPipelineBenchmarks*' \
  --inProcess --job short
```

Measured on an AMD Ryzen Threadripper 7960X (WSL2, 20 logical cores assigned, shared with other build
jobs), .NET 10.0.15 and .NET 11.0.0, `ShortRun`. The machine was not idle, so rows whose code did not
change still moved by up to ±30 % (the systematic .NET 11 gap is explained in the next section); only the large factors below are
meaningful. All optimisations keep the results **bit-identical**: a program printing about 500 exact
results (all functions at 1–250 digits, factorisations, roots, solver outputs including their steps)
produces the same output before and after.

| Benchmark | .NET 10 before | .NET 10 after | .NET 11 before | .NET 11 after |
|---|---:|---:|---:|---:|
| `RationalMath.Pi`, 30 digits | 3.32 µs | 0.11 µs | 8.03 µs | 0.16 µs |
| `RationalMath.Pi`, 100 digits | 11.9 µs | 0.12 µs | 21.7 µs | 0.17 µs |
| `RationalMath.Ln(7/5)`, 30 digits | 7.45 µs | 3.18 µs | 15.1 µs | 6.11 µs |
| `RationalMath.Ln(7/5)`, 100 digits | 31.4 µs | 11.9 µs | 53.8 µs | 21.2 µs |
| `RationalMath.Sin(7/5)`, 30 digits | 7.63 µs | 3.96 µs | 15.4 µs | 8.26 µs |
| `RationalMath.Sqrt(2)`, 100 digits | 4.25 µs | 2.38 µs | 4.26 µs | 2.39 µs |
| `AlgebraicNumber.Pow(8)` | 14.9 µs | 4.58 µs | 20.5 µs | 4.65 µs |
| `EquationSolver.Solve`, quadratic | 5.17 µs | 3.04 µs | 7.34 µs | 3.05 µs |
| `EquationSolver.Solve`, quartic | 40.7 µs | 23.8 µs | 73.9 µs | 36.2 µs |
| `InequalitySolver`, $(x-1)^2(x+2)(x^2-3) \ge 0$ | 1.04 ms | 0.31 ms | 1.65 ms | 0.61 ms |
| `PolynomialRoots.Factor`, degree 8 | 663 µs | 159 µs | 901 µs | 246 µs |
| `PolynomialRoots.Roots`, degree 8 | 1.48 ms | 0.39 ms | 1.73 ms | 0.52 ms |
| `PolynomialRoots.Factor`, degree 12 | 6.06 ms | 1.44 ms | 6.04 ms | 1.39 ms |
| `PolynomialRoots.Roots`, degree 12 | 7.58 ms | 2.13 ms | 7.81 ms | 2.05 ms |
| `LatexFormatter.Format`, degree-8 polynomial | 1.84 µs | 1.51 µs | 1.80 µs | 1.64 µs |

Allocations fell accordingly, e.g. 1.21 MB → 0.36 MB for the inequality, 1.57 MB → 0.88 MB for the
degree-12 roots, 50 KB → 19 KB for `Ln` at 100 digits.

Unchanged within the noise: `Exp`, `AlgebraicNumber` $+,\times,/$, `Simplify` (≈ 0.15 µs from the
expression cache, ≈ 2.1 µs without it), `Evaluate` (1.3 µs) vs. `Compile().Invoke` (1.3 µs) for a
degree-8 polynomial at $x = 3/7$ – both are dominated by the rational arithmetic itself, so compilation
pays off only by skipping the name lookups –, `EvaluateStepwise` (≈ 28 µs, one LaTeX step per
operation) and 100 `Steps.Add` + `Steps.Section` calls without a recording (≈ 0.3 µs, a single
`AsyncLocal` read each).

What changed:

* **Constants per precision.** $\pi$ (Machin) and $\ln 2$ are cached as fixed-point integers per working
  precision; `Pi`, `Sin`/`Cos` (argument reduction), `Atan` and `Ln` no longer recompute them. The cached
  value is exactly the one that would be computed, so results do not change.
* **Dyadic results without GCD.** Every approximation is $m / 2^k$; it is reduced by stripping common
  trailing zero bits instead of a `BigInteger` GCD.
* **Fraction-free Weierstrass corrections.** With all approximations over a common denominator $D$
  ($z_j = Z_j / D$, $Z_j$ Gaussian integers) and integer coefficients $C_k = L\,m_k$,
  $W_i = H_i / (L D G_i)$ with $H_i = \sum_k C_k Z_i^k D^{n-k}$ and $G_i = \prod_{j\ne i}(Z_i - Z_j)$ –
  one reduction per correction instead of one per complex operation.
* **Disjointness of root disks** is first decided with a conservative floating-point bound; only
  pairs that are close in floating point are compared exactly.
* **Sturm signs in integers.** $\operatorname{sign} P(p/q) = \operatorname{sign} \sum_k (L c_k) p^k q^{n-k}$
  (homogeneous Horner scheme, no GCDs); Sturm sequences are computed once per polynomial.
* **Inequalities:** the 60-digit values of irrational interval endpoints are memoised (sorting and merging
  compare the same endpoints repeatedly), and the per-critical-point reduction of the source polynomials
  is cached per solver run.
* **`EquationSolver.Solve`** no longer passes through `Task.Yield` – the synchronous API used to block on
  a thread-pool hop for every equation.
* `AlgebraicNumber.Pow` skips the multiplication by the initial $1$ and the squaring after the highest
  bit; `LatexFormatter` writes numbers straight into its `StringBuilder`; `LikeTerms` formats each sort
  key once instead of twice per comparison.

## Trigonometric inequalities

`Solve` of one trigonometric function of a linear argument against a constant takes the ends in closed form instead of
searching roots. Median of 21 solves after a warm-up, net10.0, Release, on a loaded 40-thread machine (timings vary with
the load; the allocations do not):

| Condition | Before | After |
|---|---|---|
| `Sin(x) > 3/10` | 24 ms, 3.1 MB | 0.20 ms, 55 KB |
| `Cos(2x) > 1/10` | 14 ms, 5.1 MB | 0.39 ms, 108 KB |
| both joined by `\|` | 22 ms, 11.4 MB | 0.94 ms, 216 KB |
| both joined by `&` | 9 ms, 4.6 MB | 0.85 ms, 233 KB |

## .NET 11: fixed cost per BigInteger operation

The table above showed `RationalMath` and the solvers systematically 1.5–2.5× slower on .NET 11 than on
.NET 10. This was not load noise but a property of the .NET 11.0.0 `BigInteger`: every operator obtains
its result buffer from an internal 512-byte inline buffer that is zero-initialised on each call (up to
2 KB of stack zeroing per operator after inlining), where .NET 10 used an uninitialised `stackalloc`.
Operations on 2–8 limbs cost 1.4–2× as much as on .NET 10, while very large operands are faster thanks to
the new 64-bit limbs. Details, disassembly and a minimal repro are in [.NET 10 and .NET 11](dotnet-10-11.md).
The `net10.0` build of the same code run on the .NET 11 runtime is just as slow, and none of the runtime
knobs (tiered PGO, tiered compilation, ReadyToRun, AVX-512, GC settings) changes the ratio.

Work-arounds, all bit-identical in their results:

* **Limb kernel for the series.** `Exp`, `Ln`, `Sin`/`Cos`, `Atan` and the $\pi$ series run in reusable
  buffers of 64-bit limbs (schoolbook multiply-and-shift, in-place division by small integers,
  two's-complement accumulators) instead of several immutable `BigInteger` operations per term. Products of
  more than 32 limbs (about 600 digits) are delegated to `BigInteger` for its sub-quadratic multiplication.
* **Floating-point filter for polynomial signs.** `Polynomial<Rational>.SignAt` (Sturm sequences, root
  isolation, inequalities) first evaluates in `double` with a running bound $S = \sum_k |c_k||x|^k$; a value
  beyond $16(n+2)\,2^{-53} S$ has the exact sign, otherwise the exact integer Horner scheme decides.
* `Rational.Floor`/`Ceiling`/`Round` no longer use the .NET 11 `DivisionRounding` overload, which was
  about 20 % slower for `BigInteger` than `DivRem` plus a sign correction.

Measured on the same machine (20 logical cores, load 2–7 from other jobs), `ShortRun`, before → after:

| Benchmark | .NET 10 before | .NET 10 after | .NET 11 before | .NET 11 after |
|---|---:|---:|---:|---:|
| `RationalMath.Exp(7/5)`, 30 digits | 2.38 µs | 1.69 µs | 3.78 µs | 1.56 µs |
| `RationalMath.Exp(7/5)`, 100 digits | 7.14 µs | 4.73 µs | 8.74 µs | 4.76 µs |
| `RationalMath.Ln(7/5)`, 30 digits | 3.34 µs | 2.23 µs | 5.98 µs | 2.36 µs |
| `RationalMath.Ln(7/5)`, 100 digits | 12.6 µs | 8.34 µs | 18.4 µs | 7.84 µs |
| `RationalMath.Sin(7/5)`, 30 digits | 4.16 µs | 2.30 µs | 7.58 µs | 2.74 µs |
| `RationalMath.Sin(7/5)`, 100 digits | 11.0 µs | 7.51 µs | 16.3 µs | 7.82 µs |
| `EquationSolver.Solve`, quartic | 26.4 µs | 18.4 µs | 35.3 µs | 21.8 µs |
| `InequalitySolver`, $(x-1)^2(x+2)(x^2-3) \ge 0$ | 307 µs | 242 µs | 606 µs | 400 µs |

Allocations of the series fell by a factor of 10–30 (`Ln` at 100 digits: 19.8 KB → 0.65 KB, `Sin`:
19.1 KB → 1.4 KB). `Pi` (cached), `Sqrt` (Newton on `BigInteger`), `AlgebraicNumber` and the rational
arithmetic benchmarks did not change beyond the noise. Still slower on .NET 11 because they consist of
general `BigInteger` arithmetic on medium-sized values: sorting huge rationals (≈ 1.3×) and small-value
accumulation; conversely, accumulation of huge rationals is 2–2.4× faster on .NET 11.

### Inequality solver: fewer medium-sized `BigInteger` operations

The remaining 1.65× of the inequality solver came from exact work on medium-sized numbers, which is where the
.NET 11.0.0 per-operation cost hurts most. Three changes removed most of that work (exact results unchanged;
approximations, such as $x^{p/q}$ to a given number of digits, stay within their stated error bound but may differ in
the last bit):

* **Separating root formulas instead of deep bisection.** To match an irrational critical point with one of the
  solution formulas of its factor (e.g. $\pm\sqrt 3$), every isolating interval used to be bisected down to a width of
  $10^{-25}$ first: about 85 Sturm counts at dyadic endpoints with up to 85-bit denominators. Now the real formulas are
  evaluated once (60 digits, the same memoised values that later order the interval endpoints) and the interval is
  bisected only until exactly one formula value lies in it with a margin $\delta = 10^{-40}\max(1, |v|)$ and no other
  value lies within $\delta$ of it. The isolating interval from the root bound usually separates the formulas already,
  so no bisection is needed at all.
* **Rational powers by one integer root.** `RationalMath.Pow(x, p/q)` with $|p| \le 64$ computes $\sqrt[q]{x^p}$ (exact
  power, one integer $q$-th root with the usual absolute error below $2^{-\text{bits}}$) instead of
  $\exp(\tfrac pq \ln x)$; this is how $\sqrt 3 = 3^{1/2}$ in the root formulas is evaluated.
* **Polynomial arithmetic without copies.** `Polynomial<T>` builds coefficient arrays directly (no LINQ
  enumeration plus a second copy per operation), skips the coefficient division for monic divisors, scales every Sturm
  remainder by $1/|\mathrm{lc}|$ (a positive constant does not change any sign or count, and the next division needs
  no coefficient division) and keeps the remainders of Euclid's gcd monic.

Measured on the same machine (load 4–20 from other jobs), `ShortRun`, before → after:

| Benchmark | .NET 10 before | .NET 10 after | .NET 11 before | .NET 11 after |
|---|---:|---:|---:|---:|
| `InequalitySolver`, $(x-1)^2(x+2)(x^2-3) \ge 0$ | 243 µs | 63 µs | 396 µs | 75 µs |
| `InequalitySolver`, $\frac{x+1}{x-2} \le 0$ | 15.3 µs | 12.0 µs | 21.6 µs | 12.6 µs |
| `InequalitySolver`, $\lvert 2x - 3 \rvert < 5$ | 47.0 µs | 37.4 µs | 58.0 µs | 40.2 µs |

Allocations fell from 217 KB to 95 KB for the polynomial inequality. The .NET 11 gap of this benchmark shrank from
1.65× to about 1.2×; what remains is mostly the construction of the worked solution (expression trees, LaTeX and text
of the steps), not `BigInteger` arithmetic.

## Fewer temporaries

Allocated bytes of one call, measured after warm-up on net10.0. The results are unchanged, and tests hold upper bounds.

| Call | Before | After | How |
|---|---:|---:|---|
| Lorenz trajectory to $t = 5$, `double` | 1.20 MB | 578 KB | stage buffers reused |
| `Fft.Transform`, 1024 real samples | 37.0 KB | 16.4 KB | temporaries pooled |
| `Fft.Transform`, 1000 real samples (Bluestein) | 81 KB | 16 KB | temporaries pooled |
| `Hilbert.Envelope`, 1024 samples | 70 KB | 25 KB | inverse in place |
| `ShortTimeFourier`, 8192 samples, frame 256 | 544 KB | 140 KB | each frame in place |
| its inverse | 474 KB | 71 KB | each frame in place |
| `Dft.Exact`, 16 values | 350 KB | 5.4 KB | one sum of roots of unity per value |
| `Solve`, 50 by 50, `double` | 21.6 KB | 1.2 KB | pooled working array |
| `Inverse`, 50 by 50, `double` | 60 KB | 20 KB | pooled working array |
| Dijkstra, grid of 900 vertices | 206 KB | 125 KB | collections sized at once |
| breadth-first search, same grid | 73 KB | 37 KB | edges walked without boxing |
| Prim, same grid | 162 KB | 58 KB | edges walked without boxing |

`TensorPrimitives` already carries the hot `double` loops (convolution, resampling, meters, block programs, matrix
products). What remains are recurrences, where each value needs the one before, and complex arithmetic, which has no
vector form there.

## Performance notes for production use

* **Steps are free when nothing records.** The `Steps.Add`, `Steps.AddFormula` and `Steps.AddValue` overloads for interpolated
  strings do not evaluate the interpolation holes (no `ToString` of expressions, no LaTeX) unless a `Steps.Capture` or
  `Steps.Record` scope is active. Only inside such a scope is the text built.
* **Discard what you do not need.** Inside a recording, `Steps.Suppress()` pauses it for a helper whose inner steps would only
  clutter the derivation; the helper then also skips building them. Prefer it to `Steps.Record()` when the recorded steps are never read.
* **Solve without steps in production.** `Problem.Solve(new SolverOptions { RecordSteps = false })` returns the same solutions
  and status without building the worked steps. Measured with `quick Solver` (net10.0, minimum of 25 runs): quadratic 0.067 to
  0.050 ms, cubic 0.132 to 0.104 ms, sum and product system 0.244 to 0.172 ms; allocations drop by 2 to 21 percent.
* **Compile repeated evaluations.** `Compile(x, y)` turns an expression into a delegate once; calling `Evaluate` on the tree in a
  loop walks it every time.
* **Use a fixed type where exactness is not needed.** `Compile<double>(x)` evaluates in floating point, `InvokeBlock`
  whole blocks at once; see [Compiled functions](compiled-functions.md) for measured times.
* **Variable tests do not build sets.** `ContainsVariable(name)` and `DependsOn(name)` stop at the first match, whereas
  `GetVariables()` builds a set for the whole tree.
* **Hash codes are cached.** The structural hash of an expression node is computed once, so expressions are cheap keys of a
  `Dictionary` or `HashSet` and repeated `Simplify()` calls on the same node do not re-hash it.
* **Parallel helpers report failures.** The methods of `ParallelExpressionProcessor` process all items and then throw one
  `AggregateException` with the failures instead of printing them to the console.

## Trimming and NativeAOT

The library projects under `src/` set `IsAotCompatible` and `IsTrimmable`, so the trim and AOT analyzers check every build.
Only the meta-package (`AxiomSharp`), `AxiomSharp.Analyzers` and `AxiomSharp.Generators` opt out, because they are packaging
and Roslyn components rather than runtime libraries.

`Quantity<T>` (in `AxiomSharp.Units`) converts between `T` and `Rational` with type tests on the built-in number types
(`double`, `float`, `decimal`, `Half`, the integer types, `Int128`, `UInt128`, `BigInteger`, `Rational`, `Real`) instead of
reflection on `INumber<T>`, so `Units`, `Calculus` and `Physics` are trimmable and NativeAOT-compatible too. Other
`INumber<T>` implementations convert integer values only, by reflection when the runtime allows dynamic code.

The other libraries have no trim or AOT warnings.

`tools/aot/probe.sh` checks this with a real NativeAOT publish (CI job "NativeAOT probe"): the app in `tools/aot/probe` uses
`Core`, `SignalProcessing`, `Streaming`, `Realtime` and `Audio`, is published for linux-x64 and net10.0 with invariant globalization and
every trim warning listed (`TrimmerSingleWarn=false`), and checks its results. The script fails on an IL warning, a wrong
result, a missing native binary or a binary above 4 900 000 bytes.

The probe also compiles three classes written by [`ToCSharp`](compiled-functions.md#c-source) and compares them with the
interpreter, which is what compiled functions use without a JIT compiler. All results are equal bit by bit. Measured on an
AMD Ryzen Threadripper 7960X, AlmaLinux 10.2 under WSL2, ILCompiler 10.0.15, blocks of 4096 samples, best of 20 runs, on a
machine that was running other builds:

| Program | Type | Interpreter | Exported code |
|---|---|---|---|
| Butterworth low-pass of order 4 (`Process`) | `double` | 36.5 ns per sample | 5.0 ns per sample |
| `sin`, `exp`, `tanh`, `sqrt` in one function | `double` | 56 ns per value | 20 ns per value |
| recursion with `tanh` in the feedback | `float` | 36 ns per sample | 24 ns per sample |

The whole probe binary is 4.9 MB (4 900 024 bytes, without the separate symbol file).

A NativeAOT project must set the framework so that `TargetFramework` and `TargetFrameworks` do not mix: when a
`Directory.Build.props` sets `TargetFrameworks` and the project file sets only `TargetFramework`, publishing skips the
native compilation without a message and produces an ordinary application. Clear `TargetFrameworks` in the project file.

Measured and rejected: `Op.Apply` in `ParabolicEquations` with `TensorPrimitives.Multiply` and `MultiplyAdd` took 33.1 ms against
30.4 ms for the loop (`ParabolicBenchmarks.Linear`, 400 cells, 200 steps, net10.0, minimum of 25 runs). The solve time is spent elsewhere,
so the loop stays.

## Guidelines

* Stay in `Rational` as long as possible and convert with `ToDouble()` at the end.
* For `double` spans use `System.Numerics.Tensors.TensorPrimitives` instead of hand-written
  `Vector<T>` loops (as `Units.PerformanceOptimization.ConvertBatch` does).
