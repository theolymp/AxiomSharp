# Modules

AxiomSharp is split into separate assemblies, each covering one area. All except `AxiomSharp.Algorithms` build on
`AxiomSharp.Core` (expressions and exact numbers); see the [dependency diagram](../articles/architecture.md#module-dependencies). The page
[Mathematical Scope](../articles/scope.md) lists the topics in detail.

| Module | Content | Area |
|---|---|---|
| [Core](core.md) | Expressions, exact `Rational`, `ComplexOf<Rational>`, fixed-point types, simplification, equation solving, output as LaTeX, Typst and MathML | Number systems, arithmetic, equations |
| [NumberSystems.Conversion](number-systems-conversion.md) | Positional (polyadic) number systems, BCD | Number systems |
| [Logic](logic.md) | Propositional and predicate logic, normal forms | Logic |
| [Sets](sets.md) | Set expressions, algebra of sets, fuzzy sets | Sets |
| [AlgebraicStructures](algebraic-structures.md) | Groups, rings, fields, vector spaces, Lie theory, categories | Algebra |
| [Geometry](geometry.md) | Plane and solid geometry, conic sections, trigonometry, tensors | Elementary and analytic geometry, trigonometry |
| [LinearAlgebra](linear-algebra.md) | Symbolic matrices and vectors, determinants, vector geometry | Linear algebra, vectors |
| [AdvancedFunctions](advanced-functions.md) | Special functions (Gamma, Bessel, ...) | Functions |
| [Formulas](formulas.md) | Formula catalogue | Functions, calculus |
| [Calculus](calculus.md) | Differentiation, integration, series, transforms, ODEs/PDEs, vector calculus | Calculus, differential equations, series and transforms |
| [Statistics](statistics.md) | Descriptive statistics, distributions, hypothesis tests, Bayesian inference | Statistics and probability |
| [Combinatorics](combinatorics.md) | Permutations, combinations, discrete structures | Arithmetic (counting) |
| [NumericalAnalysis](numerical-analysis.md) | Root finding, interpolation, numerical integration | Numerics |
| [Optimization](optimization.md) | Unconstrained and constrained optimization, linear programming | Numerics |
| [NumberTheory](number-theory.md) | Primes, modular arithmetic, arithmetic functions | Discrete mathematics |
| [GraphTheory](graph-theory.md) | Graphs, shortest paths, spanning trees | Discrete mathematics |
| [FunctionalAnalysis](functional-analysis.md) | Normed spaces, linear operators | Analysis |
| [Units](units.md) | Physical quantities and unit conversion | Applications |
| [Physics](physics.md) | Physical formulas built on Units and Core | Applications |
| [Quantum](quantum.md) | Exact qubit simulation: states, gates, density matrices, Deutsch–Jozsa, Grover | Applications |
| [Control](control.md) | Transfer functions, Routh–Hurwitz stability with a symbolic gain, state space, step and impulse responses | Applications |
| [SignalProcessing](signal-processing.md) | Exact sequences, convolution and correlation, digital filters with Jury stability, windows, FIR and Butterworth design, exact DFT, FFT and Hilbert transform | Applications |
| [Topology](topology.md) | Finite topologies, metric spaces, simplicial homology, Riemannian curvature | Geometry |
| [Algorithms](algorithms.md) | Sorting: vectorised networks, about forty comparison sorts, radix and fractal sort, sorting permutations, top-k | Algorithms |
| [Visualization](visualization.md) | Plotting and expression rendering | Output |

Every formula on these pages is validated with the KaTeX parser and every code sample is compiled and
executed as a unit test (see [Writing Documentation](../articles/writing-docs.md)).
