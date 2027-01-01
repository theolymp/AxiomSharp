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
| `AxiomSharp` | Meta-package: installs every AxiomSharp module (core, algebra, calculus, linear algebra, statistics, number theory, control, signal processing, geometry, physics and more), the analyzers and the source generator with a single reference. |
| `AxiomSharp.AdvancedFunctions` | Special functions to any number of digits: gamma, beta, Bessel (complex order and argument), hypergeometric, elliptic, zeta, polylogarithms and orthogonal polynomials, exact where a closed form exists. |
| `AxiomSharp.AlgebraicStructures` | Groups (Schreier-Sims), rings, finite fields and number fields, polynomial factorisation, Groebner bases (Buchberger, F4), error-correcting codes (BCH, Reed-Solomon, CRC), modules, Lie and Clifford algebras and categories, with axiom checking and exact computation. |
| `AxiomSharp.Calculus` | Symbolic calculus: limits, derivatives, integrals (rule-based, Risch, algebraic and elliptic), sums and series, Fourier, Laplace and Z transforms, residues, ordinary and partial differential equations, calculus of variations, and vector analysis. |
| `AxiomSharp.Combinatorics` | Exact combinatorics: permutations, combinations, partitions and generating functions, closed forms and recurrences of finite sums (hypergeometric summation, creative telescoping), finite and infinite products. |
| `AxiomSharp.Core` | Core of AxiomSharp: exact rational and complex numbers, exact reals, number fields, immutable expression trees, simplification, equation and inequality solving, evaluation to any precision, worked solutions, and output as LaTeX, Typst and MathML. |
| `AxiomSharp.Formulas` | Library of named engineering and science formulas built on the AxiomSharp expression system. |
| `AxiomSharp.FunctionalAnalysis` | Functional analysis: normed, Banach and Hilbert spaces, real and complex function spaces, linear functionals and operators, the spectral theorem and certified spectra of integral operators. |
| `AxiomSharp.Geometry` | Plane, solid, spherical and analytic geometry with exact arithmetic: points, lines, planes, conics, quadrics, solids, trigonometry, tensors and transformations; convex hulls, polygon boolean operations, Delaunay and Voronoi, Bézier and B-spline curves. |
| `AxiomSharp.GraphTheory` | Graph structures and algorithms: shortest paths, spanning trees, flows, matchings, planarity with certificates, colourings, centrality, isomorphism, multigraphs, dominators, treewidth, chordal graphs, stable matching and Steiner trees. |
| `AxiomSharp.LinearAlgebra` | Symbolic and exact vectors and matrices: determinants, inverses, decompositions, exact eigenvalues, singular values and Jordan form, matrix functions, linear systems with parameters and vector geometry. |
| `AxiomSharp.Logic` | Propositional and predicate logic: Boolean expressions, truth tables, normal forms, Quine-McCluskey minimisation, satisfiability, and resolution with paramodulation. |
| `AxiomSharp.NumberSystems.Conversion` | Conversion between number representations: positional systems of any radix, Roman numerals, BCD, and bit-exact IEEE 754 binary and decimal formats. |
| `AxiomSharp.NumberTheory` | Number theory on big integers: primality proofs with certificates, factoring (Pollard, ECM, quadratic sieve), discrete logarithms, modular arithmetic, Chinese remainders, Diophantine equations, number-theoretic functions, quadratic forms and class groups, Dirichlet characters, p-adic numbers and LLL lattice reduction. |
| `AxiomSharp.NumericalAnalysis` | Numerical analysis with exact or arbitrary-precision arithmetic: root finding, interpolation, minimax approximation, quadrature, differentiation, solvers for ordinary differential equations and grid methods for partial differential equations. |
| `AxiomSharp.Optimization` | Optimization: Newton, BFGS, trust region, SQP, barrier and penalty methods, Lagrange multipliers, complete lists of KKT points, quadratic programming, linear programming by simplex and interior point, and game theory (Nash equilibria, Shapley value). |
| `AxiomSharp.Physics` | Physics formula catalogue on top of dimension-checked units: solve a formula for any of its quantities, with constants and vector quantities. Lagrangian and Hamiltonian mechanics with simulation. |
| `AxiomSharp.Quantum` | Exact quantum computing: qubit states, gates, density matrices, entanglement measures, the quantum Fourier transform, the algorithms of Grover and Shor, stabilizer codes, Clebsch-Gordan coefficients and Wigner symbols. |
| `AxiomSharp.Sets` | Set theory: finite and symbolic sets, set expressions and identities, membership and inclusion, relations, functions and fuzzy sets. |
| `AxiomSharp.Statistics` | Descriptive statistics, probability distributions with moments and generating functions, order statistics, Markov chains and queues, exact and asymptotic hypothesis tests, ANOVA, regression, maximum likelihood estimators, entropy, channel capacity and hidden Markov models, bootstrap and power analysis, principal components, logistic regression, time series (ARIMA) and Bayesian inference. |
| `AxiomSharp.Control` | Linear control systems with exact arithmetic: transfer functions, also with symbolic parameters, Routh-Hurwitz stability, dead time, state space with several inputs and outputs, margins, Gramians and norms, model reduction, multirate networks, pole placement, LQR and Kalman filter. |
| `AxiomSharp.Circuits` | Exact analysis of electrical circuits, values as numbers or letters: DC operating point, AC, time responses, s-domain, transfer functions, equivalents and two-ports; gate networks with delays, hazards, timing analysis and timing diagrams; transmission lines and RC trees; export to Verilog, VHDL, SPICE and Verilog-A. |
| `AxiomSharp.Color` | Colour as exact mathematics: typed sRGB, linear RGB, HSL, HSV, HWB, CMYK, XYZ, Lab, LCh, Oklab, OkLCh and YCbCr with rational matrices, CSS notations, pixel packing and quantisation, mixing, gradients, compositing, contrast, colour differences, block conversion and ICC matrix profiles. |
| `AxiomSharp.Finance` | Financing as exact mathematics: money with a currency, explicit rate kinds, loans with down payment, commission and residual value solved for any one quantity, relations for two, and repayment schedules. Mathematics, not financial advice. |
| `AxiomSharp.Astronomy` | Astronomy as exact mathematics: nominal constants of the Sun, Earth and Jupiter as quantities, orbits in their plane with exact conics, Kepler's and Barker's equations, orbital elements from state vectors, transfers between orbits and the circular restricted three-body problem. |
| `AxiomSharp.Earth` | Earth sciences as exact mathematics: geodesy on the sphere and the ellipsoid, map projections with their distortion, hydrostatic atmosphere layers, water waves and a zero-dimensional energy balance. |
| `AxiomSharp.Biology` | Biology as exact mathematics: DNA, RNA and protein sequences with translation and optimal alignments, crosses and pedigrees, Hardy-Weinberg, and fixation in small populations. |
| `AxiomSharp.Languages` | Formal languages as exact mathematics: finite automata, regular expressions as objects, shortest counterexamples, word counts, generating functions and state diagrams. |
| `AxiomSharp.Dynamics` | Dynamical systems as exact mathematics: autonomous systems with states as variables and parameters as letters, fixed points with completeness reported, proved classification by trace, determinant and discriminant, nullclines, divergence, first integrals and the Hamiltonian test. |
| `AxiomSharp.Antennas` | Antennas and arrays as exact mathematics: dipoles, loop and monopole with pattern, directivity, beam width and radiation resistance; array factors with exact zeros, steering, grating lobes, binomial and Dolph-Chebyshev weights; radio links and matching; a separate numerical method of moments for parallel thin wires. |
| `AxiomSharp.Optics` | Optics as exact mathematics: refraction, lenses and ray transfer matrices with letters, cardinal points, imaging, resonators and Gaussian beams; Fresnel coefficients, thin film stacks, dispersion and prisms; diffraction, interference, Fabry-Perot and Jones and Mueller calculus. |
| `AxiomSharp.Chemistry` | School and first-year chemistry as exact mathematics: elements, formulas, balancing by the integer null space, oxidation numbers, stoichiometry, equilibria, pH and titration, kinetics, thermochemistry and electrochemistry. |
| `AxiomSharp.SignalProcessing` | Signal processing with exact arithmetic: sequences, convolution and correlation, z-transform bridging, digital filters with the Jury stability test, FIR, Butterworth, Chebyshev and elliptic design, windows, test signals, multirate processing, sample rate conversion, biquad cascades, block FFT convolution, wavelets, adaptive filters, spectral estimation, exact DFT and FFT, decibel levels, RMS, frequency weightings (A, B, C, D), octave bands and loudness (LUFS), equalisers, crossovers, compressor curves, dither and noise shaping, distortion and room acoustics, fixed-point filters with overflow bounds and their Verilog and VHDL export. |
| `AxiomSharp.Audio` | Audio samples: planar buffers with exact rates and durations, WAV (PCM, float, extensible, RF64) and AIFF reading, exact integer samples, editing and real-time effects (delay, modulation, drive, bitcrusher, reverb, dynamics, limiter) that chain and mix. |
| `AxiomSharp.Streaming` | Block streaming basics: sample format conversions (8, 16, packed 24 and 32-bit integers, float, double) with defined rounding and saturation on caller-owned spans, and a small stateful block processor interface. |
| `AxiomSharp.Realtime` | Soft real-time block processing on AxiomSharp.Streaming: a driver with one processor per channel and deadline statistics, a dedicated-thread runner against a device interface, warm-up, and a simulated device and clock. |
| `AxiomSharp.Topology` | Topology: finite topological and metric spaces, simplicial and cubical homology, cohomology, triangulated manifolds and Riemannian curvature. |
| `AxiomSharp.Algorithms` | Fast general algorithms on spans: vectorised sorting networks for numbers (AVX-512, AVX2, ARM and portable), comparison sorts from merge sort to driftsort, radix, bucket and fractal sort, sorting permutations and top-k. |
| `AxiomSharp.Units` | Dimension-checked quantities with exact unit conversion, absolute temperatures and dimensional analysis (Buckingham pi). |
| `AxiomSharp.Visualization` | Plots of functions, contours, graphs and statistical data as SVG, PNG and interactive pages, and rendering of expressions. |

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
