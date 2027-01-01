# Modules

AxiomSharp is split into separate assemblies, each covering one area. All except `AxiomSharp.Algorithms` build on
`AxiomSharp.Core` (expressions and exact numbers); see the [dependency diagram](../articles/architecture.md#module-dependencies). The page
[Mathematical Scope](../articles/scope.md) lists the topics in detail.

| Module | Content | Area |
|---|---|---|
| [Core](core.md) | Expression trees, exact `Rational`/`ComplexOf<Rational>`, number fields and cyclotomic numbers, simplification, equation and inequality solving, `RationalMath` to any precision, worked solutions, LaTeX, Typst and MathML | Number systems, arithmetic, equations |
| [NumberSystems.Conversion](number-systems-conversion.md) | Positional systems, Roman numerals, BCD, bit-exact IEEE 754 binary and decimal formats | Number systems |
| [Logic](logic.md) | Propositional and predicate logic, normal forms, Quine–McCluskey, resolution with paramodulation | Logic |
| [Sets](sets.md) | Set expressions and algebra, structural membership and inclusion, fuzzy sets | Sets |
| [AlgebraicStructures](algebraic-structures.md) | Groups (Schreier–Sims), rings, finite and number fields, polynomial factorisation (LLL, multivariate, over number fields), Gröbner bases (Buchberger, F4), Lie and Clifford algebras, categories | Algebra |
| [Geometry](geometry.md) | Plane, solid and spherical geometry, exact conics and quadrics, trigonometry, tensors | Elementary and analytic geometry, trigonometry |
| [LinearAlgebra](linear-algebra.md) | Symbolic and exact matrices, determinants, exact eigenvalues, singular values and Jordan form, matrix functions, parametric systems | Linear algebra, vectors |
| [AdvancedFunctions](advanced-functions.md) | Gamma, Beta, Bessel (complex order and argument), hypergeometric, elliptic integrals, zeta and more | Functions |
| [Formulas](formulas.md) | Formula catalogue: areas, volumes, definite and multiple integrals | Functions, calculus |
| [Calculus](calculus.md) | Limits, derivatives, integrals (rule-based, Risch, algebraic and elliptic), sums and series, Fourier/Laplace/Z transforms, residues, ODEs and PDEs, vector analysis in any coordinate system | Calculus, differential equations, series and transforms |
| [Statistics](statistics.md) | Descriptive statistics, distributions, exact and asymptotic tests, regression, ARIMA, Bayesian inference | Statistics and probability |
| [Combinatorics](combinatorics.md) | Permutations, combinations, partitions, generating functions, closed forms and recurrences of finite sums, finite and infinite products | Arithmetic (counting) |
| [NumericalAnalysis](numerical-analysis.md) | Root finding, interpolation, quadrature, ODE solvers to arbitrary precision | Numerics |
| [Optimization](optimization.md) | Newton, BFGS, trust region, SQP, barrier methods, exact KKT points, simplex and interior point | Numerics |
| [NumberTheory](number-theory.md) | Primality proofs with certificates (n ∓ 1 and elliptic curves), Pollard, ECM and quadratic sieve, discrete logarithms, CRT | Discrete mathematics |
| [GraphTheory](graph-theory.md) | Shortest paths, spanning trees, flows, planarity, colourings, blossom matching, centrality, isomorphism, multigraphs | Discrete mathematics |
| [FunctionalAnalysis](functional-analysis.md) | Real and complex function spaces, operators, spectral theorem, certified spectra of integral operators | Analysis |
| [Units](units.md) | Dimension-checked quantities, exact conversions, Buckingham π | Applications |
| [Physics](physics.md) | Formula catalogue on top of Units, solving for any quantity | Applications |
| [Quantum](quantum.md) | Exact qubit simulation, gates, density matrices, QFT, Grover, Shor | Applications |
| [Control](control.md) | Transfer functions, Routh–Hurwitz stability with symbolic parameters, dead time, state space, margins, Gramians and norms, model reduction, multirate networks, pole placement, LQR, Kalman filter | Applications |
| [Circuits](circuits.md) | Exact linear circuit analysis: DC, s-domain, transfer functions, input impedance, natural modes, gate delays and timing analysis, transmission lines, values as numbers or letters | Applications |
| [Colour](color.md) | Colour spaces, notations, pixel values, mixing, contrast and colour differences |
| [Finance](finance.md) | Financing solved for any one quantity, repayment schedules, comparison of offers |
| [Astronomy](astronomy.md) | Nominal constants and orbits in their plane |
| [Dynamical systems](dynamics.md) | Fixed points and their type, first integrals, Hamiltonian systems, exact |
| [Antennas](antennas.md) | Dipoles, loop, monopole, arrays, radio links and a numerical thin-wire method |
| [SignalProcessing](signal-processing.md) | Exact sequences and convolution, digital filters with Jury stability, FIR, Butterworth, Chebyshev and elliptic design, multirate processing, wavelets, adaptive filters, spectral estimation, exact DFT and FFT | Applications |
| [Audio](audio.md) | Audio buffers with exact rates, WAV and AIFF, editing, sample rate conversion, generators, biquad cascades |
| [Streaming](streaming.md) | Sample format conversions with defined rounding and saturation, block processor interface |
| [Realtime](realtime.md) | Soft real-time block processing: driver with deadline statistics, dedicated-thread runner, warm-up, simulated device |
| [Topology](topology.md) | Finite topologies, simplicial and cubical homology, cohomology, triangulated manifolds, Riemannian geometry | Geometry |
| [Algorithms](algorithms.md) | Sorting: vectorised networks, about forty comparison sorts from merge sort to driftsort, radix and fractal sort, smallest and largest values | Algorithms |
| [Visualization](visualization.md) | SVG/PNG plots, contours, interactive pages, expression rendering | Output |

Every formula on these pages is validated with the KaTeX parser and every code sample is compiled and
executed as a unit test (see [Writing Documentation](../articles/writing-docs.md)).
