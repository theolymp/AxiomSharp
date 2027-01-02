<div align="center">

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="https://raw.githubusercontent.com/theolymp/AxiomSharp/main/docs/images/logo-dark.svg">
  <img src="https://raw.githubusercontent.com/theolymp/AxiomSharp/main/docs/images/logo.svg" alt="AxiomSharp" width="440">
</picture>

**Exact, symbolic and numerical mathematics for .NET, written as code.**

Engineering mathematics in full breadth, from logic and sets to calculus, transforms and statistics, as an
idiomatic C# library: exact by default, with worked solutions and built-in typography for LaTeX, Typst and MathML.

![.NET 10](https://img.shields.io/badge/.NET-10%20LTS-512BD4)
![.NET 11](https://img.shields.io/badge/.NET-11-512BD4)
![C#](https://img.shields.io/badge/C%23-14-239120)
![License: BSL 1.1](https://img.shields.io/badge/license-BSL%201.1-blue)
![Status: alpha](https://img.shields.io/badge/status-alpha-orange)
[![NuGet](https://img.shields.io/nuget/vpre/AxiomSharp?label=NuGet&logo=nuget)](https://www.nuget.org/packages/AxiomSharp)
[![NuGet downloads](https://img.shields.io/nuget/dt/AxiomSharp?label=downloads&logo=nuget)](https://www.nuget.org/packages/AxiomSharp)
[![CI](https://github.com/theolymp/AxiomSharp/actions/workflows/ci.yml/badge.svg)](https://github.com/theolymp/AxiomSharp/actions/workflows/ci.yml)

[Documentation](https://theolymp.github.io/AxiomSharp/) · [Getting started](https://theolymp.github.io/AxiomSharp/articles/getting-started.html) ·
[Modules](https://theolymp.github.io/AxiomSharp/modules/index.html) · [Papers](https://theolymp.github.io/AxiomSharp/papers/index.html) · [Scope](https://theolymp.github.io/AxiomSharp/articles/scope.html) · [Roadmap](#roadmap) ·
[Playground](https://theolymp.github.io/AxiomSharp/playground/) · [Changelog](https://github.com/theolymp/AxiomSharp/blob/main/CHANGELOG.md) ·
[Discussions](https://github.com/theolymp/AxiomSharp/discussions)

</div>

---

## Why AxiomSharp?

Computer-algebra systems like Mathematica or MATLAB are powerful but live outside your code. AxiomSharp brings that
power **into C#**: typed objects your IDE understands, exact results you can test against, and every step of a
computation available as a worked solution.

* **Exact first.** `1/3 + 1/6` is exactly `1/2`. Roots, π and e stay exact or are computed to any number of digits;
  approximations come with proven error bounds.
* **Symbolic and numeric.** Differentiate, integrate (including the Risch algorithm), solve, simplify, expand and
  transform formulas, or just compute values.
* **Worked solutions.** Algorithms report what they do (`Steps.Capture`), so you get the derivation, not only the
  answer: ideal for teaching, checking and documentation.
* **Typography built in.** LaTeX, Typst and MathML are equal outputs of one notation tree: every expression, matrix, solution set and
  worked solution has `ToLatex()`, `ToTypst()` and `ToMathMl()`. Readers for LaTeX and Typst convert between the formats.
* **Broad and deep.** 39 modules: from Boolean algebra and Gröbner bases to Laplace transforms, ARIMA models,
  simplicial homology and quantum circuits.
* **Modern .NET.** Multi-targets .NET 10 (LTS) and .NET 11, generic math, NuGet packages with SourceLink.

> **Status: alpha.** Every topic of the [mathematical scope](https://theolymp.github.io/AxiomSharp/articles/scope.html) is implemented and tested
> (over 4,800 tests per target framework). Each module page lists its remaining restrictions under *Limitations
> and known issues*. The API may still change before 1.0; every release is described in the [changelog](CHANGELOG.md).

## Quick start

```bash
dotnet add package AxiomSharp --prerelease          # everything (meta-package)
dotnet add package AxiomSharp.Calculus --prerelease # or single modules
```

The packages are on [nuget.org](https://www.nuget.org/packages/AxiomSharp); `--prerelease` is needed while the versions are alphas
([Installation](https://theolymp.github.io/AxiomSharp/articles/installation.html)). To try it without installing anything, open the
[playground](https://theolymp.github.io/AxiomSharp/playground/): it runs AxiomSharp in the browser, with a formula line and C# notebook cells.

Every sample below is compiled and executed as a unit test (`tests/AxiomSharp.Docs.Tests/ReadmeExamples.cs`).

**Exact arithmetic**

<!-- sample: ReadmeExact -->
```csharp
var sum = 1.Over(3) + 1.Over(6);                     // 1/2, exactly, not 0.4999…

// Every syntax gives the same exact value; integers convert implicitly.
Rational third = (Rational)1 / 3;                     // one Rational operand makes / exact
Rational half = third + 1.Over(6);                    // fraction shorthand
Rational parsed = Rational.Parse("1/2");              // from text
// Careful: `Rational r = 1 / 2;` is C# integer division and gives 0.

var big = Rational.Pow(2.Over(3), 100);              // exact 100th power, no overflow
```

**Calculus: symbolic derivatives, antiderivatives and a proof of non-elementarity**

<!-- sample: ReadmeCalculus -->
```csharp
var x = Var.New();

Expression f = Fn.Sin(x) * Fn.Exp(x);   // short for Expression.Sin(x) * Expression.Exp(x)
Expression g = Fn.Atan2(1, x) + Fn.Tanh(x) * Fn.BesselJ(0, x);   // every known function, no names as strings
Expression df = f.Differentiate(x);            // e^x·sin x + e^x·cos x
Expression F = (x * x).Integrate(x);           // x³/3
Expression G = (x * x).Integrate("x");         // by name works too

// The Risch algorithm proves that e^(x²) has no elementary antiderivative.
RischResult gauss = RischIntegration.Integrate(Fn.Exp(x * x), x);   // NotElementary
```

**Solving equations exactly**

<!-- sample: ReadmeSolve -->
```csharp
var x = Var.New();

var result = (x * x - 5 * x + 6).Solve(x);   // x² − 5x + 6 = 0
// result.Solutions: 2 and 3, result.IsExact: true
```

**Worked solutions**

<!-- sample: ReadmeSteps -->
```csharp
var x = Var.New();
var f = Expression.Sqrt(x * x + 9);

// Every algorithm reports its steps while a capture is active.
Solution<Rational> s = Steps.Capture(() => f.EvaluateStepwise(x.Is(4)).Value);
// s.Value == 5; s.Steps holds each step with its formula, e.g. \sqrt{25}
```

**Typography: LaTeX, Typst and MathML**

<!-- sample: ReadmeTypography -->
```csharp
var x = Var.New();
var f = Expression.Sqrt(x + 1) / (2 * x);

string latex = f.ToLatex();       // \frac{\sqrt{x + 1}}{2 x}
string typst = f.ToTypst();       // frac(sqrt(x + 1), 2 x)
string mathml = f.ToMathMl();     // <math …><mfrac>…</mfrac></math>, shown by browsers without JavaScript

// The readers convert between the formats …
string fromTypst = TypstReader.Parse("sum_(k=1)^n k^2").ToLatex();
string fromLatex = LatexReader.Parse(@"\frac{a}{b}").ToTypst();          // frac(a, b)

// … and a worked solution is typeset as a whole.
string report = Steps.Capture(() => f.EvaluateStepwise(x.Is(3))).Steps.ToTypst();
```

**Linear algebra with exact entries**

<!-- sample: ReadmeMatrix -->
```csharp
var a = new Matrix(new Expression[,] { { 2, 1, 1 }, { 1, 3, 2 }, { 1, 0, 0 } });

Expression det = a.Determinant;   // −1
Matrix inverse = a.Inverse;       // exact rational entries
```

**Physical units**

<!-- sample: ReadmeUnits -->
```csharp
var span = Length<double>.FromFeet(100);

double metres = span.Meters;                                          // 30.48
double km = Length<double>.FromMiles(1).As(LengthUnit.Kilometer);    // 1.609344
```

**Number theory with big integers**

<!-- sample: ReadmeNumberTheory -->
```csharp
var n = BigInteger.Parse("1000000016000000063");                 // (10⁹ + 7)(10⁹ + 9)
Dictionary<BigInteger, int> factors = PrimeNumbers.PrimeFactorization(n);
```

More in [Getting started](https://theolymp.github.io/AxiomSharp/articles/getting-started.html) and on every [module page](https://theolymp.github.io/AxiomSharp/modules/index.html).

Where rounded results are enough, `f.Compile<double>(x)` turns an expression into a fast function for single values
and whole blocks: see [Compiled functions](https://theolymp.github.io/AxiomSharp/articles/compiled-functions.html).

## What's inside

| Module | Highlights | NuGet |
|---|---|---|
| [Core](https://theolymp.github.io/AxiomSharp/modules/core.html) | Expression trees, exact `Rational`/`ComplexOf<Rational>`, number fields and cyclotomic numbers, simplification, equation and inequality solving, `RationalMath` to any precision, worked solutions, LaTeX, Typst and MathML | [![AxiomSharp.Core](https://img.shields.io/nuget/vpre/AxiomSharp.Core?label=)](https://www.nuget.org/packages/AxiomSharp.Core) |
| [NumberSystems.Conversion](https://theolymp.github.io/AxiomSharp/modules/number-systems-conversion.html) | Positional systems, Roman numerals, BCD, bit-exact IEEE 754 binary and decimal formats | [![AxiomSharp.NumberSystems.Conversion](https://img.shields.io/nuget/vpre/AxiomSharp.NumberSystems.Conversion?label=)](https://www.nuget.org/packages/AxiomSharp.NumberSystems.Conversion) |
| [Logic](https://theolymp.github.io/AxiomSharp/modules/logic.html) | Propositional and predicate logic, normal forms, Quine–McCluskey, resolution with paramodulation | [![AxiomSharp.Logic](https://img.shields.io/nuget/vpre/AxiomSharp.Logic?label=)](https://www.nuget.org/packages/AxiomSharp.Logic) |
| [Sets](https://theolymp.github.io/AxiomSharp/modules/sets.html) | Set expressions and algebra, structural membership and inclusion, fuzzy sets | [![AxiomSharp.Sets](https://img.shields.io/nuget/vpre/AxiomSharp.Sets?label=)](https://www.nuget.org/packages/AxiomSharp.Sets) |
| [AlgebraicStructures](https://theolymp.github.io/AxiomSharp/modules/algebraic-structures.html) | Groups (Schreier–Sims), rings, finite and number fields, polynomial factorisation (LLL, multivariate, over number fields), Gröbner bases (Buchberger, F4), Lie and Clifford algebras, categories | [![AxiomSharp.AlgebraicStructures](https://img.shields.io/nuget/vpre/AxiomSharp.AlgebraicStructures?label=)](https://www.nuget.org/packages/AxiomSharp.AlgebraicStructures) |
| [Geometry](https://theolymp.github.io/AxiomSharp/modules/geometry.html) | Plane, solid and spherical geometry, exact conics and quadrics, trigonometry, tensors, convex hulls, polygon boolean operations, Delaunay/Voronoi, Bézier and B-spline curves | [![AxiomSharp.Geometry](https://img.shields.io/nuget/vpre/AxiomSharp.Geometry?label=)](https://www.nuget.org/packages/AxiomSharp.Geometry) |
| [LinearAlgebra](https://theolymp.github.io/AxiomSharp/modules/linear-algebra.html) | Symbolic and exact matrices, determinants, exact eigenvalues, singular values and Jordan form, matrix functions, parametric systems | [![AxiomSharp.LinearAlgebra](https://img.shields.io/nuget/vpre/AxiomSharp.LinearAlgebra?label=)](https://www.nuget.org/packages/AxiomSharp.LinearAlgebra) |
| [Calculus](https://theolymp.github.io/AxiomSharp/modules/calculus.html) | Limits, derivatives, integrals (rule-based, Risch, algebraic and elliptic), sums and series, Fourier/Laplace/Z transforms, residues, ODEs and PDEs, vector analysis in any coordinate system | [![AxiomSharp.Calculus](https://img.shields.io/nuget/vpre/AxiomSharp.Calculus?label=)](https://www.nuget.org/packages/AxiomSharp.Calculus) |
| [AdvancedFunctions](https://theolymp.github.io/AxiomSharp/modules/advanced-functions.html) | Gamma, Beta, Bessel (complex order and argument), hypergeometric, elliptic integrals, zeta and more | [![AxiomSharp.AdvancedFunctions](https://img.shields.io/nuget/vpre/AxiomSharp.AdvancedFunctions?label=)](https://www.nuget.org/packages/AxiomSharp.AdvancedFunctions) |
| [Formulas](https://theolymp.github.io/AxiomSharp/modules/formulas.html) | Formula catalogue: areas, volumes, definite and multiple integrals | [![AxiomSharp.Formulas](https://img.shields.io/nuget/vpre/AxiomSharp.Formulas?label=)](https://www.nuget.org/packages/AxiomSharp.Formulas) |
| [Statistics](https://theolymp.github.io/AxiomSharp/modules/statistics.html) | Descriptive statistics, distributions, Markov chains and queues, exact and asymptotic tests, ANOVA, regression, information measures, ARIMA, Bayesian inference | [![AxiomSharp.Statistics](https://img.shields.io/nuget/vpre/AxiomSharp.Statistics?label=)](https://www.nuget.org/packages/AxiomSharp.Statistics) |
| [Combinatorics](https://theolymp.github.io/AxiomSharp/modules/combinatorics.html) | Permutations, combinations, partitions, generating functions, closed forms and recurrences of finite sums, finite and infinite products | [![AxiomSharp.Combinatorics](https://img.shields.io/nuget/vpre/AxiomSharp.Combinatorics?label=)](https://www.nuget.org/packages/AxiomSharp.Combinatorics) |
| [NumericalAnalysis](https://theolymp.github.io/AxiomSharp/modules/numerical-analysis.html) | Root finding, interpolation, quadrature, ODE solvers to arbitrary precision | [![AxiomSharp.NumericalAnalysis](https://img.shields.io/nuget/vpre/AxiomSharp.NumericalAnalysis?label=)](https://www.nuget.org/packages/AxiomSharp.NumericalAnalysis) |
| [Optimization](https://theolymp.github.io/AxiomSharp/modules/optimization.html) | Newton, BFGS, trust region, SQP, barrier methods, exact KKT points, simplex and interior point | [![AxiomSharp.Optimization](https://img.shields.io/nuget/vpre/AxiomSharp.Optimization?label=)](https://www.nuget.org/packages/AxiomSharp.Optimization) |
| [NumberTheory](https://theolymp.github.io/AxiomSharp/modules/number-theory.html) | Primality proofs with certificates (n ∓ 1 and elliptic curves), Pollard, ECM and quadratic sieve, discrete logarithms, CRT, quadratic forms and class groups, Dirichlet characters, p-adic numbers, LLL | [![AxiomSharp.NumberTheory](https://img.shields.io/nuget/vpre/AxiomSharp.NumberTheory?label=)](https://www.nuget.org/packages/AxiomSharp.NumberTheory) |
| [GraphTheory](https://theolymp.github.io/AxiomSharp/modules/graph-theory.html) | Shortest paths, spanning trees, flows, planarity, colourings, blossom matching, centrality, isomorphism, multigraphs, dominators, treewidth, chordal graphs, stable matching, Steiner trees | [![AxiomSharp.GraphTheory](https://img.shields.io/nuget/vpre/AxiomSharp.GraphTheory?label=)](https://www.nuget.org/packages/AxiomSharp.GraphTheory) |
| [FunctionalAnalysis](https://theolymp.github.io/AxiomSharp/modules/functional-analysis.html) | Real and complex function spaces, operators, spectral theorem, certified spectra of integral operators | [![AxiomSharp.FunctionalAnalysis](https://img.shields.io/nuget/vpre/AxiomSharp.FunctionalAnalysis?label=)](https://www.nuget.org/packages/AxiomSharp.FunctionalAnalysis) |
| [Units](https://theolymp.github.io/AxiomSharp/modules/units.html) | Dimension-checked quantities, exact conversions, Buckingham π | [![AxiomSharp.Units](https://img.shields.io/nuget/vpre/AxiomSharp.Units?label=)](https://www.nuget.org/packages/AxiomSharp.Units) |
| [Physics](https://theolymp.github.io/AxiomSharp/modules/physics.html) | Formula catalogue on top of Units, solving for any quantity | [![AxiomSharp.Physics](https://img.shields.io/nuget/vpre/AxiomSharp.Physics?label=)](https://www.nuget.org/packages/AxiomSharp.Physics) |
| [Quantum](https://theolymp.github.io/AxiomSharp/modules/quantum.html) | Exact qubit simulation, gates, density matrices, entanglement, QFT, Grover, Shor, stabilizer codes, Clebsch–Gordan and Wigner symbols | [![AxiomSharp.Quantum](https://img.shields.io/nuget/vpre/AxiomSharp.Quantum?label=)](https://www.nuget.org/packages/AxiomSharp.Quantum) |
| [Control](https://theolymp.github.io/AxiomSharp/modules/control.html) | Transfer functions, Routh–Hurwitz stability with symbolic parameters, dead time, state space, margins, Gramians and norms, model reduction, multirate networks, pole placement, LQR, Kalman filter | [![AxiomSharp.Control](https://img.shields.io/nuget/vpre/AxiomSharp.Control?label=)](https://www.nuget.org/packages/AxiomSharp.Control) |
| [Circuits](https://theolymp.github.io/AxiomSharp/modules/circuits.html) | Exact circuit analysis with numbers or letters: DC, AC, time responses, transfer functions, two-ports; gate delays, hazards, timing, transmission lines; export to Verilog, VHDL and SPICE | [![AxiomSharp.Circuits](https://img.shields.io/nuget/vpre/AxiomSharp.Circuits?label=)](https://www.nuget.org/packages/AxiomSharp.Circuits) |
| [Colour](https://theolymp.github.io/AxiomSharp/modules/color.html) | Colour as exact mathematics: typed sRGB, linear RGB, HSL, HSV, HWB, CMYK, XYZ, Lab, LCh, Oklab, OkLCh and YCbCr with rational matrices, CSS notations, pixel packing and quantisation, mixing, gradients, compositing, contrast, colour differences, block conversion and ICC matrix profiles. |
| [Antennas](https://theolymp.github.io/AxiomSharp/modules/antennas.html) | Antennas as exact mathematics: dipoles, loop and monopole with pattern, directivity, beam width and radiation resistance | [![AxiomSharp.Antennas](https://img.shields.io/nuget/vpre/AxiomSharp.Antennas.svg?label=)](https://www.nuget.org/packages/AxiomSharp.Antennas) |
| [Optics](https://theolymp.github.io/AxiomSharp/modules/optics.html) | Optics as exact mathematics: refraction, lenses and ray transfer matrices with letters, cardinal points, imaging, resonators and Gaussian beams; Fresnel coefficients, thin film stacks, dispersion and prisms | [![AxiomSharp.Optics](https://img.shields.io/nuget/vpre/AxiomSharp.Optics.svg?label=)](https://www.nuget.org/packages/AxiomSharp.Optics) |
| [Finance](https://theolymp.github.io/AxiomSharp/modules/finance.html) | Financing solved exactly for any one quantity (price, down payment, commission, residual value, term, rate, payment), repayment schedules, relations between two quantities, comparison of offers | [![AxiomSharp.Finance](https://img.shields.io/nuget/vpre/AxiomSharp.Finance.svg?label=)](https://www.nuget.org/packages/AxiomSharp.Finance) |
| [Astronomy](https://theolymp.github.io/AxiomSharp/modules/astronomy.html) | Nominal constants and orbits in their plane: exact conics, Kepler and Barker, position after a time | [![AxiomSharp.Astronomy](https://img.shields.io/nuget/vpre/AxiomSharp.Astronomy.svg?label=)](https://www.nuget.org/packages/AxiomSharp.Astronomy) |
| [Earth](https://theolymp.github.io/AxiomSharp/modules/earth.html) | Geodesics on the ellipsoid, map projections with their distortion, UTM, atmosphere layers, water waves, energy balance climate | [![AxiomSharp.Earth](https://img.shields.io/nuget/vpre/AxiomSharp.Earth.svg?label=)](https://www.nuget.org/packages/AxiomSharp.Earth) |
| [Biology](https://theolymp.github.io/AxiomSharp/modules/biology.html) | Sequences and optimal alignments, crosses, pedigrees, small populations | [![AxiomSharp.Biology](https://img.shields.io/nuget/vpre/AxiomSharp.Biology.svg?label=)](https://www.nuget.org/packages/AxiomSharp.Biology) |
| [Languages](https://theolymp.github.io/AxiomSharp/modules/languages.html) | Finite automata and regular expressions, shortest counterexamples, counting words | [![AxiomSharp.Languages](https://img.shields.io/nuget/vpre/AxiomSharp.Languages.svg?label=)](https://www.nuget.org/packages/AxiomSharp.Languages) |
| [Dynamics](https://theolymp.github.io/AxiomSharp/modules/dynamics.html) | Dynamical systems: exact fixed points with completeness, proved classification, nullclines, divergence, first integrals | [![AxiomSharp.Dynamics](https://img.shields.io/nuget/vpre/AxiomSharp.Dynamics.svg?label=)](https://www.nuget.org/packages/AxiomSharp.Dynamics) |
| [Chemistry](https://theolymp.github.io/AxiomSharp/modules/chemistry.html) | Chemistry as exact mathematics: formulas and molar masses, balanced equations and half reactions, oxidation numbers, stoichiometry, acids, titration and solubility, rate laws, thermochemistry and cells | [![AxiomSharp.Chemistry](https://img.shields.io/nuget/vpre/AxiomSharp.Chemistry.svg?label=)](https://www.nuget.org/packages/AxiomSharp.Chemistry) |
| [SignalProcessing](https://theolymp.github.io/AxiomSharp/modules/signal-processing.html) | Exact sequences and convolution, digital filters with Jury stability, FIR, Butterworth, Chebyshev and elliptic design, test signals, multirate processing, sample rate conversion, biquad cascades, block convolution, wavelets, adaptive filters, spectral estimation, exact DFT and FFT, decibel levels, frequency weightings, octave bands, loudness (LUFS), equalisers, crossovers, compressor curves, dither and noise shaping, distortion and room acoustics, fixed-point filters with overflow bounds | [![AxiomSharp.SignalProcessing](https://img.shields.io/nuget/vpre/AxiomSharp.SignalProcessing?label=)](https://www.nuget.org/packages/AxiomSharp.SignalProcessing) |
| [Audio](https://theolymp.github.io/AxiomSharp/modules/audio.html) | Audio buffers with exact rates, WAV and AIFF, editing, real-time effects and effect chains | [![AxiomSharp.Audio](https://img.shields.io/nuget/vpre/AxiomSharp.Audio?label=)](https://www.nuget.org/packages/AxiomSharp.Audio) |
| [Streaming](https://theolymp.github.io/AxiomSharp/modules/streaming.html) | Sample format conversions with defined rounding and saturation, block processor interface | [![AxiomSharp.Streaming](https://img.shields.io/nuget/vpre/AxiomSharp.Streaming?label=)](https://www.nuget.org/packages/AxiomSharp.Streaming) |
| [Realtime](https://theolymp.github.io/AxiomSharp/modules/realtime.html) | Real-time driver with deadline statistics, warm-up, dedicated-thread runner, simulated device | [![AxiomSharp.Realtime](https://img.shields.io/nuget/vpre/AxiomSharp.Realtime?label=)](https://www.nuget.org/packages/AxiomSharp.Realtime) |
| [Topology](https://theolymp.github.io/AxiomSharp/modules/topology.html) | Finite topologies, simplicial and cubical homology, cohomology, triangulated manifolds, Riemannian geometry | [![AxiomSharp.Topology](https://img.shields.io/nuget/vpre/AxiomSharp.Topology?label=)](https://www.nuget.org/packages/AxiomSharp.Topology) |
| [Algorithms](https://theolymp.github.io/AxiomSharp/modules/algorithms.html) | Sorting: vectorised networks, about forty comparison sorts from merge sort to driftsort, radix and fractal sort, smallest and largest values | [![AxiomSharp.Algorithms](https://img.shields.io/nuget/vpre/AxiomSharp.Algorithms?label=)](https://www.nuget.org/packages/AxiomSharp.Algorithms) |
| [Visualization](https://theolymp.github.io/AxiomSharp/modules/visualization.html) | SVG/PNG plots, contours, interactive pages, expression rendering | [![AxiomSharp.Visualization](https://img.shields.io/nuget/vpre/AxiomSharp.Visualization?label=)](https://www.nuget.org/packages/AxiomSharp.Visualization) |

Coverage per topic: [Scope](https://theolymp.github.io/AxiomSharp/articles/scope.html). Every algorithm and method with a link to its documentation:
[Feature Index](https://theolymp.github.io/AxiomSharp/articles/feature-index.html).

<!-- features:begin -->
<details>
<summary>All 1281 algorithms and features by name</summary>

**[Core](https://theolymp.github.io/AxiomSharp/modules/core.html):** Factories of all modules on `Expression`, Arbitrary-precision integer (adaptive 64-bit / BigInteger), Rational over any integer type (checked overflow), Generic exact algorithms (gcd, lcm, power by squaring, dot product), Ring / field / Euclidean-domain witnesses (approximate field), Extended Euclidean algorithm, Bezout coefficients, Modular inverse and modular exponentiation, Prime field GF(p) (finite field, Galois field), Exact rational arithmetic (BigInteger fractions), Continued-fraction approximation of doubles, Compiled floating-point functions, Compiled decimal functions, Compiled recursions (real time), C# source from compiled functions, Parameter ramps, Filters and models in real time, Fraction shorthand and parsing, Rational arithmetic with gcd cross-cancelling, Generic math over rationals (`INumber<T>`), Floor, ceiling, truncation, rounding modes, Mixed-number and decimal-expansion formatting, Zero-initialised struct is a valid zero, Arbitrary-precision elementary functions, Computable real numbers (exact surds, lazy pi and e), Exact surd arithmetic (nested radicals denesting), Real comparison by interval refinement, Proven equality of algebraic numbers, Numeric tower Z to Q to R (generic math), Evaluation with guaranteed accuracy, Exact decision of closed expressions, Exact complex numbers (Gaussian rationals), Generic complex numbers over any field, Roots, roots of unity and functions of complex numbers, Number fields Q[x]/(f) (algebraic extension fields), Cyclotomic numbers (exact roots of unity, Gauss sums), Fixed-point decimals (money arithmetic), Immutable expression trees, Typed members for all known functions, Variables named by their declaration (source generator), Ambient symbol scopes (declare, reuse, shadow), Equal names stay apart, Assumptions in algebra and calculus, Indexed families with symbolic indices, Typst output, MathML output, Reading typed text, Printing with minimal brackets, LaTeX reader, Typst reader, Collect like terms / combine like factors, Expansion (binomial theorem), Rational function cancellation (polynomial gcd), Multivariate polynomial gcd (pseudo-remainder sequence, Gauss lemma), Visitor and rewriter, Rule-based simplification / pattern matching, Linear and quadratic equation solving, Cardano's formula and trigonometric method (cubic), Ferrari's method (quartic, biquadratic), Rational root theorem, RootOf for quintics and higher (Abel-Ruffini), Sums over the roots of a polynomial, Linear systems by Gauss-Jordan elimination, Products, unreached values and roots of squares, Periodic inequalities, Shifted periodic sets, Double paths for many values, Substitution solving of trig, exponential, log equations, Common solver with automatic choice of the method, Global optima of one-variable extremum problems, Systems of linear Diophantine equations, Lambert W function (both real branches) and equations such as $x e^x = c$, Alternating series over conjugate poles, Polylogarithm, Logarithmic equations, Domain of the equation as written, Logarithm next to a linear term, Polynomials in one logarithm with a base, Logarithms of quotients in inequalities and systems, Exact zero test for sums of logarithms, Pluggable solution methods, Mixed transcendental equations (monotonicity proof, secant method), Square-free decomposition (Yun's algorithm), Polynomial factorisation over Q (irreducibility test), Weierstrass / Durand-Kerner root iteration with Gerschgorin bounds, Sturm sequence real-root counting, Exact algebraic numbers in Q(sqrt d, i), Certified real roots, Certified solutions of systems, Inequality solving (<, <=, >, >=, !=), Interval sets and interval arithmetic of unions, Sign chart (sign table) for polynomial and rational inequalities, Equations with step functions and absolute values, Absolute-value inequalities, Square-root inequalities, Inequalities with sin, exp, ln and other functions, Inequalities with area and reciprocal functions, Numerical values stay marked, Arc and area functions solved exactly, Worked solution steps, Domains (intervals, unions, balls, boxes), Domain-aware evaluation, Exact versus approximate overview, Lazy power series (PowerSeries<T>), Retraction down the number tower.

**[NumberSystems.Conversion](https://theolymp.github.io/AxiomSharp/modules/number-systems-conversion.html):** Positional (polyadic) number systems, bases 2-36, Radix conversion by repeated division and multiplication, Binary, octal, hexadecimal conversion, Parsing digit strings in any base, Base change (terminating fractions), Round-trip conversion check, Binary coded decimal (BCD), Packed decimal format, Roman numerals (with vinculum bar), IEEE 754 binary floating-point formats (half, single, double, bfloat16), Correctly rounded floating-point arithmetic, IEEE rounding modes, Fused multiply-add (FMA), Subnormal numbers, signed zeros, infinities, NaN, IEEE remainder, round to integral, convert to integer, Decimal floating-point (decimal32/64/128), Preferred exponent rule, quantize, Decimal rounding and arithmetic, Binary-decimal conversion, BID encoding (binary integer decimal), DPD encoding (densely packed decimal, declets), Exact versus lossy conversions.

**[Logic](https://theolymp.github.io/AxiomSharp/modules/logic.html):** Propositional formulas and connectives, Formula parser (text syntax), Truth tables, Tautology, contradiction, satisfiability, equivalence check, SAT solver (conflict-driven clause learning), De Morgan, distributive, absorption laws, Model enumeration (all satisfying assignments), Boolean simplification (absorption, idempotence, complement), Rewriting with algebraic laws, Canonical DNF / CNF (minterms, maxterms), Negation normal form, DNF/CNF by rewriting, Quine-McCluskey minimisation (Petrick's method, prime implicants), Karnaugh maps (K-map, Gray code), Functional completeness (Sheffer stroke, Nicod function), Predicate logic, quantifiers (forall, exists, bounded), Logic symbols as objects, Finite-structure semantics (model checking), Free variables and capture-avoiding substitution, Prenex normal form, Miniscoping, Skolemisation, Clause form conversion, Robinson unification (most general unifier, occurs check), Resolution theorem prover (given-clause loop, factoring, subsumption), Paramodulation, demodulation, Knuth-Bendix ordering (equational reasoning), Equality axiom encoding.

**[Sets](https://theolymp.github.io/AxiomSharp/modules/sets.html):** Symbolic set expressions, Symmetric difference, Power set, Cartesian product, Cardinality by inclusion-exclusion, Membership and subset decision, Set simplification (identity, absorption, complement laws), Set normalisation (distributive laws, De Morgan), Normalised equivalence and analysis, Set rewrite rule catalogue, Set algebra laws verification, Binary relation properties (equivalence, order relation), Interval arithmetic on sets (exact rational intervals), Fuzzy sets (Zadeh operations), T-norms and t-conorms (Lukasiewicz, product, drastic), Alpha-cut.

**[AlgebraicStructures](https://theolymp.github.io/AxiomSharp/modules/algebraic-structures.html):** Algebraic structure interfaces and axiom verification, Cyclic group Z_n, Dihedral group D_n, Group elements with operators, order of an element, Permutations (cycle notation), Symmetric, alternating, cyclic, dihedral permutation groups, Schreier-Sims algorithm (base and strong generating set, stabiliser chain), Cayley table groups, Subgroup generation and subgroup test, Cosets and Lagrange's theorem, Normal subgroups and quotient groups, Centre and conjugacy classes, Generating set computation, Light's associativity test, Group homomorphism, kernel, image, first isomorphism theorem, Rings and fields (integral domains, zero divisors), Integers modulo n (residue ring), Prime field F_p, Ring elements with operators, Polynomial rings R[x], Karatsuba multiplication, Polynomial division with remainder, Euclid's algorithm for polynomials (extended gcd, Bezout), Square-free decomposition (Yun's algorithm), p-th powers, Rabin irreducibility test over finite fields, Cantor-Zassenhaus factorisation (distinct-degree, equal-degree splitting), Multivariate factorisation over finite fields, Berlekamp-Zassenhaus factorisation with Hensel lifting, Hensel lifting and Mignotte bound, van Hoeij lattice recombination (knapsack factoring), Factorisation over algebraic number fields (Trager's norm method), Resultant by Euclid's algorithm, polynomial and field norm, Modular gcd over number fields (CRT, rational reconstruction), LLL lattice reduction (Lenstra-Lenstra-Lovasz), Multivariate polynomial ring with monomial orders, Multivariate polynomials over any ring, Expressions over a coefficient domain, Gröbner bases over any field, Multivariate gcd and lcm over any field, Multivariate factorisation over finite fields, Multivariate division algorithm, Buchberger / F4 Gröbner bases, Linear systems with letters (fraction-free Bareiss), Multivariate polynomial gcd (Brown's modular algorithm), Multivariate factorisation (evaluation and Hensel lifting), Ideal membership and normal form, Elimination ideals, Elimination, content, weight enumerator in your own variables, Ideal sum, product, intersection, Radical membership (Rabinowitsch trick) and Nullstellensatz test, Zero-dimensional ideals and quotient algebra, Solving polynomial systems (rational univariate representation), Parametric linear algebra (comprehensive case analysis), Galois fields GF(p^n), Conway polynomials, Vector spaces over fields, Row reduction over any field, rank, null space, linear independence, Rank-nullity theorem check, Modules over rings, Homomorphisms of groups, rings, fields, modules, linear maps, Tensor product and universal property, Exterior algebra (Grassmann algebra, wedge product), Symmetric algebra, Clifford algebra (geometric algebra), Tensor algebra T(V) (free associative algebra), Einstein summation convention, Kronecker delta, Levi-Civita symbol, Metric tensor, raising and lowering indices, change of basis, Matrix Lie algebras gl, sl, so, sp, Matrix Lie groups GL, SL, O, SO, Matrix exponential and logarithm with error bounds, Sine, cosine, square root and fractional powers of a matrix, Closed-form matrix exponential e^{At}, Inverse scaling and squaring, Denman-Beavers iteration, Cayley transform, Killing form, Categories, functors, natural transformations, Products and coproducts (universal properties), Monads and Kleisli composition, Adjunctions (unit, counit, triangle identities), Populated categories (Grp, vector spaces), Typed arrows, Sizes and conventions of exact checks, Linear block codes over finite fields, MacWilliams identity and code bounds, Syndrome decoding and Hamming codes, Cyclic and BCH codes, Reed-Solomon codes, Cyclic redundancy checks.

**[Geometry](https://theolymp.github.io/AxiomSharp/modules/geometry.html):** Heron's formula (triangle area), Triangle inequality check, Inradius and circumradius, Right-triangle test (Pythagoras), Pythagorean triple generator (Euclid's formula), Circle, arc, sector, segment, chord, Regular polygon measures, Rectangle, square, trapezoid, Similarity and golden section, Symbolic shapes (variable coordinates), Shoelace formula (Gauss area formula), Barycentric point-in-triangle test, Ray-casting point-in-polygon, Newell's normal / planar polygon in space, Simple-polygon test (segment intersection), Centroid and bounding box, Conic classification (ellipse, parabola, hyperbola, degenerate), Circle, ellipse, parabola, hyperbola in standard form, Tangent line to a conic, Ramanujan ellipse perimeter approximation, Ellipse perimeter by AGM (arithmetic-geometric mean), Principal-axis transformation of a conic, Conic invariants, Descartes' rule of signs for eigenvalue signs, Square-root denesting, Polar line / tangent of a general conic, Plane trigonometry, law of cosines, law of sines, Right-triangle trigonometry, Trigonometric identity residuals, Vector algebra in space (dot, cross, triple product), Vector projection and reflection, Rodrigues' rotation formula, Lines and planes in space, Solids: volume and surface, Spherical trigonometry, Great-circle distance, Napier's analogies / ambiguous case, Quadric surface classification, Principal-axis transformation of a quadric, Quadric invariants and tangent plane, Coordinate transformations, Polar, cylindrical, spherical coordinates, Tensors of any rank, Metric tensor (Euclidean, Minkowski), Christoffel symbols, Riemann, Ricci tensor and scalar curvature, Metrics in your own coordinates, Einstein tensor, Covariant derivative, Exact geometric predicates, Convex hull in the plane, Convex hull in space, Polygon moments, Simplicity and point location, Lattice points and triangulation, Polygon union, intersection, difference, Inversion in a circle, Radical axis and centre, Circle of Apollonius, Delaunay triangulation, Voronoi diagram, Smallest enclosing circle, Diameter and width, Closest pair, Minkowski sum, Hausdorff distance, Bézier curves, B-spline curves.

**[LinearAlgebra](https://theolymp.github.io/AxiomSharp/modules/linear-algebra.html):** Integer matrices over the rationals, Matrix slicing with ranges, Symbolic matrices and vectors, Matrix power by squaring, Gaussian elimination / Gauss-Jordan (RREF), Rouché-Capelli theorem (rank criterion), Null space (kernel) basis, Cramer's rule, Least squares (normal equations), Parametric linear systems (case analysis), Laplace (cofactor) expansion, Berkowitz algorithm, Matrix inverse (Gauss-Jordan, adjugate), Dot, cross and triple product, Coplanarity test, Lines and planes: distances and angles, Plane-plane intersection, projection, reflection, LU decomposition, QR decomposition (Gram-Schmidt), Full orthogonal QR of rank-deficient matrices, Polar decomposition, Eigenvalues of structured symbolic matrices, Cholesky decomposition, Condition number, Power iteration, Faddeev-LeVerrier algorithm, Exact eigenvalues and eigenvectors, Eigenvectors over a number field, Cardano / trigonometric eigenvalues of 3x3 matrices, Diagonalisation (eigendecomposition), Spectral theorem / orthogonal diagonalisation, Sylvester's criterion / definiteness, Principal axis transformation of quadratic forms, Characteristic polynomial, quadratic forms and solution sets in your own variables, Jordan normal form (Jordan chains), Matrix exponential, Linear ODE systems x' = Ax, Matrix sine, cosine, power, square root, logarithm, Arbitrary matrix function f(A), Singular value decomposition (SVD), Moore-Penrose pseudo-inverse, Generic matrices over any ring or field, Bareiss fraction-free determinant, Approximate-field elimination with partial pivoting, Generic solve, inverse, rank, null space, Generic LU with pivoting, Householder QR / unnormalised Gram-Schmidt QR, Rational eigen-system, Irrational and complex eigenvalues of a rational matrix, Jacobi eigenvalue algorithm, QR algorithm, Schur form, LDL-transpose decomposition, One-sided Jacobi SVD, Exact SVD of a rational matrix, Squared singular values (exact), Generic characteristic polynomial.

**[AdvancedFunctions](https://theolymp.github.io/AxiomSharp/modules/advanced-functions.html):** Gamma function (Lanczos approximation), Log-gamma, factorial, Beta function and regularised incomplete beta, Legendre polynomials, Associated Legendre functions, Hermite polynomials (physicists'), Laguerre polynomials, Chebyshev polynomials of the first and second kind, Pochhammer symbol (rising factorial), binomial coefficient, Confluent hypergeometric function 1F1 (Kummer), Gauss hypergeometric function 2F1, Analytic continuation along the hypergeometric ODE, Pfaff and Kummer transformations, Gauss's summation theorem, Arbitrary-precision hypergeometric functions, Complete elliptic integral K (AGM), Bessel functions J, Y (integer and real order), Modified Bessel functions I, K, Spherical Bessel (half-integer order), Hankel asymptotic expansion, Complex-order, complex-argument Bessel and Hankel functions, Zeta, beta, erfi and elliptic integrals of complex arguments, Special functions of complex arguments in arbitrary precision, Error function and complementary error function, Complete elliptic integral E, Riemann zeta and Hurwitz zeta (Borwein acceleration), Digamma function, Jacobi elliptic functions sn, cn, dn, Bernoulli numbers, harmonic numbers, Euler-Mascheroni constant, Arbitrary-precision special functions, Special-function registration.

**[Formulas](https://theolymp.github.io/AxiomSharp/modules/formulas.html):** Symbolic differentiation (sum, product, quotient, chain, power rule), Higher-order and partial derivatives, Symbolic indefinite integration (rule engine), Constant of integration, Definite integral (fundamental theorem of calculus), Removable singularity handling, Continuity of definite integrals with letters, Conditions of an integral formula with letters, Improper-integral detection, Multiple (iterated) integrals, Adaptive Gauss-Kronrod quadrature fallback.

**[Calculus](https://theolymp.github.io/AxiomSharp/modules/calculus.html):** Calculus of variations, Unknown functions as objects (variational problems), Trigonometric identities, Symbolic differentiation, Higher derivatives and Leibniz rule, Taylor and Maclaurin series, Curve discussion (Kurvendiskussion), Asymptotes (vertical, horizontal, oblique), Higher-derivative test for extrema, Tangent, normal, curvature, osculating circle, Newton's method and secant method, Antiderivative rule engine, Partial fraction integration, Integration by parts (LIATE) and u-substitution, Definite integral (fundamental theorem), Risch algorithm, Trigonometric and root integrals, Hermite reduction, Rothstein-Trager residue criterion and Rioboo arctangent form, Risch differential equation, Non-elementary integral proofs, Integral tables and pattern rules, Special-function integrals, Trapezoidal and Simpson rule (adaptive), Gauss-Legendre quadrature, Romberg integration and Monte Carlo, Integral applications, Improper integrals with convergence decision, Improper integrals with letters as bounds, Tanh-sinh (double-exponential) quadrature, Dirichlet test for oscillating integrals, Sequences and limits, Convergence tests for series, Series acceleration (Aitken, Shanks, Euler, Richardson), Geometric and telescoping sums, Rational series via digamma and zeta, Power series with a parametric ratio, Power series radius of convergence, Limits (L'Hopital, algebra of limits), Wave equation, unequal Robin ends, Limits with letters, Laplace transform, Laplace transform of periodic functions, Laplace transform with division by t, ln, erf, Inverse Laplace transform, Integrals with letters, Special inverse Laplace pairs, Fourier transform of damped functions, Elliptic integrals with a trigonometric pole, Region of convergence, Parameters in transforms and residues, Fourier transforms of sech, tanh, 1/\|t\| and ln\|t\|, Residues at essential singularities, Residues with letters in meromorphic quotients, Laplace solution of initial value problems, Fourier series, Fourier transform, Fourier transform by residues (Jordan's lemma), Z-transform, Inverse Z-transform and difference equations, First-order ODEs, Linear ODEs with constant coefficients, ODE solvers in your own variables, Euler and Runge-Kutta numerical ODE methods, PDE classification, Heat, wave and Laplace equations, PDEs by finite differences, Nonlinear equations in integer unknowns, Constraint propagation (Sudoku, queens, timetables), Global optima of polynomials and quotients in several unknowns, Optima on whole rays and lines, Integer points on parabolas and pairs of lines, Families of integer solutions (generalised Pell equation), Linear conditions with "or", "not" and ≠ (satisfiability modulo linear arithmetic), Yes-or-no unknowns together with numbers, Linear differential equations with letters as coefficients, Recognition of the type of a differential equation, Systems of differential equations, Linear systems of differential equations with letters as coefficients, Adaptive Dormand-Prince method, Integration with dense output and events, Linear ODE systems with matrix exponential, Frobenius method, Frobenius with irrational or complex indicial roots, Sturm-Liouville problems, Heat equation with different Robin ratios, Heat and wave equations with time-dependent Robin data, Cauchy-Euler eigenvalues with mixed ends, Eigenfunction expansions, Certified Sturm-Liouville eigenvalues, Robin conditions and Prufer angle eigenvalue count, Separation of variables, Inhomogeneous and Neumann boundary values, d'Alembert's formula, Laplace equation on a rectangle and disk, Symbolic special functions, Partial derivatives, gradient, Hessian, Laplacian, Critical points of multivariable functions, Second-derivative test (Sylvester's criterion), Numerical multiple integration, Lagrange multipliers, Bordered Hessian test, Iterated integrals (Fubini) and coordinate change, Adaptive Gauss-Kronrod quadrature, Gradient, divergence, curl, Laplacian, Curvilinear coordinate systems, Polar, cylindrical, spherical coordinates, Non-orthogonal coordinates (covariant and contravariant), Line, surface and volume integrals, Green, Stokes, Gauss divergence theorems, Complex functions as real and imaginary parts, Variable objects in calculus applications, Cauchy-Riemann equations, Harmonic functions and harmonic conjugate, Mobius (linear fractional) transformations, Conformal mappings, Laurent series, Classification of singularities, Radius of convergence of complex series, Complex logarithm and powers (branches), Complex special functions, Contour integration (numerical), Residues, Residue theorem for contour integrals, Cauchy principal values, Real integrals by residues, Worked solutions (steps), Core compatibility layer, Hyperelliptic integrals (genus 2), Elliptic integrals in Legendre form.

**[Statistics](https://theolymp.github.io/AxiomSharp/modules/statistics.html):** Arithmetic, weighted, harmonic, geometric mean, Exact small-sample inference, Exact Kendall test, Exact Kolmogorov-Smirnov, Exact permutation and count tests, Exact group comparisons, Median and mode, Quantiles, quartiles, IQR (type 7 interpolation), Variance, standard deviation, range, mean absolute deviation, Skewness and kurtosis (moment coefficients), Covariance and Pearson correlation, Spearman rank correlation, average ranks for ties, Bernoulli, binomial, geometric, Poisson, hypergeometric distributions, Uniform and exponential distributions, Normal (Gaussian) distribution, Chi-squared, Student t, F, Gamma, Beta distributions, Quantile function (inverse CDF), survival function, Gamma, Beta, erf, regularised incomplete Gamma and Beta functions, Student's t-test (one-sample, paired, pooled two-sample), Welch's t-test (Welch-Satterthwaite), z-test, one- and two-proportion tests, F-test for equality of variances, One-way ANOVA, Chi-squared test (independence, goodness of fit), Kolmogorov-Smirnov test, Mann-Whitney U test (Wilcoxon rank-sum), Wilcoxon signed-rank test, Sign test, Kruskal-Wallis test, Anderson-Darling normality test, Test of correlation (Pearson, Spearman t-test), Exact Spearman permutation test, Edgeworth expansion for Spearman, Shapiro-Wilk normality test, Shapiro-Wilk original coefficients, Monte-Carlo null distribution of W, Confidence intervals (mean, known sigma), Wilson score and Wald intervals, Confidence interval for the variance, Measured values and propagation of uncertainty, Curve fitting with parameter uncertainties, Least-squares regression (simple, polynomial, multiple), Bayesian conjugate analysis (Beta-Binomial, Gamma-Poisson, Normal-Normal), Bayes factors, posterior model probabilities, credible intervals, Autocorrelation function (ACF), Differencing, Additive and multiplicative decomposition, AR model, Yule-Walker equations, MA model (method of moments, innovations algorithm), Augmented Dickey-Fuller test, ARIMA (conditional least squares, Hannan-Rissanen, Levenberg-Marquardt), ARIMA exact maximum likelihood (innovations algorithm), ARIMA forecasting and prediction intervals (psi weights), Schur-Cohn stationarity and invertibility test, Further distributions, Moments and generating functions, Markov chains, Continuous-time chains and queues, ANOVA and regression inference, Order statistics, Information measures, Huffman, Shannon-Fano-Elias and arithmetic coding, Kraft inequality and unique decodability, LZ77, LZ78, LZW compression, Constellations, BER and SER, Link budget, Shannon capacity, raised cosine, eye diagram, Convolutional codes and Viterbi decoding, LDPC codes, Maximum likelihood, Channel capacity, Arithmetic coding, Hidden Markov models, Bootstrap, Power and sample size, Principal components, Logistic regression.

**[Combinatorics](https://theolymp.github.io/AxiomSharp/modules/combinatorics.html):** Fundamental counting principle, Permutations (with and without repetition), Variations (k-permutations, falling factorial), Combinations (with and without repetition), Binomial coefficient in expressions, Binomial coefficient, Multinomial coefficient, Pascal's triangle, Lazy enumeration of permutations, variations, combinations, Distinct multiset permutations, Power set and Cartesian product, Stirling numbers of the second kind, Bell numbers, Catalan numbers (Dyck paths, binary trees), Fibonacci and Lucas numbers, Double factorial, Integer partitions p(n), compositions, Restricted partitions and compositions, Derangements (subfactorial), Inclusion-exclusion principle, Linear recurrences with constant coefficients, Lattice paths, Generating functions (power series of rational functions), Arithmetic and geometric series, Finite and infinite products, Faulhaber's formula, Bernoulli numbers, Symbolic sums and products, Pythagorean means and power means (AM-GM-HM-QM), Cauchy-Schwarz, Bernoulli, triangle inequalities, Laplace probability, Complement, addition and multiplication rules, Conditional probability and independence, Law of total probability and Bayes' theorem, Urn models (with and without replacement, multivariate hypergeometric, multinomial), Birthday problem, Finite probability spaces, Closed forms of finite sums (symbolic upper bound), Trigonometric sums, Expanded denominators in sums, Creative telescoping (Zeilberger), Hypergeometric solutions of recurrences (Petkovšek).

**[NumericalAnalysis](https://theolymp.github.io/AxiomSharp/modules/numerical-analysis.html):** Bisection method, Newton-Raphson method, Secant method, Regula falsi (false position), Fixed-point iteration (Banach), Muller's method (real and complex), Brent's method, Ridders' method, Scan for all roots in an interval, Lagrange interpolation, Newton divided differences, Hermite interpolation, Barycentric interpolation, Cubic splines (natural, clamped), Linear (piecewise) interpolation, Chebyshev nodes interpolation, Best polynomial approximation (minimax, Remez), Proved enclosure of the best approximation error, Best rational approximation (minimax), Pade approximation, Rational interpolation, Trapezoid, midpoint rules, Simpson's rule and Simpson 3/8 rule, Romberg integration, Gauss-Legendre quadrature, Gauss-Kronrod quadrature (G7/K15), Clenshaw-Curtis quadrature, Double-exponential quadrature (tanh-sinh, exp-sinh, sinh-sinh), Adaptive Simpson, Monte Carlo integration, Quasi-Monte Carlo integration (Halton), Finite-difference derivatives, Richardson extrapolation, Newton's method for nonlinear systems, Broyden's method, Golden-section search, Nelder-Mead simplex.

**[Optimization](https://theolymp.github.io/AxiomSharp/modules/optimization.html):** Gradient descent, Steepest descent (exact line search, Armijo backtracking), Newton's method for minimisation, Trust-region method (dogleg), BFGS quasi-Newton, L-BFGS (two-loop recursion), Conjugate gradient (Fletcher-Reeves, Polak-Ribiere), Nelder-Mead simplex, Powell's method, Simulated annealing, Lagrange multipliers, Curves and surfaces of critical points, All KKT points, KKT conditions, Penalty method, Barrier (interior-point) method, Augmented Lagrangian (method of multipliers), Sequential quadratic programming (SQP), Primal simplex method (two-phase, Dantzig, Bland's rule), Integer linear programming (branch and bound), Revised simplex method, Dual simplex method, Interior-point method (primal-dual path following), LP duality and shadow prices, Convex quadratic programs, Quadratic programs that are not convex, Matrix games, Nash equilibria and dominance, Shapley value.

**[NumberTheory](https://theolymp.github.io/AxiomSharp/modules/number-theory.html):** Miller-Rabin primality test (deterministic for 64-bit), Pollard's rho (Brent variant), Prime factorization, Montgomery reduction and 128-bit modular products, Sieve of Eratosthenes (odd-only), Prime counting function pi(n) (segmented sieve), n-th prime, next and previous prime, Twin primes and Goldbach decomposition, Lucas-Lehmer test (Mersenne primes), Fermat numbers, Euclidean algorithm (gcd, lcm), Extended Euclidean algorithm (Bezout), Modular inverse, Linear congruence, Chinese remainder theorem, Modular exponentiation (square-and-multiply), Fermat's little theorem and Euler's theorem, Multiplicative order, Primitive roots, Discrete logarithm, baby-step giant-step, Legendre symbol (Euler's criterion), Jacobi and Kronecker symbols, Tonelli-Shanks modular square root, Euler's totient function, Moebius function, Divisor count and divisor sums (tau, sigma_k), Jordan totient, Carmichael function, Liouville function, von Mangoldt function, Perfect, abundant, deficient and amicable numbers, Partition function p(n) (Euler's pentagonal number theorem), Ramanujan tau function, BigInteger number theory, Baillie-PSW primality test, Primality proof (Pocklington, Brillhart-Lehmer-Selfridge, n-1 method), Lenstra elliptic-curve factorization (ECM), Self-initialising quadratic sieve (SIQS), Generalised CRT for non-coprime moduli, Pohlig-Hellman discrete logarithm, Index calculus for discrete logarithms, Continued fractions of rationals and convergents, Periodic continued fraction of sqrt(D), Linear Diophantine equation, Pell's equation (positive and negative), Elliptic-curve primality proof (ECPP), k-th roots modulo n, Sums of squares, Binary quadratic forms, Class group of a negative discriminant, LLL lattice reduction, Integer relations, Dirichlet characters and Gauss sums, p-adic numbers, Hilbert symbol and ternary equations, Farey, Stern-Brocot, Egyptian, Zeckendorf, Frobenius.

**[GraphTheory](https://theolymp.github.io/AxiomSharp/modules/graph-theory.html):** Graph and multigraph data structures, Degree, handshake lemma, connectivity, cycle, tree tests, Bipartiteness test (2-colouring by BFS), Dijkstra's algorithm, Bellman-Ford algorithm, Floyd-Warshall algorithm, Transitive closure, Kruskal's minimum spanning tree, Prim's minimum spanning tree, Breadth-first and depth-first search, Topological sort (Kahn's algorithm), Strongly connected components (Kosaraju), Articulation points (cut vertices) and bridges (lowpoint, Tarjan), Eulerian circuit and path (Hierholzer, Euler's theorem), Hamiltonian path and cycle (backtracking), Greedy vertex colouring, Welsh-Powell colouring, Chromatic number (optimal colouring), Maximum bipartite matching (augmenting paths, Hall, Berge), Konig's theorem, minimum vertex cover, Hungarian method (assignment problem), Weighted bipartite matching, Edmonds' blossom algorithm, Planarity test (path addition, Kuratowski, Euler bounds), Maximum flow (Edmonds-Karp, max-flow min-cut), Route inspection (Chinese postman), also in mixed graphs with one-way streets, Multigraphs (parallel edges, loops), Walk counting by adjacency matrix powers, Euler tours in multigraphs (Konigsberg bridges), Tutte polynomial, Counting spanning trees, chromatic polynomial, Maximum clique, independent set, vertex cover, Graph isomorphism and automorphisms, Centrality and PageRank, Gomory-Hu tree, Dominator tree and dominance frontiers, Transitive reduction, Tree decomposition and treewidth, Chordal graphs, Girth and minimum weight cycle basis, Ear decomposition, Stable matching (Gale-Shapley), Degree sequences (Erdos-Gallai, Havel-Hakimi), Prufer code, Line graph, Steiner tree (Dreyfus-Wagner), Minimum dominating set and feedback vertex set, Planar embedding and Kuratowski subgraph.

**[FunctionalAnalysis](https://theolymp.github.io/AxiomSharp/modules/functional-analysis.html):** Vector norms (1-norm, max norm, Euclidean norm, p-norm), Norm axiom check, Banach space distance, Cauchy sequence test (Cauchy index), Euclidean inner product (dot product), Orthogonal projection, Gram–Schmidt orthogonalisation (orthonormalisation), Cauchy–Schwarz inequality and parallelogram law check, Complex Hilbert space C^n (Hermitian inner product), Adjoint, Hermitian, skew-Hermitian, unitary and normal matrices, Spectral theorem for Hermitian matrices (spectral decomposition), Faddeev–LeVerrier characteristic polynomial, Spectral theorem for normal matrices (unitary diagonalisation), Complex function spaces L2 (Fourier series with e^{ikx}), Best approximation (least squares, normal equations), Gram matrix, Fourier coefficients for orthogonal systems, Bessel inequality and Parseval identity, Weighted L2 spaces on polynomials (moment method), Legendre, Chebyshev, Hermite and Laguerre weights, Custom and discrete weights (discrete orthogonal polynomials), Monic orthogonal polynomials by Gram–Schmidt, Polynomial best approximation (least-squares polynomial fit), Orthogonal polynomial expansion, Classical orthogonal polynomials by three-term recurrence (Legendre, Chebyshev T/U, Hermite, Laguerre), L2 spaces of expressions (symbolic inner product), Improper-integral inner products (infinite bounds), Linear functionals and operator norm of a functional, Riesz representation theorem, Linear operators, operator norm and composition, Matrix operator norms (1-norm, infinity-norm, spectral norm, Frobenius norm), Adjoint, self-adjoint and normal operator tests, Rayleigh quotient, Differential operator D^n (bounded on polynomials), Integral operator, Hilbert–Schmidt norm, Degenerate (finite-rank) kernel eigenvalues, Nyström method (Gauss–Legendre discretisation), Cyclic Jacobi eigenvalue method, Certified spectrum of integral operators (rigorous eigenvalue intervals), Green's function kernels (kernels piecewise polynomial across the diagonal), Taylor enclosure of smooth kernels with interval arithmetic, Descartes rule of signs bisection, Spectrum and spectral radius of matrices, Rational root theorem and squarefree decomposition, Weierstrass (Durand–Kerner) root iteration, Continued-fraction recognition of rational roots (Legendre theorem), Eigenvectors and geometric multiplicity (eigensystem).

**[Units](https://theolymp.github.io/AxiomSharp/modules/units.html):** SI base dimensions and dimension exponents, Dimensional analysis (dimensional consistency check), Derived dimensions catalogue (force, energy, pressure, power, ...), Unit expression parser (kg*m/s^2, km/h), SI prefixes yocto to yotta, Rational exponents of units and quantities (roots), Angle units (degree, radian, gradian, arc minute, turn) with exact pi factors, Affine temperature units (Celsius, Fahrenheit) in unit expressions, Dynamic quantities (run-time dimension, exact value), Typed to dynamic quantity conversion, Approximate results printed as decimals, Buckingham π theorem (dimensionless groups), Unit conversion with typed quantities, Amounts, concentrations and molar quantities (2.Moles(), 18.GramsPerMole()), Number-literal short forms (5.Feet(), 2.5.Hours()), Conversion steps (worked conversion), Temperature scale conversion (Celsius, Fahrenheit, Kelvin, Rankine, Delisle, Newton, Réaumur, Rømer), Temperature intervals (differences), Cross-type quantity arithmetic (v = s/t, F = m a, P = U I, Ohm's law), Bulk conversion of quantity sequences, Imperial / SI system conversion, Best display unit selection, SIMD batch unit conversion, Exact fraction quantities (Rational), Solving with units, Calculus with units, Generic quantities (Quantity<T>), Length units, Mass units, Duration units, Electric current units, Temperature units table, Area units, Volume units, Speed units, Acceleration units, Force units, Pressure units, Energy units, Power units, Electric charge units, Electric potential units, Electric resistance units, Volumetric flow rate units, Exact conversion factors, Typed units on the shared kernel, Astronomical units, Units as objects.

**[Physics](https://theolymp.github.io/AxiomSharp/modules/physics.html):** Decay chains, Special relativity, Stress and strain, Lagrangian mechanics, Hamiltonian mechanics, Equilibria and normal modes, Symplectic simulation, Solving formulas with variables and quantities, Physical formula objects (law as expression pair with units), Solving a law for an unknown (rearrangement), All real solutions of a law (SolveAll), Symbolic isolation of a single unknown (inverse functions), Radical elimination (squaring with extraneous-root check), Worked solution steps, Solving with quantities in any unit, Exact SI defining constants (c, h, e, k_B, N_A, R, g_n, atm), Kinematics laws (uniform motion, v = v0 + a t, displacement, centripetal acceleration), Newtonian dynamics (Newton's laws, momentum, weight, friction), Collisions, Impulse, Lever and statics, Impacts in simulations, Work, energy and power, Oscillations (Hooke's law, spring and pendulum period), Ideal gas law, Electric circuits (Ohm, Kirchhoff, series and parallel resistance), Geometrical optics (thin lens, mirror, Snell's law, grating, photon energy, de Broglie wavelength), Rotational mechanics (moment of inertia, parallel-axis theorem, angular momentum, torque), Waves and Doppler effect, Electrostatics (Coulomb's law, capacitors, field strength), Magnetism (Lorentz force, induction, solenoid, inductor energy), Heat and thermodynamics (sensible heat, thermal expansion, first law, Carnot efficiency, heat conduction, isothermal process), Vector quantities with units, Vector laws of mechanics and electromagnetism (torque, Lorentz force, Coulomb field, collisions), Dimensional consistency check of a law.

**[Quantum](https://theolymp.github.io/AxiomSharp/modules/quantum.html):** Exact qubit states and basis encoding, Bell, GHZ and W states, Exact cyclotomic amplitudes (roots of unity and surds, Gauss sums), Exact measurement probabilities, Quantum gates (H, X, Y, Z, S, T), Rotation and phase gates (Rx, Ry, Rz), Controlled gates (CNOT, CZ, SWAP, Toffoli, Fredkin), Quantum Fourier transform (QFT), Quantum circuit builder, Schmidt rank and product-state test, Density matrix and partial trace (reduced state), Quantum channels (Kraus operators), Purity, fidelity and expectation value, Von Neumann entropy, trace distance, quantum relative entropy, Deutsch–Jozsa algorithm, Bernstein–Vazirani algorithm, Grover search, Quantum phase estimation, Shor's algorithm (integer factorisation), Quantum order finding, Continued-fraction post-processing of measurement outcomes, Scope of exact quantum simulation, Clebsch-Gordan and Wigner symbols, Spin matrices and coupling, Stabilizer (Clifford) simulation, 3-, 5- and 7-qubit codes, PPT test and concurrence.

**[Control](https://theolymp.github.io/AxiomSharp/modules/control.html):** Transfer functions, Series, parallel and feedback connection, Transfer functions with parameters, Routh–Hurwitz test, Stability range of a gain, Balanced truncation, State-space models, State space and transfer function, Step and impulse response, Frequency response, Gain and phase margins, Root locus basics, Discrete-time transfer function, Tustin and zero-order-hold discretisation, Pole placement and observers, LQR, Lyapunov with letters, Parametric H2 norm and ISE, Stability region, Kalman filter, MIMO transfer matrix, Stability conditions in several parameters, Dead time and Padé approximation, Symbolic zero-order hold with input delay, Gramians, Lyapunov equations, $H_\infty$ norm, Moment matching, Additive decomposition, Multi-rate networks, Quantities with units.

**[Circuits](https://theolymp.github.io/AxiomSharp/modules/circuits.html):** Per unit, Load flow, DC motor, Induction machine, Switched converters, Pulse width modulation, Circuit description, Wiring by objects, Blocks, Name capture, DC operating point, s-domain analysis and transfer functions, Natural modes and internal stability, AC analysis and power, Coupled inductors and ideal transformer, Time responses with initial values, State space from a circuit, Thevenin and Norton equivalents, Two-ports, Gate networks with delays, Logic hazards, Static timing analysis and false paths, Verilog and VHDL export, SPICE and Verilog-A export, Register timing, Threshold times and Elmore delay, Transmission lines, Three-phase systems, Symmetrical components, Bus faults, Clarke and Park transforms, Scattering parameters, Impedance matching and Smith chart.

**[Colour](https://theolymp.github.io/AxiomSharp/modules/color.html):** Colour space conversion, Colour notations, Pixel values, Mixing and gradients, Colour measures, Image buffers, ICC profiles.

**[Finance](https://theolymp.github.io/AxiomSharp/modules/finance.html):** Financing, Two unknowns, Repayment schedule, Money and rates.

**[Astronomy](https://theolymp.github.io/AxiomSharp/modules/astronomy.html):** Nominal constants, Orbits, Position after a time, Fast floating point positions, Orbit equations, State vectors and elements, Transfers, Restricted three-body problem.

**[Earth](https://theolymp.github.io/AxiomSharp/modules/earth.html):** Ellipsoids and coordinates, Geodesics, Great circles and rhumb lines, Map projections, Universal Transverse Mercator, Hydrostatic atmosphere layers, Dry air and geostrophic balance, Water waves, Energy balance of a planet, Reference systems, Datum shifts, Ready-made systems, NTv2 grid shifts, Coordinate notations, Local frames, Layered earth, Earthquakes.

**[Biology](https://theolymp.github.io/AxiomSharp/modules/biology.html):** Sequences, Alignment, Heredity, Sex linkage and pedigrees, Small populations, Epidemic models, Population growth, Enzyme kinetics, Trees of descent, Substitution models, Membrane potentials, Nerve cells.

**[Languages](https://theolymp.github.io/AxiomSharp/modules/languages.html):** Finite automata, Regular expressions, Counting words, State diagrams, Context-free grammars, Parsing, Pushdown automata, Turing machines.

**[Dynamical systems](https://theolymp.github.io/AxiomSharp/modules/dynamics.html):** Numerical trajectories, Work limit and cancellation, Fixed points, Type of a fixed point, First integrals, Type by parameter regions, Bifurcations, Periodic orbits of maps, Period doubling, Orbits of maps.

**[Antennas](https://theolymp.github.io/AxiomSharp/modules/antennas.html):** Antenna elements, Antenna arrays, Radio link, Thin-wire method of moments, Quantities with units.

**[Optics](https://theolymp.github.io/AxiomSharp/modules/optics.html):** Quantities in optics, Ray transfer matrices, Resonators and Gaussian beams, Fresnel coefficients, Thin film stacks, Dispersion and prisms, Diffraction and gratings, Interference, Polarisation.

**[Chemistry](https://theolymp.github.io/AxiomSharp/modules/chemistry.html):** Elements and formulas, Reactions, Stoichiometry, Equilibria, acids and solubility, Rates, energy and cells, Species of a mechanism as objects, Hueckel method, Isotope patterns, Point groups, Crystals and diffraction.

**[Signal processing](https://theolymp.github.io/AxiomSharp/modules/signal-processing.html):** Convolution and correlation, Fixed-point FIR and biquad cascades, Moving average, difference, running sum, Digital filters, Impulse and step response, Jury stability test, Digital frequency response, Window functions, FIR design, Butterworth low-pass, Discrete Fourier transform, FFT and Hilbert transform, Exact Chebyshev II and elliptic coefficients, Chebyshev filters (type I and II), Multirate processing, Sample rate conversion, Biquad cascade, Test signals, Block convolution, Spectra of a function, Short-time Fourier transform, Periodogram and Welch, Discrete wavelet transform, LMS and normalized LMS, Elliptic (Cauer) filters, Elliptic filters by order, Recursive least squares and lattice filters, Block (frequency-domain) LMS, Decibel levels, Sums and means of levels, RMS and crest factor, Sliding measures, Band RMS, Frequency weighting, Time weighting, Octave bands, Loudness (LUFS), True peak, Intervals and pitch scales, Parametric equaliser, Crossovers, Dynamics, Distortion and noise, Quantisation and dither, Room acoustics, Room modes, Comb filter and alignment.

**[Streaming](https://theolymp.github.io/AxiomSharp/modules/streaming.html):** Sample format conversion, Dither, Block pipelines, Block processor.

**[Realtime](https://theolymp.github.io/AxiomSharp/modules/realtime.html):** Real-time driver, Deadline statistics, Warm-up, Dedicated thread, Simulated device, Quantities with units.

**[Audio](https://theolymp.github.io/AxiomSharp/modules/audio.html):** Audio buffers, Spectra of a buffer, Signal generators, Audio editing, WAV and AIFF, Exact PCM samples, Delay and echo, Effect chains, Modulation effects, Stereo, Drive, Reverb, Streaming dynamics, Live loudness, Level and stereo meters, Gain reduction, Bitcrusher, Quantities with units.

**[Topology](https://theolymp.github.io/AxiomSharp/modules/topology.html):** Finite topological spaces (open sets, subbasis generation), Interior, closure and boundary, Separation axioms T0, T1, T2 (Hausdorff), connectedness, Continuity, homeomorphism, subspace topology, Finite metric spaces and metric axiom check, Open and closed balls, induced topology, Manhattan, Chebyshev and Hamming metrics, Simplicial complexes and Euler characteristic, Betti numbers over Q and Z/p, Integral homology and torsion (Smith normal form), Universal coefficient theorem, Cubical homology, Čech cohomology of a cover, Integral cohomology, Cup product and cohomology ring, Simplex link, Pseudomanifold and boundary complex test, Combinatorial and homology manifold test, Orientability test, Classification of surfaces (sphere, torus, projective plane, Klein bottle, disk, Möbius strip), Fundamental group (edge-path group, Tietze moves), Riemannian metric, Christoffel symbols, curvature tensors, Standard metrics (Euclidean, polar, sphere, hyperbolic plane), Coordinate change of a metric (pull-back, chart transitions), Geodesic equation and integration (Runge–Kutta 4), Curve length (composite Simpson rule), Geodesic distance (shooting method, relaxation, Richardson error estimate).

**[Algorithms](https://theolymp.github.io/AxiomSharp/modules/algorithms.html):** Vectorised sorting network, Stable sorting permutation, Smallest and largest values (top-k), Comparison sorts as objects, Timsort, powersort, driftsort, Introsort, pattern-defeating quicksort, Parallel merge sort and sample sort, Counting, radix, American flag, bucket and flash sort, Fractal sort and learned sort, Multikey quicksort and burstsort.

**[Visualization](https://theolymp.github.io/AxiomSharp/modules/visualization.html):** LaTeX output of expressions, MathML output (renderer), SVG typesetting of formulas, Interactive HTML formula page (MathJax), Bitmap rendering of formulas, Function plotting (y = f(x)), Parametric and polar plots, Contour plots, Vector field / direction field plots, Histogram plots, PNG, JPEG, WebP export, Vector (SVG) export of Skia plots, Managed SVG and PNG plots (no native library), Liang–Barsky line clipping, Nice tick values (1-2-5 rule), Pole and jump detection in function graphs (adaptive bisection), Compiled curve sampling with error bound, Parametric and polar curve sampling, Marching squares contour lines, Anti-aliased raster drawing, bitmap font and PNG encoder, Interactive 2D, 3D, parameter-explorer and comparison pages, Expression to JavaScript translation.

</details>
<!-- features:end -->

## Design principles

1. **Exact before approximate.** `Rational` (arbitrary precision, always in lowest terms) and exact algebraic
   numbers; floating point only where the method is inherently numerical, and then documented.
2. **Expressions in, expressions out.** Mathematical functions are values; operations accept and return expressions
   wherever the mathematics is symbolic.
3. **Show the work.** Every non-trivial algorithm reports its steps; you can capture them for any computation.
4. **Documentation is code.** Every sample is a test, every formula is validated, every module page states its
   limitations ([Writing documentation](https://theolymp.github.io/AxiomSharp/articles/writing-docs.html)).
5. **Performance matters.** Fast paths for small numbers, own multi-limb kernels, BenchmarkDotNet suites for .NET 10
   and .NET 11 ([Performance](https://theolymp.github.io/AxiomSharp/articles/performance.html)).

## Roadmap

Generic numerics, symbols with domains and guards, typed objects and the browser playground are in place. What is open is
listed in the *Limitations and known issues* section of each module page; the larger items are:

* **Algebraic integration.** Poles over irrational points on curves of genus 2, integrands with several different radicals,
  and radicals mixed with exponentials, logarithms or trigonometric functions beyond the cases decided today.
* **Topology.** Recognising combinatorial 4-manifolds; de Rham, Čech and singular (co)homology.
* **Number theory.** The number field sieve, for factoring and discrete logarithms.
* **Playground.** Re-running dependent cells after a change, and a smaller download.
* **Towards 1.0.** Settling the public API.

## Building from source

Requires the .NET SDK 11.0.100 or later (`global.json`); one build produces both target frameworks.

```bash
dotnet build AxiomSharp.slnx
dotnet test AxiomSharp.slnx
```

Documentation site (DocFX, formulas checked with KaTeX):

```bash
dotnet tool restore
npm ci --prefix tools/docs && node tools/docs/check-latex.mjs
dotnet docfx docfx.json --serve        # http://localhost:8080
```

Benchmarks (BenchmarkDotNet; one run compares both runtimes side by side):

```bash
dotnet run -c Release -f net10.0 --project benchmarks/AxiomSharp.Benchmarks -- --filter '*' \
  --runtimes net10.0 net11.0 --memory --disasm
```

| Path | Content |
|---|---|
| `src/` | One library project per area, `AxiomSharp.Core`, and the `AxiomSharp` meta-package |
| `tests/` | xUnit test projects, incl. `AxiomSharp.Docs.Tests` (all documentation samples) |
| `benchmarks/` | BenchmarkDotNet suite |
| `samples/`, `tools/` | Console samples, an interactive CLI, documentation tooling |
| `docs/` | DocFX site: articles, module pages, API reference |

## Contributing

Questions, ideas and things you built go to the [Discussions](https://github.com/theolymp/AxiomSharp/discussions), bugs to the
[Issues](https://github.com/theolymp/AxiomSharp/issues).

Contributions are welcome. Please read [Conventions for modules](https://theolymp.github.io/AxiomSharp/articles/extending.html) (exact first, report
the steps, documentation follows the code) and [Writing documentation](https://theolymp.github.io/AxiomSharp/articles/writing-docs.html) (samples as
tests, LaTeX rules, show the short forms). The *Limitations and known issues* section of each module page is the
backlog of meaningful improvements.

## License

[Business Source License 1.1](LICENSE) © 2024-2026 Robin Parker. Every version becomes MIT-licensed four years after its
publication. The source generator writes the attribute
`AssemblyMetadata("UsesLibrary", "AxiomSharp")` into assemblies that use it, so that use under the licence can be recognised;
it holds only the library's name and nothing is sent ([details](https://theolymp.github.io/AxiomSharp/articles/analyzers.html#the-mark-naming-the-library)).
Development and testing are free for everyone; production use is free for individuals, education, research,
non-profits, open-source projects and organizations with an annual revenue below USD 1,000,000. Any other production
use needs a [commercial license](COMMERCIAL.md). Changes between versions are listed in the [changelog](CHANGELOG.md).
