# Changelog

All notable changes to AxiomSharp are listed here, newest first. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/); versions follow [Semantic Versioning](https://semver.org/)
with a pre-release suffix while the API is still settling. Every change that reaches a release goes into
**Unreleased** in the same commit that makes it; a release renames that section to the version and date.

## [Unreleased]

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

[Unreleased]: https://github.com/theolymp/AxiomSharp/compare/v0.1.0-alpha.4...HEAD
[0.1.0-alpha.4]: https://github.com/theolymp/AxiomSharp/compare/v0.1.0-alpha.3...v0.1.0-alpha.4
[0.1.0-alpha.3]: https://github.com/theolymp/AxiomSharp/releases/tag/v0.1.0-alpha.3
