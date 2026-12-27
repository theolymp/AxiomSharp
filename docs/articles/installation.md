# Installation

AxiomSharp is distributed as a set of NuGet packages, one per module, plus a meta-package that pulls in all
of them. All packages multi-target `net10.0` and `net11.0` and ship XML documentation and symbol packages
(`.snupkg`, with SourceLink).

> **Status: alpha.** Packages are versioned `0.1.0-alpha.N`; the API may change before 1.0. They are published on
> nuget.org (`dotnet add package AxiomSharp --prerelease`); to build them yourself, see
> [below](#building-the-packages-locally).

## Choosing packages

NuGet restores the [dependencies between the modules](architecture.md#module-dependencies) automatically, so you
normally install just the module you need:

```bash
dotnet add package AxiomSharp.LinearAlgebra --prerelease
```

To use everything, reference the meta-package, which has no code of its own:

```bash
dotnet add package AxiomSharp --prerelease
```

## Package list

| Package | Contents |
|---|---|
| `AxiomSharp` | Meta-package: installs every AxiomSharp module (core, algebra, calculus, statistics, geometry, physics and more) with a single reference. |
| `AxiomSharp.AdvancedFunctions` | Special functions (gamma, beta, Bessel, elliptic, hypergeometric) and orthogonal polynomials with exact or bounded-error evaluation. |
| `AxiomSharp.AlgebraicStructures` | Groups, rings, fields, vector spaces, modules, Lie algebras and categories with axiom checking and exact computation. |
| `AxiomSharp.Calculus` | Symbolic differentiation and integration, limits, series, Taylor expansions, ODEs, Fourier and Laplace transforms. |
| `AxiomSharp.Combinatorics` | Permutations, combinations, factorials, binomial coefficients and counting formulas with exact big-integer results. |
| `AxiomSharp.Core` | Core of AxiomSharp: exact Rational and Complex numbers, immutable expression trees, simplification, evaluation and worked-solution steps. |
| `AxiomSharp.Formulas` | Library of named engineering and science formulas built on the AxiomSharp expression system. |
| `AxiomSharp.FunctionalAnalysis` | Normed, Banach and Hilbert spaces, linear functionals and operators for the AxiomSharp framework. |
| `AxiomSharp.Geometry` | Elementary and analytic geometry: points, lines, planes, polygons, conics, solids and transformations with exact arithmetic. |
| `AxiomSharp.GraphTheory` | Graph data structures and algorithms: traversal, shortest paths, spanning trees, flows, matchings and colouring. |
| `AxiomSharp.LinearAlgebra` | Exact vectors and matrices: determinants, inverses, decompositions, eigenvalues, linear systems and vector geometry. |
| `AxiomSharp.Logic` | Propositional and predicate logic: Boolean expressions, truth tables, normal forms and satisfiability. |
| `AxiomSharp.NumberSystems.Conversion` | Conversion between number systems and representations: radix, fixed-point, rational and continued fractions. |
| `AxiomSharp.NumberTheory` | Primes, modular arithmetic, gcd, Diophantine equations and number-theoretic functions on big integers. |
| `AxiomSharp.NumericalAnalysis` | Root finding, interpolation, numerical integration and differentiation with error bounds. |
| `AxiomSharp.Optimization` | Unconstrained and constrained optimization and linear programming for the AxiomSharp framework. |
| `AxiomSharp.Physics` | Classical physics formulas, constants and vector quantities with dimension-checked units. |
| `AxiomSharp.Quantum` | Exact quantum computing: qubit states, gates, density matrices, entanglement measures and small quantum algorithms. |
| `AxiomSharp.Sets` | Set theory: finite and symbolic sets, relations, functions, set operations and identities. |
| `AxiomSharp.Statistics` | Descriptive statistics, probability distributions, hypothesis tests and regression. |
| `AxiomSharp.Control` | Linear control systems: transfer functions, Routh–Hurwitz stability with a symbolic gain, state-space models, controllability and observability, step and impulse responses. |
| `AxiomSharp.SignalProcessing` | Signal processing: exact discrete sequences, convolution and correlation, z-transform bridging, digital filters over the rationals with Jury stability test, window functions, FIR and Butterworth design, exact and fast Fourier transforms. |
| `AxiomSharp.Topology` | Topology and geometry of spaces: finite topological spaces, metric spaces, simplicial homology and Riemannian curvature. |
| `AxiomSharp.Algorithms` | Fast general algorithms on spans: vectorised sorting networks, sorting permutations and top-k. Needs no other package. |
| `AxiomSharp.Units` | Dimensional analysis and unit-safe quantities, including absolute temperatures, with exact conversion. |
| `AxiomSharp.Visualization` | Plotting of functions, graphs and statistical data to SVG and bitmaps (SkiaSharp). |

## Building the packages locally

```bash
dotnet pack AxiomSharp.slnx -c Release -o artifacts
dotnet nuget add source "$PWD/artifacts" --name axiomsharp-local
dotnet add package AxiomSharp.Core --prerelease --source axiomsharp-local
```

The version comes from one place, `src/Directory.Build.props` (`VersionPrefix` and `VersionSuffix`);
override it on the command line, for example `-p:VersionSuffix=beta.1`, or `-p:VersionSuffix=` for a stable
version.

Continue with [Getting started](getting-started.md).
