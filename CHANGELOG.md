# Changelog

All notable changes to AxiomSharp are listed here, newest first. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/); versions follow [Semantic Versioning](https://semver.org/)
with a pre-release suffix while the API is still settling. Every change that reaches a release goes into
**Unreleased** in the same commit that makes it; a release renames that section to the version and date.

## [Unreleased]

## [0.1.0-alpha.5] - 2026-12-22

### Added
- New module `AxiomSharp.SignalProcessing`: `Sequence` (exact convolution and correlation as polynomial products in z^-1, moving average,
  difference, running sum, z-transform bridge), `Signal` (the same on `double` spans), `DigitalFilter` (difference equations over the rationals,
  exact direct form II transposed, impulse and step response with closed forms, poles and zeros, exact squared magnitude as a rational function of cos w),
  `Jury` (exact stability test with conditions and table), `WindowFunctions`, `FirDesign` (windowed-sinc low-, high- and band-pass), `Butterworth`
  (bilinear transform, exact squared magnitude), `Dft` (exact for up to 8 points with cyclotomic numbers), radix-2 `Fft` and `Hilbert`.
- `AxiomSharp.Control`: discrete time (`DiscreteTransferFunction`, `DiscreteStateSpace`, exact Tustin, zero-order hold through the matrix exponential,
  Jury stability, step response by recursion), Ackermann pole placement and observer design, LQR (exact scalar and 2x2, numeric continuous and
  discrete Riccati), `KalmanFilter` with steady-state gain, and `StateSpace.ToTransferMatrix` for multi-input multi-output models.

### Changed
- Worked solutions are free when nothing records: `Steps.Add`, `Steps.AddFormula` and `Steps.AddValue` have interpolated-string-handler overloads
  that do not evaluate the interpolation holes unless a derivation is being recorded (no call-site changes needed).
- Solver helpers whose steps were only discarded (`Condition`, `CertifiedRoots`, `DomainFilter`, `InequalitySolver`) use `Steps.Suppress()` instead of a recording.
- `Expression.ContainsVariable(name)` is a virtual early-exit test that builds no variable set; `DependsOn` uses it.
- The structural hash code of `BinaryExpression`, `NegateExpression` and `FunctionExpression` nodes is computed once per node.
- `SimplificationEngine` caches its priority-sorted rule list; `Median`, `Quantile` and `PercentileRank` sort a copy in place instead of using `OrderBy`.
- `ParallelExpressionProcessor` no longer prints failures to the console and drops or replaces the item: all items are processed and the
  failures are then thrown together as one `AggregateException`.
- Culture-independent `ToLowerInvariant()` in the integral tables; the asynchronous `Matrix` wrappers use `ConfigureAwait(false)`.
- `BooleanAlgebra.MaxTruthTableVariables` is 24 instead of 30: a truth table keeps one assignment per row, so more than $2^{24}$ rows ran out
  of memory; larger inputs now fail at once with an `ArgumentException`.
- Faster graph edge lookup, in-degree, Dijkstra, Kruskal and maximum flow; results and their order are unchanged.
- Faster FFT and direct DFT (twiddle-factor tables, bit-identical results) and faster Quine-McCluskey merging and covering.
- `GraphTheory`: edge index and in-degree counters, Dijkstra with a priority queue, Kruskal and max flow on integer indices; the prime sieve uses a bit set
  with trailing-zero enumeration; exact convolution has a 64-bit integer path for small common denominators; `Control` dense matrix helpers walk flat spans.

## [0.1.0-alpha.4] - 2026-12-21

### Added
- New module `AxiomSharp.Control`: `TransferFunction` (exact cancellation, poles and zeros, series/parallel/feedback algebra,
  step and impulse responses), `Routh` (Routh–Hurwitz test with zero-pivot and zero-row rules, stability range of one symbolic gain),
  `StateSpace` (controllability, observability, transfer function and controllable canonical form),
  frequency response (exact real/imaginary part, magnitude and phase expressions, Bode and Nyquist samples, corner frequencies),
  gain and phase margins from the exact crossover polynomials, the Nyquist criterion count through Routh arrays, and root locus basics
  (asymptotes, centroid, breakaway points, imaginary-axis crossing).

### Fixed
- Collecting the symbols of an expression visits shared sub-expressions once, and `Substitute` by name checks
  for ambiguous names once per call instead of at every level, so large trees that reuse nodes no longer
  take exponential time once two symbols share a name.
- `Routh.StabilityRange` rejects a characteristic that is not a polynomial in `s` instead of differentiating it
  without end.

## [0.1.0-alpha.3] - 2026-12-21

### Added
- `TypstReader` expands `#for` over integer ranges and `#if` with comparisons of constants into terms (the expansion
  is capped).
- `NetworkSort` sorts `Half` (16-bit total-order keys) and `decimal` (with a scalar fallback).

### Changed
- `DefiniteIntegral` handles removable singularities at irrational points of polynomial quotients: roots that cancel
  against the numerator need no split of the interval.

### Documentation
- New articles on generic numerics, the polynomial type, expressions over a coefficient domain and algebraic
  integration; the solver architecture is described in the solving article. They replace the former design notes,
  which are no longer part of the repository or the site.
- The README roadmap lists the open items instead of finished work.

## 0.1.0-alpha.2 - 2026-12-21

### Added
- Algebraic integration: curves of genus 0 are decided completely (`R(x, √(ax²+bx+c))`, Möbius roots), hyperelliptic
  differentials `(A + B·y)/D` on `y² = P(x)` are reduced to an exact part plus a remainder, and the third-kind case
  is decided by a torsion test (point counts modulo primes, Riemann–Roch search). Elementary results are
  verified by differentiation; non-elementary results carry a proof in the API documentation.
- Risch integration: the tangent monomial `tan(u)` works above one exponential or logarithm, and with letters as
  parameters. `∫x·tan x` and `∫tan x / x` are proved non-elementary.
- Binomial differentials `∫xᵐ(a+bxⁿ)ᵖ dx` are decided by Chebyshev's theorem, also with letters for `a` and `b`.
- Root sums over parameters for rational functions (`∫dx/(x³+a)`), and in logarithm and exponential towers.
- `LatexReader` expands user macros (`\newcommand`, `\renewcommand`, `\providecommand`, `\def`,
  `\DeclareMathOperator`); `TypstReader` expands simple `#let` constants and functions.
- The shared `Simplify` folds scalar leaves of arbitrary coefficient rings (`ScalarExpression<R>`), for example
  `3 + 5 = 1` in GF(7).
- `KarnaughMap` accepts one variable; tuples convert to `Vector` up to six components.
- Playground: equation systems in the formula line, an expression-tree viewer, a symbol table and offline use.

### Changed
- `Matrix` is now a thin wrapper around `Matrix<Expression>`; the public API is unchanged. Async members run the
  synchronous code on the thread pool and check cancellation only before they start.
- Typeset output prints a negated product or power without parentheses.

### Fixed
- Eigenvalues of quartic characteristic polynomials are returned complete (Ferrari factors), with eigenvectors.
- Release builds no longer run the tests that need Debug-only attributes.

## 0.1.0-alpha - 2026-12-21

First public release: exact symbolic and numerical mathematics for .NET in 50+ modules (logic and sets, linear
algebra, calculus with a Risch integrator, statistics, number theory, graph theory, optimisation, transforms,
sorting networks, units and more), a worked-solution API, typesetting as LaTeX, Typst and MathML, and a browser
playground. Coverage per topic is tracked in the [scope matrix](docs/articles/scope.md).

[Unreleased]: https://github.com/theolymp/AxiomSharp/compare/v0.1.0-alpha.5...HEAD
[0.1.0-alpha.5]: https://github.com/theolymp/AxiomSharp/compare/v0.1.0-alpha.4...v0.1.0-alpha.5
[0.1.0-alpha.4]: https://github.com/theolymp/AxiomSharp/compare/v0.1.0-alpha.3...v0.1.0-alpha.4
[0.1.0-alpha.3]: https://github.com/theolymp/AxiomSharp/releases/tag/v0.1.0-alpha.3
