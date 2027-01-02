# Changelog

All notable changes to AxiomSharp are listed here, newest first. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/); versions follow [Semantic Versioning](https://semver.org/)
with a pre-release suffix while the API is still settling. Every change that reaches a release goes into
**Unreleased** in the same commit that makes it; a release renames that section to the version and date.

## [Unreleased]

### Added

- [Optimization] Start points as bindings (`NewtonsMethod(f, [x.Is(1), y.Is(1)])`) for the unconstrained and constrained
  methods, and `SimulatedAnnealing` with explicit variables.
- [Physics] Typed `SolveAll` gives exact roots beyond degree two (radicals, or algebraic numbers for rational coefficients), and says why where it cannot.
- [Core] Comparisons without variables are settled by the proven range of `tanh`, `erf`, `erfc`, `exp`, `arctan`,
  logistic quotients and by `exp(x)` against `ln c` before any digits are computed: `tanh(39186) > 1` is false instead of
  undecided, and towers of exponentials answer in milliseconds instead of seconds.
- [Visualization] `SvgPlot.Colors` (`SvgColors`): dark, page-following and transparent SVG plots.
- [Optimization] `ScheduleChartOptions`: width and text size of Gantt charts.
- [Logic] State diagrams mark states and transitions (`StateDiagramOptions`, `DiagramStep` for a step of a run) and can be laid
  out for a narrow display.
- [Logic] `FormulaProof` proves tautologies, contradictions and equivalences with checkable evidence and readable steps; `SatModelList` lists all models with a proof that there are no others.
- [Logic] SAT proofs: `new SatSolver(recordProof: true)` records an LRAT proof (`Proof`), `LratChecker` verifies it against the caller's clauses, `Core` and `MinimalCore` name failed assumptions; LRAT and DRAT text export.
- [Logic] SAT with typed clauses: `SatVariable`, `SatLiteral` (`!x`, `x | !y`), the immutable clause set `Cnf` with DIMACS reading (UTF-16 and UTF-8) and writing, and `SatSolver.Search` with a conflict limit, a `CancellationToken` and the status `SatStatus`.
- [Core] Search by backtracking: `BacktrackingSearch` for own problems with undo (first, next, all, count, uniqueness, node limit and cancellation, no allocation per node in the engine), `BranchAndBoundSearch` with an exact bound, and `Backtracking.Sequences` with a condition.
- [Combinatorics] `ExactCover` (dancing links) with optional items and fewest options, `PolyominoTiling`, and the search problems `QueensProblem`, `SudokuProblem` and `SubsetSumProblem`.

### Changed

- [Core] `ParametricPeriodicSet` joins neighbouring cases that one formula describes and writes intervals that move with the second shift by that shift; the sets are unchanged.
- SVG drawings of all modules shrink with a narrower container (`max-width:100%`) instead of being cut off.
- [Circuits] Switched converters: the steady state reuses the flows it has computed and finds the end of conduction and the
  extremes with fewer evaluations; the drawings of current and voltage are sampled in `double`. Results agree within the requested digits,
  discontinuous conduction is about four times faster. A steady state allocates
  between a sixth and a half of the memory it did, a drawing 12 to 17 kB instead of 3 to 5 MB.
- [Units] Results of inductance, conductance, inductance per length and capacitance per length carry `H`, `S`, `H/m` and `F/m`
  instead of base units.
- [Circuits] `ConverterAnalysis`, `InductionPoint` and `BreakdownPoint` print their values with units, long exact values rounded
  to four digits and marked with ≈; the properties stay exact.
- [Logic] `SatSolver` keeps clauses in one flat buffer: the search takes less time (from a tenth less to a quarter of the time, depending on the problem) and allocates nothing once the
  buffers have grown. The order of the search is unchanged.
- [Docs] The README opens with four short samples and pictures drawn by the library; statements in the README and the
  module pages that no longer matched the code are corrected.
- [Proofs] `tools/prove` also checks the residue forms of `ModAdd` and `ModSub` for every 64-bit modulus, pixel packing,
  the CRC register step, the index of transition tables and the register of convolutional codes, with wider bounds for
  gcd and modular kernels.
- [Core] `FixedPoint64` multiplies and divides in machine words and `Int128` instead of `BigInteger`: same results and
  exceptions, no allocation (product of small values 44 ns and 63 bytes before, 7 ns and 0 bytes after).
- [GraphTheory] `MaximalCliques` and `MaximumClique` work on bit sets up to 4096 vertices (random graphs, same results):
  enumeration 36 to 2.6 ms and 8.8 to 0.4 MB, a maximum clique 14 to 3 ms and 16 to 0.4 MB, a maximum independent set
  10 to 3.5 ms and 11 to 0.7 MB.
- [GraphTheory] `ChromaticPolynomial` keeps its states in one buffer: a grid takes 227 instead of 284 MB, a long chain
  about 80 instead of 120 ms. `GetAdjacencyMatrix` looks up the vertices in a dictionary (800 vertices, dense: 15 to 13 ms).
- [SignalProcessing] `LeastSquaresLattice` reuses its stage arrays: 20000 samples with 16 taps allocate 0.3 instead of 12 MB.
- [Audio] `Wav.ReadPcm` sizes the channels from the frame count of a seekable stream: 8 instead of 25 MB for a million
  stereo frames, about a fifth less time.
- [Core] Compiled expressions reuse their argument array in `Invoke` and `ToFunc1`/`2`/`3`: no allocation for the
  arguments (before 96 bytes per call with three of them), about a fifth less time for `x * y + z`.
- [NumericalAnalysis] The generic `NelderMead` sorts the simplex in place: 5.7 to 1.9 ms and 6.1 to 0.7 MB on a
  four-dimensional Rosenbrock function (20 searches).
- [Combinatorics] The generators of permutations, variations and combinations backtrack over positions instead of
  copying the remaining items: two to four times faster with a quarter of the memory or less.
- [Combinatorics] `BellNumber` uses Aitken's array: B(150) takes 0.8 instead of 87 ms and 0.9 instead of 163 MB
  (`DiscreteStructures.BellNumber`: 12 ms before).
- [Statistics] `Mean`, `Variance`, `InterquartileRange` and `Bootstrap.Resample` no longer copy or wrap lists per call or
  resample (mean of a list: a few dozen bytes instead of 48 KB). [LinearAlgebra] Numerical `Eigen` no longer copies the
  matrix for its norm.

### Fixed

- [Optimization] The solvers no longer return the start point as converged when the objective uses other letters than the
  variables: a `Var.New()` variable named `x0`, `x1`, ... is the default one, every other unbound letter of the objective or a
  constraint throws an `ArgumentException`.
- [Core] `Rational.Parse`/`TryParse` with `NumberStyles` read decimals, exponents and group separators of the culture
  exactly; `"1.443"` and `"1e-25"` were refused. Without a style they read the literals their documentation promised.
- [Core] [Units] Exponents of parsed numbers are bounded, so a short text cannot allocate gigabytes.
- [Core] Rounded forms of values outside the range of `double` (approximate constants, their LaTeX, roots in solver steps,
  `"G6"` of a `Rational`) showed `∞` or 0.
- [Logic] `SatSolver.Solve(0)` throws instead of reading outside the assignment.
- [GraphTheory] Enumerating the result of `MaximalCliques` a second time gives the same cliques.
- [Combinatorics] `Variations.GenerateWithRepetition` and `Combinations.GenerateWithRepetition` with a negative size
  select nothing instead of ending in a stack overflow.

## [0.1.0-alpha.51] - 2027-01-02

### Added

- [Logic] State machines (Moore and Mealy) over objects or enums: simulation, minimisation, equivalence with a shortest
  distinguishing input word, binary, Gray and one-hot encodings, next-state, flip-flop and output equations with unused
  codes, state diagram as SVG.
- [Logic] Reduced ordered binary decision diagrams (`Bdd`, `BddSpace`): operations, exact model count, equivalence,
  quantification, variable order and sifting, conversion from and to formulas, drawing.
- [Circuits] Synthesis of state machines into gates and D, T or JK registers with Verilog and VHDL export.
- [Circuits] Stuck-at faults of gate networks: test patterns by SAT, proof of redundancy, small test sets with coverage.
- [Optimization] Scheduling with quantities: periodic tasks (rate monotonic, deadline monotonic, earliest deadline first),
  response-time analysis, Gantt charts, critical path with slack, Johnson's rule. Optimization now references Units.
- [Units] `PhysicalUnit.Known` lists the units of a dimension and marks conversions with pi.
- [Core] `.Exact` on whole and decimal numbers: `0.Exact.Meters()` is an exact length.
- [Finance] `Money` formats with `N` (digit groups) and `F` according to a culture.
- [Core] Periodic inequalities with parameters, described by cases as a `ParametricPeriodicSet`: a shift next to a bound,
  two different shifts and a letter in front of the variable, such as `sin(k x) > 0`.
- [FunctionalAnalysis] Affine arithmetic: `AffineForm` with shared `NoiseSymbol` objects, and `AffineArithmetic.Bound` for
  expressions over boxes, intersected with interval arithmetic.
- [Algorithms] Suffix arrays (`SuffixArray`): linear induced sorting, common prefixes, pattern search, number of distinct
  substrings, longest repeated and common substring; Burrows-Wheeler transform and its inverse.
- [Physics] Potential flow in the plane (`PotentialFlow`, `JoukowskiAerofoil`): elementary flows that add, exact velocity,
  stream function, pressure coefficient, stagnation points, lift per length, lines of flow as SVG.
- [Physics] Statistical mechanics: ensembles of levels (`ThermalEnsemble`), Ising chains and lattices counted exactly with a
  seeded Monte Carlo estimate (`IsingLattice`), ideal Bose and Fermi gases (`QuantumGas`).
- [Units] Quantity kinds for circulation, force per length, fluid density, heat capacity and number density.
- [Quantum] Hydrogen-like and oscillator states (`HydrogenState`, `OscillatorState`): exact wave functions and expectation
  values, nodes, most likely radius, transitions, orbital sections as SVG. Quantum now references Physics and Units.
- [Circuits] MOSFET and bipolar transistor as parts: operating point with checked region, exact square law, small-signal values
  and gain.

### Fixed

- [Core] A family of roots divided by a negated letter is written with the sign in the numerator.
- [Core] Periods without a rational quotient are named as the reason of a refusal.
- [Core] `Rational` formats with a precision (`F30`, `N2`, `E20`, `P1`, `C2`) round the fraction itself: values with large parts
  went through `double` and showed wrong digits after the 17th, and more than 28 places were filled with zeros.

## [0.1.0-alpha.50] - 2027-01-02

### Fixed

- [Core] The complex methods on `ComplexOf<Rational>` keep their error below $10^{-\text{digits}}$ in both parts: a hyperbolic
  tangent or tangent far from the real axis is $1$ or $i$ instead of an `OverflowException`, and the Gamma function of a large
  complex number has correct digits.
- [Units] `UnitSolver` values and `Evaluate` with quantities keep their digits whatever the unit: a tiny length is no longer 0
  or noise. Approximate results of exact formulas keep theirs too. A value below $10^{-1000}$ that is not told apart from 0
  counts as 0.
- [Core] The last value of `EvaluateStepwise` is the one of `Evaluate`; a rounded 0 between the steps is no divisor.
- [Core] The exact `Compile` keeps the accuracy promise of `Evaluate`: `exp(-100)*exp(99)` is no longer 0.

## [0.1.0-alpha.49] - 2027-01-02

### Added

- [Statistics] Source coding (`DiscreteSource<T>`: r-ary Huffman, Shannon-Fano-Elias, arithmetic coding, unique
  decodability) and dictionary compression (`Lz77`, `Lz78`, `Lzw`).
- [Statistics] Modulation: exact constellations with error rates, link budget, Gaussian channel capacity, raised cosine
  pulse and eye diagram. Statistics now uses Physics.
- [AlgebraicStructures] Convolutional codes with exact transfer function and Viterbi decoding; LDPC codes with bit
  flipping and sum-product decoding.
- [Visualization] `CommunicationPlots`: code tree, trellis, noisy constellation, error rate curves, eye diagram.
  Visualization now uses AlgebraicStructures.
- [Core] Letters in the shift of trigonometric equations and inequalities (`ShiftedPeriodicSet`), nested mixtures of
  periodic sets and intervals, and `gamma(x+h) = c` with exact integer roots.
- [Core] Quotients of logarithms of powers of one base are simplified to rational numbers.
- [AdvancedFunctions] Fast `double` algorithms for Bessel functions of integer order, gamma, lnGamma, erf and erfc,
  also in `Compile<double>`.
- [Optics] `ThinFilm.Reflectance` and `Transmittance` over spans of wavelengths.
- [Earth] `GeographicPosition.DistancesTo` for many points in `double`.
- [Physics] `MechanicalSimulator<T>.Fork()` for further runs without compiling again.
- [Physics] Decay chains with exact amounts over time, equilibrium and dating (`Nuclide`, `DecayChain`); special relativity
  (`FourMomentum`, `LorentzTransformation`, `Worldline`, two-body decay and threshold energy); stress and strain
  (`StressTensor`, Mohr circle, von Mises and Tresca, strain rosettes, `IsotropicMaterial`); SVG drawings.
- [Chemistry] Hueckel method (`PiSystem`), isotope patterns (`IsotopePattern`), exact point groups (`PointGroup`) and
  crystals with structure factors and powder patterns (`CrystalLattice`, `Crystal`).
- [Biology] X-linked crosses, pedigree probabilities (`PedigreeAnalysis`), chi-square test of offspring counts and Punnett
  squares.
- [Core] `gamma(x+h) = c` on `x + h > 0` is also solved for `c < 1` (two certified roots or a proven empty set), and
  `gamma(g) = 0` is proven to have no solution.
- [Core] Two waves of equal amplitude and slope with letters, such as `sin(x+k) - cos(x-k) = 0`, are solved with a
  `Requirements` entry for the values of the letters at which every x is a solution.
- [Core] Mixtures of periodic sets and intervals are intersected when the intervals cover the parts that differ.
- [Circuits] Per-unit bases with exact conversion and transformers (`PerUnitBase`), load flow by Newton's method with the
  exact two-bus case (`LoadFlow`).
- [Circuits] DC motor with static friction, resisting or driving loads (`LoadKind`) and a start in phases with exact breakaway (`DcMotor`) and induction machine (`InductionMachine`).
- [Circuits] Buck, boost and buck-boost converters with periodic steady state (`SwitchedConverter`) and PWM spectra.

### Changed

- [AdvancedFunctions] The `double` Bessel functions of integer order no longer run the exact series; they are much faster
  and have an absolute instead of a correctly rounded accuracy near zeros.
- [Core] Solutions with a letter as slope are written as `(2*n*pi - m)/k`, without doubled signs.
- [Core] The refusal of inequalities with letters in trigonometric arguments names the reason.
- [Core] Factorisation over Q works modulo primes with Hensel lifting and recombination (degree sets, lattice reduction)
  instead of a search over sets of approximate roots: the characteristic polynomial of a path with 30 vertices takes
  milliseconds instead of more than a minute, and factors of high degree are no longer left unproven.
- [AlgebraicStructures] `RationalPolynomials.Factor` shares this routine.
- [Core] What cannot be decided is no longer claimed: `Condition.Decide` gives `null`, `Condition.Holds` throws
  `AccuracyException`, a solver keeps the condition as a requirement or falls back to another method.
- [Core] An evaluation that cannot reach its accuracy throws `AccuracyException` (an `ArithmeticException`). Registered
  functions and `FunctionRegistry.Register`/`EvaluationContext.WithFunction` accept a Lipschitz constant for a proved bound.

### Fixed

- [Core] Solution families with letters are written as plain sums, `k + 2 * n * pi` instead of `-(-k - 2 * n * pi)`.
- [Core] A small value no longer counts as 0: `exp(-1000) > 0` is decided, `Condition.Holds`, roots, domain and guard
  checks and inequalities use one sign test (proved positive, zero, negative, or undecided).
- [Calculus] Identity tests and signs of sequences treat `exp(-200) sin x` as not identically 0.
- [Core] `Evaluate` keeps its accuracy through whole expressions: `exp(-100)*exp(99)` gave 0, `exp(-60)*exp(59)` 0.3733.
  Every step carries an error bound and the working digits grow until it is small enough; `EvaluateDouble` and
  `Real.ToDouble` keep relative accuracy.
- [Core] Values next to poles are accurate: `tan`, `cot`, `sec`, `csc`, `coth` and `csch` add working digits where the
  inner value is tiny (`csc(1e-20)` was wrong in the last ten digits), and `arsinh` of a large negative number no longer
  cancels. Every kernel of `RationalMath` states its error bound.
- [Physics] [Visualization] Mohr's circles keep the axis numbers clear of the principal stresses; the edges of a drawn code
  tree no longer cross the numbers in its nodes.
- [Core] `tanh` and `coth` of a large argument answer at once: `tanh(39186) > 0` took several seconds.

## [0.1.0-alpha.48] - 2027-01-02

### Added

- [Core] Interval arithmetic for `gamma`: certified roots and inequalities on bounded ranges that keep away from the poles,
  for positive arguments and between the poles.
- [Dynamics] Complete periodic orbits with exact fractions for maps of one state built from `abs`, such as the tent map.
- [Core] Periodic sets and families joined or intersected with an interval or a half-line are solved:
  `InequalityResult.Mixture` (`PeriodicMixture`); within bounds the result stays finitely many intervals.
- [Statistics] Measured values with standard uncertainty and units (`Measured`: readings, tolerances, notation `1.234(5)`)
  and propagation through any formula by exact derivatives with correlations, budget, Welch-Satterthwaite, second-order terms
  and a seeded Monte Carlo check.
- [Statistics] Curve fitting (`CurveFit.Of`): models linear in their parameters are solved exactly, others by
  Levenberg-Marquardt; parameters come with covariance, units, bounds, prediction band, chi squared, AIC and BIC.
- [Circuits] Three-phase systems: balanced and unbalanced star and delta, neutral and star point shift, power,
  two-wattmeter method, compensation capacitors, symmetrical components, bus faults, Clarke and Park transforms.
- [Circuits] Scattering parameters of circuits and from Z, Y and ABCD and back, cascade, reflection figures, stability
  and maximum gain, matching by L-section, quarter-wave line and stub, Smith chart. Circuits now uses Visualization.

### Fixed

- [Statistics] Density and quantile of Student's t distribution with many degrees of freedom: milliseconds instead of
  minutes or an exception; the incomplete beta function keeps its digits for large parameters.
- [Core] Equations with cot, sec and csc are solved exactly, through arctan, cos and sin.
- [Core] An empty solution list that proves nothing is no longer written like a proven one: `SolutionResult.HasNoSolution` tells them apart, the text form writes `[?]`, and roots without a closed form say whether there may be more.
- [Core] A letter k in an equation is no longer taken for the integer that numbers a periodic family: `sin(x - k) = 0`
  has the solutions `k + n*pi`, where `n` is a free letter. `SolutionResult.Parameters`, `InequalityResult.Parameters`
  and `PeriodicIntervalSet.Index` name it.
- [Visualization] Exact curve evaluation no longer hangs where values grow without bound, such as `exp(1/tan(x))`; such
  points are a gap.
- [Biology] `PredatorPrey.Verify` decides that the invariant is a first integral also with letters for the positive
  rates; it reported `Undecided`.
- [Core] Inequalities and equations of monotone sums with a zero at an end of the domain, such as
  `arcosh(x) + sqrt(x - 1) > 0`, are solved instead of being refused.
- [Core] Alternatives of an equation with families and a single point name the point only once: `sin(x) = 0 | x = pi`
  no longer lists `pi` beside the family that contains it.
- [Core] Families of equations run upwards with `k` also when the argument falls: `tan(-x) = 1` gives
  `-pi/4 + k pi`, without the superfluous condition `cos(-x) != 0`.
- [Core] `arcoth`, `arsech` and `arcsch` (and `asec`, `acsc`) work where the other area functions do: `Expression.Parse`
  read `arcoth(x)` as the product `a r coth(x)`; `Compile<double>` and the conversion to `Real` were missing.
- [Calculus] Antiderivatives of `arcoth`, `arsech` and `arcsch`.
- [Core] The square root of a nested surd whose inner radicand is too large to factor stays symbolic instead of throwing
  `InvalidOperationException`.

## [0.1.0-alpha.47] - 2027-01-01

### Added

- [Core] Equations with infinitely many solutions joined by `|` with single points or other such equations give one list
  of families: `sin(x) = 0 | x = 5`, `sin(1/x) = 0 | cos(1/x) = 0`.
- [Physics] Whole, rational and decimal numbers multiply and divide a `PhysicalVariable` in both orders (`2 * g * h`).
- [Biology] Nerve cells: Nernst and Goldman-Hodgkin-Katz voltages, leaky integrate-and-fire in closed form,
  FitzHugh-Nagumo with its Hopf points, Hodgkin-Huxley with a compiled right-hand side and spike times, passive cable.
- [Earth] Seismology: travel times in a layered earth and two layers back from picks, epicentre and origin time, elastic
  wave speeds, seismic moment and moment magnitude.
- [Core] `decimal` converts implicitly and exactly to `Expression`: `0.7m` is accepted wherever an expression is expected, and `long` too.

### Changed

- [Core] Inequalities with one trigonometric function of a linear argument against a constant take the ends in closed
  form, about 10 to 100 times faster with the same sets; conditions joined by `|` solve each side only once. `tan(2x - 1) < -3`,
  formerly refused, is solved, and `cot(x) > 1/2` has the exact end `arccot(1/2)`.
- [Biology] Steady-state velocity, shares and concentrations are free of common numerical content: `1000 * s / (20 * s + 3)`
  instead of `50000 * s / (1000 * s + 150)`.
- [Earth] Transverse Mercator, UTM, MGRS and Gauss-Krueger: the series is computed about 10 times faster and summed by
  Clenshaw's recurrence (a point with known coefficients 5 to 10 times faster). Far from the central meridian, high
  precisions gain digits: at $f = 1/100$ and 50 digits, 46 degrees away, the former result was off by 4e-39 m.

### Fixed

- [Core] `||x| - 1| = |x| - 1` gave only `-1` and `1` in one order of the sides; the answer is `|x| >= 1`.
- [Core] `floor(x) - 2 + 1/(x - 2) - 1/(x - 2) = 0` is solved: `2 < x < 3`.
- [Core] An error while testing whether a denominator vanishes no longer counts as a pole: the result says that it is
  not decided.
- [Packaging] The analyzer and the generator are packed from the real build output, also with `-p:AxiomArtifacts`.

## [0.1.0-alpha.46] - 2027-01-01

### Breaking changes

- [Core] `==`, `Equals` and `Assert.Equal` on two `ImmutableArray<T>` results compare the underlying array by reference, not the elements; use `a.SequenceEqual(b)`.
- [Core] Array results of records are `ImmutableArray<T>`: `CertifiedPoint.Value`, `Lower`, `Upper` and `UndecidedBox.Lower`, `Upper`. Write `[.. point.Value]` where a `Rational[]` is needed.
- [LinearAlgebra] `Vector.Elements` is `ImmutableArray<Expression>`, a read-only view without copying; before, it handed out the inner array. Write `[.. vector.Elements]` for an own array and build a new `Vector` instead of assigning to an element.
- [SignalProcessing] `AdaptiveResult`, `LatticeResult`, `PowerSpectrum`, `Spectrogram` (`Power` is `ImmutableArray<ImmutableArray<double>>`), `FrequencyResponseData`, `LoudnessReport` and `WaveletDecomposition` (`Details` too, so `Length` instead of `Count`) hold `ImmutableArray<double>`. Write `[.. result.Output]` for a `double[]`, `.AsSpan()` for a span, `result.Power.IndexOf(x)` for `Array.IndexOf(result.Power, x)`.
- [Control] `BodeData`, `SingularValueData`, `NyquistData`, `LqrResult.ClosedLoopPoles`, `ExactLqrResult.K` and `ClosedLoopPolynomial`, `ExactKalmanResult.Gain` and `ErrorPolynomial` are `ImmutableArray<T>`; write `[.. result.K]` for an array. `KalmanFilter.State` is a `ReadOnlySpan<double>` view of the current state; write `filter.State.ToArray()` to keep a snapshot.
- [GraphTheory] `AssignmentResult.RowToColumn` is `ImmutableArray<int>`; write `[.. result.RowToColumn]` for an `int[]`.
- [NumberTheory] `ReducedLattice.Basis`, `Transform` and `IntegerRelation.Coefficients` are immutable arrays; write `[.. reduced.Basis[i]]` for a row as `Rational[]`.
- [NumericalAnalysis] The nodes, values, weights and coefficients of `BarycentricInterpolant`, `BarycentricInterpolant<T>` and `SplineResult<T>` are `ImmutableArray<T>`; write `[.. spline.Knots]` for an array.
- [Optimization] `OptimizationResult<T>.Point` is `ImmutableArray<T>`; write `[.. result.Point]` where a `T[]` is needed, e.g. as the next start point.

### Added

- [Generators] The source generator writes `[assembly: AssemblyMetadata("UsesLibrary", "AxiomSharp")]` into assemblies that use it, once per assembly, so that use under the licence can be recognised. It holds only the name of the library: no user data, and nothing is sent ([details](docs/articles/analyzers.md#the-mark-naming-the-library)).
- [Visualization] `SamplingOptions.Evaluation` (`CurveEvaluation.Compiled` or `Exact`).
- [Biology] Trees of descent: distance matrices with additivity and ultrametric tests, UPGMA and neighbour joining with
  exact lengths, Fitch and Sankoff parsimony, Newick reading and writing; substitution models of Jukes-Cantor and Kimura
  with exact transition matrices and distances.
- [Biology] Enzyme kinetics: mechanisms as graphs of enzyme states with the King-Altman steady state, exact with
  letters; Michaelis-Menten with competitive, uncompetitive and mixed inhibition solved for every quantity, and the course
  of the substrate with Lambert W.
- [Biology] Compartment models with the basic reproduction number by the next-generation matrix and the herd immunity
  threshold; SIR, SEIR and SIS with final size (Lambert W) and peak; logistic growth in every direction; predator and prey
  with its invariant.
- [Earth] `GreatCircle.Waypoint(fraction, digits)` gives waypoints in decimals; the arc is solved once and reused, so a route
  of many points is fast.
- [Earth] Local frames: east-north-up and north-east-down around a point, azimuth, elevation and range to a target.
- [Earth] Notations: degrees, minutes and seconds with hemisphere letters, MGRS squares with corners, including the Norway, Svalbard and polar cases, and geohash cells with bounds.
- [Earth] Datum shifts from NTv2 grid files brought by the caller: both byte orders, sub-grids, bilinear interpolation, inverse by iteration, accuracy from the file.
- [Earth] Ready-made systems fixed by definition (WGS 84, ETRS89, DHDN, UTM, Gauss-Krueger, Web Mercator with its true scales, UPS, EPSG numbers) and the polar stereographic projection of the ellipsoid.
- [Earth] Datum shifts with three, seven and fourteen parameters (both rotation conventions, true inverse, stated accuracy and area of use) and least-squares estimation of the parameters from points with residuals.
- [Earth] The ready-made datum shift `HelmertShift.DhdnToEtrs89` (EPSG 1776, 3 m), with a notice on its origin and terms in the package.
- [Earth] Reference systems as objects: datums with prime meridian, geographic, geocentric and projected systems, positions that know their system, one conversion between any two with a status of its own where no datum path is given.
- [Core] `|` and `&` of periodic conditions with a common period, as in `sin(x) > 0 | cos(x) > 0`.
- [Statistics] `TestResult.IsStatisticExact` and `IsPValueExact` say whether a number is exact or rounded.
- [Logic] `BooleanExpression.Variable()` takes the name from the C# variable, as `Var.New()` does.
- [Physics] Own laws take rearrangements and known values by variable object: `law.Solve(h, (v, 14), (g, 49.Over(5)))`.
- [Units] `DimensionalAnalysis.BuckinghamPi` takes physical variables and `(x, dimensions)`; `PiGroup.ExponentOf` takes the
  variable.
- [Calculus] `MultivariableFunction.Evaluate(x.Is(1), y.Is(2))` and `SecondOrderPDE` with its variables.
- [Geometry] `PredicateExpression.Holds(x.Is(2))`.
- [Control] `H2Minimum.Variable` is the parameter that was chosen.
- [SignalProcessing] Room modes, delays, distances and comb filters take quantities: `new CombFilter(1.Milliseconds())`,
  `room.Modes(100.Hertz(), 343.MetersPerSecond())`; plain numbers stay m, s, m/s and Hz.
- [Units] The missing prefixed short forms, among them `Nanocoulombs()`, `Milliwatts()`, `Millibars()`, `WattHours()` and
  `PerSecond()` for rates.

### Changed

- [Visualization] Curves are sampled with compiled `double` arithmetic and a rounding error bound, exact only where the bound
  is too large: 3 to 75 times faster, 3 to 30 times fewer bytes. `CurveEvaluation.Exact` gives the former behaviour.
  `CurveSampler.AutoRange` treats values that differ only by rounding (relative spread up to $10^{-11}$) as constant.
  Curves such as $e^{1/\tan x}$, whose values exceed every `double` next to a pole, no longer take seconds or more to draw.
- [Calculus] The adaptive integrator reuses its stage buffers: trajectories allocate about half as much.
- [SignalProcessing] FFT, analytic signal, short-time Fourier transform and the exact DFT take temporaries from a pool or
  work in place: 35 to 98 percent fewer bytes, the same results.
- [LinearAlgebra] Determinant, inverse and solve of `Matrix<T>` eliminate in a pooled array: a `double` solve of size 50
  allocates 1 KB instead of 22 KB.
- [GraphTheory] Dijkstra, breadth-first search, Kruskal, Prim and the strongly connected components size their collections
  and walk the edges without allocating: 23 to 64 percent fewer bytes.
- [Core] A product of numbers and reciprocals is one quotient with the sign in front: `-3 / (sqrt(2) * sqrt(5))`,
  `1 / ln(2)`.
- [Core] Readable solutions: in numeric closed forms a rational factor or a divisor such as `3 * pi` divides a sum term by term
  (`1/12 * pi + k * pi`), and a family over all integers `k` counts upwards.
- [Core] LaTeX, Typst and MathML write a minus sign instead of a plus followed by a negative summand.
- [LinearAlgebra] Symbolic 2x2 eigenvalues cancel the trace: `[a, 1; 1, a]` has `a - 1`, `a + 1`; triangular matrices give
  their diagonal.
- [Control] `ParametricTransferFunction.Variable` is the variable that was passed in, not a new one of its name.
- [Core] The cache of simplified expressions no longer searches itself when it is full: 20,000 random expressions kept in
  memory simplify in 3 s instead of 43 s.

### Fixed

- [Core] `Simplify` gives the same result when applied twice; `1/(2/ln 2)` and `ln(exp(-2))` are reduced; the steps of
  `log_x(2)^2 + 1 = 0` no longer claim a vanishing denominator.
- [Physics] `Simulate` refuses a negative value for a letter mass of particles.
- [Units] A rounded `Quantity` keeps its approximation mark as a typed quantity and in formulas solved with it.
- [Earth] The relative error of the deep and shallow water limits is never negative.
- [Astronomy] Elements from the periapsis of an orbit with a letter eccentricity carry the condition `e > 0`; elements
  from a state vector accept an irrational gravitational parameter.
- [Earth] Geodesic (direct problem), atmosphere and water wave calculations record their steps.
- [Languages] `ToSvg` draws in `currentColor` instead of black.
- [Core] A polynomial in `log_b u` with no real root, such as `log2(x)^2 + 1 = 0`, says so instead of showing steps with
  roots of negative numbers.
- [Earth] Computed longitudes that round beyond the date line came out as an unevaluated "number minus a whole turn" (map projections, geodetic coordinates from Cartesian ones, the direct geodesic problem).
- [Core] `EquationSolver` and `Condition.Solve` agree: `x^2 exp(x) = 0` through a condition, `cos(1/x) = 0`,
  `sqrt(x^2) = x` and `abs(x) = x` through the solver.
- [Core] Equations with absolute values, signs or steps keep their domain: `abs(x)/x = 1` gives `x > 0`, not `x ≥ 0`.
- [Control] `MinimizeH2Norm` failed with a `NullReferenceException` for a parameter declared with `Var.New()`.

## [0.1.0-alpha.45] - 2027-01-01

### Breaking changes

- [Core] `Expression.ToString()` writes only the brackets it needs: `((1/6 * pi) + (2 * (k * pi)))` is now
  `1/6 * pi + 2 * k * pi`, `(-1 * n)` is `-n`, `(x^(1/2))` is `sqrt(x)`, `e(1)` is `e`. Code that compares or splits the
  text has to be adapted; LaTeX, Typst and MathML output is unchanged for the same expression tree.
- [LinearAlgebra] A symbolic 2x2 matrix with trace 0 has the eigenvalues `±sqrt(-det)`: `-sqrt(cosh(1))` instead of
  `-1/2 * sqrt(4 * cosh(1))`.
- [Calculus] `LimitValue.IsExact` describes `Value`: for an irrational limit such as `e` it is now `false`, although the exact
  term is known. Code that used it to ask for an exact limit checks `Symbolic` as well.

Chemistry: parameters take quantities with units, a plain number means the coherent SI unit, results with a dimension are
`SiResult<TKind>`. Masses are in kg and molar masses in kg/mol (before: g and g/mol):

| Before | After |
|---|---|
| `sugar.Molecular(180)` | `sugar.Molecular(180.GramsPerMole())` or `Molecular(new Rational(9, 50))` |
| `run.Yield("H2O", 36)` | `run.Yield("H2O", 36.Grams())` |
| `formula.MolarMass(("Tc", 97))` | `formula.MolarMass(("Tc", 97.GramsPerMole()))` |
| `formula.MolarMass().Value` is 18.015 (g/mol) | `Value` is 0.018015 (kg/mol) |
| `run.Mass("H2O")`, `Electrochemistry.Mass(...)`: `Expression` in g | `SiResult<Mass>` in kg |
| `Stoichiometry.Moles(species, quantity)`: `Rational` | `SiResult<AmountOfSubstance>` |
| `Concentration`, `Dilute`, `StockVolume`, `Mix`: `Expression` | `SiResult<Concentration>`, `SiResult<Volume>` |
| `React` with `(ChemicalFormula, Quantity)` or `(ChemicalFormula, Expression)` arrays | `(ChemicalFormula, ReactantAmount)` |
| `water.StrongAcid(c)` with `c = new Rational(1, 10)` (mol/L) | `water.StrongAcid(0.1m.MolesPerLiter())`; the number 100 is the same |
| `reaction.Equilibrium(4, ("H2", 1), ("I2", 1))` | `("H2", 1.MolesPerLiter()), ("I2", 1.MolesPerLiter())` |
| `IdealGas`, `Thermochemistry`, `Electrochemistry`, `Kinetics`, `RateLaw`: `Expression` results with a dimension | `SiResult<TKind>`; `ToString()` includes the unit, `.Value` is the number as before |
| `HessResult.Value`: `Expression` | `SiResult<MolarEnergy>`; add entropies with `EntropyOfReaction` |
| `RateLaw`, `Kinetics`, `Mechanism` concentrations in mol/L | mol/m³ (`1.MolesPerLiter()` or 1000); first-order constants are unchanged |
| `Solubility.Molar` result in mol/L | `SiResult<Concentration>` in mol/m³ |
| `HydrogenIons()`: `Expression` in mol/L | `SiResult<Concentration>` in mol/m³; `Ph()` is unchanged |
| `EquilibriumState` values: `Expression` in mol/L | `SiResult<Concentration>` in mol/m³ |
| `Titration.VolumeAt`, `EquivalenceVolumes`: `Expression` | `SiResult<Volume>` |

Antennas: parameters with one dimension are `Si<TKind>`, results with a dimension `SiResult<TKind>`. Numbers and
expressions compile unchanged; lengths of elements and arrays remain multiples of the wavelength.

| Member | Old | New |
|---|---|---|
| `Antenna.VacuumImpedance`, `Impedance`, `RadiationResistance()`, `InputResistance()` | `Expression` | `SiResult<ElectricResistance>` (printed with unit) |
| `Antenna.BeamWidth()` | `Expression` | `SiResult<Angle>` |
| `Antenna.InMedium`, `Pattern`, `LinearArray.Factor`/`Power`/`Pattern`, `PlanarArray.Factor`, `NumericalWireModel.Gain` | `Expression`/`Rational` | `Si<TKind>` |
| `RadioLink(...)`, `WavelengthOf`, `ReceivedPower` | `Quantity` | `Si<TKind>`; rad/s and letters are refused; `Frequency` and `Distance` are in Hz and m |
| `RadioLink.EffectiveArea` | `Quantity` result | `SiResult<Area>` |

Every circuit parameter with one physical dimension takes a `Si<TKind>` instead of an `Expression`: a typed quantity such
as `4.7.Kiloohms()` or `50.Hertz()`, or a plain number or expression in the coherent SI unit. Source that passes numbers or
expressions compiles unchanged; a method group such as `Func<Expression, TwoTerminal>` does not. An angular frequency is
never guessed: an untyped `Quantity` in `Hz` or `1/s` is refused, `50.Hertz()` means $100\pi$ rad/s.

| Member | Old | New |
|---|---|---|
| parts, elements, sources, `TransmissionLine`, `LineEnd`, `RcTree`, `SolveAc`, `TimeToReach` | `Expression` | `Si<TKind>` |
| `VoltageSource.Frequency`, `CurrentSource.Frequency`, parameter `frequency` | `Expression?` | `AngularFrequency`, `Si<AngularFrequency>` |
| `AcSolution.Omega` | `Expression` | `AngularFrequency` |
| `Phase`, `InitialVoltage`, `InitialCurrent` | `Expression?` | `Si<Angle>`, `Si<ElectricPotential>`, `Si<ElectricCurrent>`; `ValueOrNull` reads them |
| `SeriesTermination`, `ParallelTermination` | parameter `driver` | parameter `resistance` |
| `TemperatureInterval<T>.FromQuantity` | a quantity in °C was read with its offset (20 °C as 293.15 K) | throws |

In Optics, too, every parameter with one physical dimension takes a `Si<TKind>` (plain numbers and expressions mean metres
and radians), and results with a dimension are `SiResult<TKind>`, which converts to `Expression` and names its unit.
Quantities such as `500.Nanometers()` and `45.Degrees()` are exact.

| Member | Old | New |
|---|---|---|
| lengths and angles of `RayMatrix`, `Lens`, `GaussianBeam`, `Resonator`, `Grating`, `Diffraction`, `Interference`, `FabryPerot`, `ThinFilm`, `Fresnel`, `Refraction`, `Prism`, Jones and Mueller matrices | `Expression` | `Si<Length>`, `Si<Angle>` |
| results with a dimension, such as `ImageResult.Distance`, `CardinalPoints`, `FocalLength`, angles | `Expression` | `SiResult<TKind>` |
| `ToString` of these results | `15` | `15 m` |
| constructors of `ImageResult` and `CardinalPoints` | `Expression` | `SiResult<Length>` |
| overloads taking `Quantity` (`SingleSlit`, `Grating`, `FromWaist`, `ThinLens`, `Image`, `OfThickness`, `AtWavelength`) | separate | covered by `Si<TKind>`; `Lens.Image(Quantity, Quantity)` stays |
| `Dispersion.Index(wavelength, unit)` | `Quantity` | `Si<Length>` |

Status, method and other values from a closed set are enums instead of strings. The member keeps its name; readable
text that the enum does not carry is in `Description`.

| Member | Old | New |
|---|---|---|
| `EquationSolver.SolutionResult.Method` | `string` | `SolutionMethod`; text in `Description` |
| `ProblemSolution.Method` | `string` | `SolutionMethod`; text in `Description` |
| `InequalityResult.Method` | `string`, comma separated | `InequalityMethod` flags; text in `Description` |
| `ISystemSolver`, `IProblemOptimizer` | `Name` only | additionally `Method` (default `SolutionMethod.Registered`) |
| "No method found a solution" | text | `SolutionMethod.None` |
| "Identity" | `Method == "Identity"` | `Method == SolutionMethod.Identity` |
| `LimitValue.Method` | `string` | `LimitMethod`; text in `Description` |
| `ODESolution.Method`, `DifferentialSolution.Method`, `DifferentialSystemSolution.Method` | `string` | `DifferentialMethod`; text in `Description` |
| `Method` of the results of `NumericalIntegration` and `MultipleIntegration` in Calculus | `string` | `QuadratureMethod`; rule and size in `Description` |
| `LimitResult.Method` of sequences | `string` | `SequenceMethod`; text in `Description` |
| `ConvergenceResult.TestMethod`, `SeriesTestResult.Test` | `string` | `ConvergenceTest`; text in `Description` |
| `IntegralResult.Method` | `string` | `IntegrationRule`; text in `Description` |
| `SpecialIntegralResult.FunctionType` | `string` | `SpecialFunctionKind`; text in `Description` |
| `TheoremCheck.Theorem` | `string` | `IntegralTheorem`; name in `Description` |
| `JacobiEllipticIntegral(function, u, k)` | `string` | `JacobiFunction` |
| `LPResult.Status`, `QPResult.Status` | `"Optimal"`, `"Infeasible"`, `"Unbounded"`, `"Max iterations reached"` | `ProgramStatus` (`Optimal`, `Infeasible`, `Unbounded`, `IterationLimit`) |
| `OptimizationResult.Method`, `OptimizationResult<T>.Method`, `ConstrainedOptimizationResult.Method` | `string` | `OptimizationMethod`; text in `Description` |
| `RootResult.Method`, `RootResult<T>.Method` | `string` | `RootFindingMethod`; text in `Description` |
| `IntegrationResult.Method`, `IntegrationResult<T>.Method` | `string` | `QuadratureMethod`; text in `Description` |
| `InterpolationResult.Method` | `string` | `InterpolationMethod`; text in `Description` |
| `SplineResult.BoundaryCondition` | `"Natural"`, `"Clamped"`, `"Linear"` | `SplineBoundary` |
| `FunctionInversion.KernelKind` (return value) | `string?` | `FunctionKernel?` |
| `SpectralEnclosure.Method` | `string` | `SpectralMethod` |
| `MechanicalSimulator.Method` | `string` | `SymplecticMethod` |
| `ShorResult.Method` | `string` | `ShorMethod` |
| `TestName` of `TestResult`, `NonparametricTestResult`, `UnitRootTestResult` | `string` | `StatisticalTest`; text in `Description` |
| `BayesianEstimate.PriorType`, `LikelihoodType` | `string` | `ConjugateFamily`; text with parameters in `PriorDescription`, `LikelihoodDescription` |
| `TimeSeriesDecomposition.DecompositionType` | `string` | `DecompositionModel` |
| `Resolution` `Clause.Rule` | `string` | `ClauseRule` |
| `InteractivePlotter` options `Theme` | `string` | `PlotTheme` |

Physics: `PhysicalVariable` is no longer sealed (`PhysicalVariable<TKind>` and `DimensionlessVariable` derive from it), and
`SiResult<AngularFrequency>` now names its unit `rad/s` (before: empty). The string forms and `Quantity` parameters are
unchanged.

Units and species: `VectorQuantity.Of` refuses °C, °F and degree units (it dropped the offset or the factor π before),
`VectorQuantity.In` refuses °C and °F, and `PhysicalVariable<TKind>` refuses a scale temperature such as °C. `Mechanism.Rates` and
`Mechanism.Solve` return `SpeciesValues`, which implements `IReadOnlyDictionary<string, Expression>`; source code compiles unchanged.

### Added

- [Core] Periodic inequalities such as `sin x > 1/2` or `tan x >= 1` are solved: `InequalityResult.Periodic` holds a
  `PeriodicIntervalSet` (period and the part of one period) with `Contains`, `Complement`, `Union`, `Intersect` with
  another periodic set or with a bounded interval, text and LaTeX. For such a result `Solution` throws
  `InvalidOperationException`; before, solving threw `NotSupportedException`.
- [Core] Inequalities bounded on both sides may have a bound on a zero (`sin x > 0` with `0 < x < 10`), and the domain of
  the variable serves as a missing bound. A closed form is searched once per function instead of once per root.
- [Core] More equations are solved: products with a sine or cosine factor (`x sin x = 0`, the union over the factors),
  `sin(r/x^2) = c`, `e^(1/x) = c`, `sqrt(x^2) = x` as a condition, proofs that `erf(x) = 1` or `tanh x = 1` have no
  solution, and `arccos(x/(1 + x^2)) > 0` as all reals.
- [Earth] New module `AxiomSharp.Earth`: ellipsoids and geodetic coordinates, geodesics to a chosen number of digits, great circles and rhumb lines.
- [Earth] Map projections with inverse and distortion: Mercator, transverse Mercator with UTM zones, Lambert conformal conic, Albers, azimuthal and sinusoidal.
- [Earth] Hydrostatic atmosphere layers, potential temperature, dew point, geostrophic wind and linear water waves.
- [Earth] Zero-dimensional energy balance with ice-albedo feedback: equilibria, stability and hysteresis.
- [Languages] Context-free grammars with typed rules: shapes, cleaning and Chomsky normal form with stages, parsing with
  trees as text and SVG, exact tree counts, ambiguity witness or LL(1) proof, word counts, right-linear grammars and automata;
  pushdown automata with stack traces; Turing machines with step limit, loop proof and trace.
- [Languages] New module: finite automata over letters of any type with states as objects, subset construction, Hopcroft minimisation, boolean and regular operations, and equivalence and inclusion with a shortest counterexample.
- [Languages] Regular expressions as objects with operators, Glushkov automaton, state elimination, simplification and LaTeX.
- [Languages] Counting words: exact counts, linear recurrence, generating function, closed form, growth rate, enumeration and uniform random words.
- [Languages] State diagrams as SVG and DOT.
- [Dynamics] Numerics in any floating point type: `DynamicalSystem.Compile<T>` with `Trajectory` and `Poincare`
  sections located on the dense output, `LargestLyapunovExponent` for flows and maps (an estimate with error
  indication), and `IteratedMap.BifurcationDiagram`.
- [Calculus] `AdaptiveIntegrator`: the Dormand-Prince method, until now internal, is public and generic over the floating
  point type, with step output, dense output and events with direction (`CrossingEvent`); `ValueAt` uses it unchanged.
- [Logic] `Evaluate`, `QuineMcCluskey.Minimize` and `KarnaughMap.From` take the variables themselves:
  `f.Evaluate(p.Is(true), q.Is(false))`, `Minimize([a, b], ...)`.
- [Core] The certified root search and inequalities handle `erf`, `sign`, `floor`, `ceil`, `round`, `frac` and
  `heaviside`. A jump is never taken for a root; a box around a jump across zero stays undecided.
- [Core] `SolverOptions.WorkLimit` and `Problem.Solve(..., CancellationToken)`: long eliminations, factorisations and root isolations stop; a reached limit is reported in `ProblemSolution.Limit` and is never "no solution". Off by default.
- [Dynamics] `FixedPoints`, `Bifurcations` and `Regions` take a cancellation token; the first two also `SolverOptions` with the work limit.
- [Astronomy] New module `AxiomSharp.Astronomy` with the nominal constants of the Sun, the Earth and Jupiter
  (IAU 2015 resolution B3) as quantities.
- [Astronomy] Transfers (`OrbitTransfer`: Hohmann, bi-elliptic, plane change, combined) and the rocket equation.
- [Astronomy] Circular restricted three-body problem: exact Lagrange points (also as lengths from two masses or gravitational parameters), zero-velocity function, Jacobi constant and linear stability of the triangular points; kind `GravitationalConstant` (G is a measured value and is given by the caller).
- [Astronomy] Orbits in space: `OrbitState` and `OrbitalElements`, with circular, equatorial and radial motion as types of
  their own.
- [Astronomy] Orbits in their plane (`Orbit`: ellipse, parabola, hyperbola) with anomalies, Kepler's equation to requested
  digits, Barker's equation in closed form, the position after a time and `OrbitFormulas`.
- [Units] `Terahertz()`, `FrequencyUnit.Terahertz` and `PhysicalUnit.Terahertz`.
- [Units] Astronomical unit, Julian year, light year and parsec (`au`, `yr`, `ly`, `pc`), `LengthUnit.AstronomicalUnit` and
  `LightYear`, `DurationUnit.JulianYear`, short forms, and the kinds `GravitationalParameter`, `SpecificEnergy` and
  `SpecificAngularMomentum`. The power of π of the parsec does not turn `km/s/Mpc` into an angular velocity or `au/pc` into an
  angle; an `int`-typed quantity whose unit factor does not fit no longer stops the conversions of the other units.
- [Finance] `Percentage.FromFraction` builds a share from an exact fraction.
- [Chemistry] The rate constants of a `Mechanism` and the prefactor of `Kinetics.Arrhenius` can be quantities, checked
  against the order of the step or reaction.
- [Calculus] `DefiniteIntegral.FormulaRequirements()` gives the conditions of the formula, such as `k ≠ 0` for the integral of
  `exp(-k t)`; `Compute` records them as steps.
- [Units] Quantities for chemistry: `AmountOfSubstance<T>`, `Concentration<T>`, `MolarMass<T>`, `MolarEnergy<T>` and
  `MolarEntropy<T>` with short forms (`2.Moles()`, `0.1m.MolesPerLiter()`, `18.GramsPerMole()`) and the matching
  `Si<TKind>` kinds.
- [Dynamics] `Bifurcations(parameter)`: fold, transcritical, pitchfork and (for two states) Hopf bifurcations with exact
  critical values, transversality, first Lyapunov coefficient and super- or subcritical type.
- [Dynamics] `FixedPoint.Regions()`: the type of a fixed point by conditions on the parameters.
- [Dynamics] `IteratedMap` for $x_{n+1} = f(x_n)$: fixed points and periodic orbits of minimal period, multiplier and stability,
  proved period doublings (logistic map at $r = 3$ and $1 + \sqrt 6$), exact and compiled orbits, cobweb data.
- [Dynamics] New module `AxiomSharp.Dynamics`: fixed points of autonomous systems (points, families, sets), their type and
  stability from proved signs, first integrals and the Hamiltonian test in the plane.
- [Physics] Collisions (`Collision`, `MovingBody`, `ContactBody` with friction and spin), `Impulse`, `Lever`, and contacts as
  events of mechanical simulations (`Contact`, `MechanicalSystem.WithContact`, `Impacts`).
- [Color] ICC table types `mft1`, `mft2`, `mAB` and `mBA` as typed objects, evaluated multilinearly or tetrahedrally,
  exact with `Rational`.
- [Color] Printer and CMYK profiles convert: `Cmyk<T>` in and out of `IccTransform`, rendering intents, block conversions,
  soft proof (`IccDevice.Proof`), gamut check by the `gamt` table, `Cmyk<T>.TotalInk` and `IsWithinInkLimit`.
- [Color] Interpolation of table conversions can be chosen (`IccInterpolation`), separately for the source table.
- [Calculus] `Variational.Functional([r, phi], ...)` with `var r = Var.New();`, `Derivative(phi, 1)`, `Momentum(phi)` and `Subject(G, mu)`
  with the multiplier as an object. The forms with names stay.
- [Units] Static members of `PhysicalUnit` for the common units and `value * unit` for a `Quantity`.
- [Physics] `VectorQuantity.Of` and `In` with a unit object; `PhysicalVariable<TKind>` without a unit or with a unit object.
- [Chemistry] `var (a, b, c) = mech;` or `mech["A"]` gives the species of a `Mechanism`; `mech.Solve(t, (a, 1))`, `mech.Rates()[a]`.
- [Logic] `Predicate.New()`, `FunctionSymbol.New()` and `ConstantSymbol.New()` give symbols with a fixed number of arguments: `P[x]`,
  `f[x, y]`, `Interpretation<T>.With(P, h)`, `FiniteDomain<T>.AddPredicate(P, h)`; two symbols of the same name stay apart.
  `Interpretation<T>.Evaluate(formula, (x, value))` and `WithSubset(S, elements)` take variable objects.
- [Calculus] Variable objects for the polar area and arc length, the economic applications, the substitutions with a new variable,
  `SubstitutionIntegration`, the Poisson integral, `ComplexFunction.FromExpression` and the substitution variable of `SolveHomogeneous`.
- [SignalProcessing] Elliptic low-pass and high-pass by order (1 to 12): `EllipticFilter.LowPassOfOrder`, `HighPassOfOrder`,
  `LowPassStopEdge`, `HighPassStopEdge`.
- [SignalProcessing] The elliptic filters by order as sections: `EllipticFilter.LowPassSections`, `HighPassSections`.
- [SignalProcessing] `DynamicsCurve.Apply` takes a sample rate and times with units. The module now references `AxiomSharp.Units`.
- [Calculus] The ordinary differential equation solvers (separable, linear, Bernoulli, exact, homogeneous, linear with
  constant coefficients, `FirstOrderODE`) take variables as objects.
- [Topology] `RiemannianMetric` takes coordinates, new coordinates and velocities as variable objects
  (`new RiemannianMetric([r, theta], g)`, `Variables`); results contain the caller's objects, and two coordinates of one
  name stay apart.
- [AlgebraicStructures] `LinearCode.WeightEnumerator(x, y)` and `MultivariatePolynomials.Content(f, x)` /
  `PrimitivePart(f, x)` take the variables as objects; samples of `Eliminate` and `RankCases` show the object form.
- [LinearAlgebra] Variables as objects: `CharacteristicPolynomial(t)`, `CharacteristicPolynomialExpression(t)`,
  `Spectral.QuadraticFormMatrix(q, x, y)`, `Spectral.PrincipalAxes(q, [x, y], [u, v])` and `GeneralSolution(t)` work on the
  caller's variables; the string forms forward to them. `GeneralSolution` given too few variables as objects throws.
- Antennas: element lengths, array spacings and wire dimensions with their unit, together with the wavelength or the
  frequency (`Antenna.Dipole(75.Centimeters(), wavelength: 1.5.Meters())`); phases as angles in `WithPhases`.
- Audio, Control, Realtime: overloads that take sample rates, frequencies and times with their unit next to the numbers
  (`ToneGenerator.Sine(48.Kilohertz(), 48000, 440.Hertz())`, `plant.ZeroOrderHold(100.Milliseconds(), 20)`,
  `plant.MagnitudeAt(5.Hertz())`); the new types (in Units) are `DurationValue`, `HertzValue`, `SamplingRate` and `AngularValue`. The three modules now
  depend on Units.
- [Physics] Formulas are solved with variables and quantities:
  `PhysicsFormulas.Electricity.Ohm.Solve(PhysicsVariables.Voltage, PhysicsVariables.Resistance.Is(5.Ohms()), PhysicsVariables.Current.Is(3.Amperes()))`
  returns an exact `SiResult<ElectricPotential>`; `SolveAll` and `SolveFor` take variables too. `PhysicsVariables` holds the
  variables of the catalogue, and a quantity of the wrong kind does not compile. `VectorLaws` takes typed quantities or plain
  SI numbers for mass, charge, current and Coulomb's constant.
- [Units] Kinds for amount of substance, momentum, spring stiffness, torque, moment of inertia, angular momentum and
  acceleration, linear density, intensity, fields, flux, material constants and refractive power.
- Optics takes quantities first and returns results with units (`SiResult<TKind>`); `Nanometers()`, `Micrometers()`, `LengthUnit.Micrometer`, `LengthUnit.Nanometer`, `AtIncidence` of thin films.
- Circuits: gate networks and RC trees are addressed by objects. Nets are `BooleanVariable`s declared with
  `GateNetwork.Nets(out var a, ...)` or `Net.New()`; gates, stimuli, simulation results, timing reports, registers and test
  benches take them; `RcTree` takes circuit nodes.
- Circuits: delays, waveform times, resistances and capacitances take quantities (`2.Nanoseconds()`, `1.Kiloohms()`,
  `2.Picofarads()`); plain numbers mean seconds, ohms and farads.
- Units: `Microseconds()`, `Nanoseconds()`, `Picoseconds()`, `Farads()`, `Microfarads()`, `Nanofarads()`, `Picofarads()`.
- Units: typed quantities `Capacitance<T>`, `Inductance<T>`, `Frequency<T>`, `AngularFrequency<T>`, `Angle<T>` with short
  forms (`440.Hertz()`, `10.Millihenries()`, `45.Degrees()`); `Si<TKind>` for parameters that take a quantity or a plain
  number in SI; `DurationUnit.Picosecond`.
- Circuits: AC analysis at a rational multiple of $\pi$, such as the 50 Hz of the mains.
- New module and package `AxiomSharp.Finance`: financing with down payment, commission and residual value, solved for any
  one quantity; relations for two unknowns, repayment schedules, comparison of offers, money with a currency and explicit
  rate types. Mathematics, not financial advice.
- Physics: mechanics with variables as coordinates, `Mechanics.Particles([a, b], points, potential)` and
  `Mechanics.Lagrangian(y, v => v * v / 2 - g * y)`; velocities, momenta, accelerations, amplitudes and simulation states are
  read by coordinate object, start values and equilibria are given as pairs, `WithForce`, `WithDissipation` and
  `WithConstraint` take formulas in the variables, explicit time is a variable (`time:`).
- Physics: `PointMass` takes a mass with its unit, `Simulate` takes the step as a duration (`1.Milliseconds()`);
  `MechanicalSimulator<T>.StepSize`.
- Circuits: `Part.Block` places a circuit as a part of another one, nested too; its parts, pins and nodes are reached by object, `block[r1]`, `block[op.Plus]`, `outer[inner][r1]`.
- Core: `[CapturesName]` marks a method with an optional `string? name`; `var r1 = Part.Resistor(1000);` names the part `r1`.
- Circuits: every query takes a part or a pin where it takes an element name or a node; `Voltage(part)` is the voltage across it.
- Circuits: all elements as parts for wiring: inductors and initial values, sources with phase and frequency, controlled sources taking the controlling part, `Part.IdealTransformer` with windings and `Part.Coupling`.
- Circuits: circuits wired from objects, `[vin & u & Ground, vin & r1 & vout & (r2 | c) & Ground]`, with `Circuit.Nodes`, parts and pins: `&` (or `*`) is series, `|` parallel, `Plug` the method form; the string forms stay.
- Core: equations with logarithms to a base, quotients as arguments and constant factors, such as `log2((1-x)/x) = 0`;
  identities such as `ln(x^2) = 2 ln x` report `Identity` with their conditions.
- Core: `Simplify` proves sums of logarithms of positive rationals zero (`ln 6 - ln 2 - ln 3`) and shortens them; rational values with a base are folded (`log2 8 = 3`, `log6 4 + log6 9 = 2`).
- Documentation: second page under "Papers", following Shannon's theory of communication of 1948: entropy, source
  coding, channel capacity and the band-limited Gaussian channel.
- [Biology] Heredity: crosses with dominance kinds and linkage, Hardy-Weinberg with the exact test, pedigrees with inbreeding coefficients.
- [Biology] Moran and Wright-Fisher models with exact fixation probabilities, expected times and heterozygosity.
- [Biology] New module `AxiomSharp.Biology`: DNA, RNA and protein sequences with translation, and exact global, local and semi-global alignment with affine gaps and the number of optimal alignments.
- Astronomy: `Orbit.FromSemiMajorAxis` with a letter as eccentricity returns the elliptic or hyperbolic orbit when the sign of $a$ is known, with the condition on $e$.
- Physics: `VectorQuantity.Of` takes expression components, and a magnitude with an angle (`Of(10.Newtons().ToQuantity(), 30.Degrees())`).
- Astronomy: `Orbit.Compile<T>()` and `RestrictedThreeBody.Compile<T>()`, fast floating point forms of the position after a time and of the zero-velocity function.

### Changed

- [Units], [Earth], [Core] Rounded results print as decimals after `≈` with the digits that were asked for instead of a
  long fraction; `Quantity.IsApproximate` and `ApproximateDigits` carry the mark. Value and equality are unchanged.
- Dynamics: the values of the states (`FixedPoint.Values`, `FixedSet.Values`, `FixedPointFamily.Values`, `Bifurcation.Point`) are now an `ImmutableSortedDictionary`, listed by the names of the states; their order followed string hashes and changed from run to run. `PeriodDoubling` prints long exact values as decimal numbers.
- Astronomy: `RestrictedThreeBody.Points` is several times faster: the real root of each quintic is picked by exact root counting (Sturm) and isolated once.
- Results print readably: records with lists or dictionaries show their entries instead of type names (at most eight, with the count); recurrences, generating functions, closed forms, solver results and equilibria print as formulas. `RestrictedThreeBody` prints its mass ratio without computing the points.

### Fixed

- [Calculus] The normal form used by the exact algorithms keeps the mark of approximate numbers.
- [LinearAlgebra] The adjugate of a symbolic 1x1 matrix is 1 (it was 0), so its inverse is no longer 0.
- [Calculus] `LimitValue.IsExact` is `false` when `Value` is a rounding of an irrational limit (`e`, `ln 2`): the exact
  term is `Symbolic`, and the new `ToExpression()` returns it (or a marked number for an extrapolated limit).
- [Calculus] `IteratedIntegrals` and field integrals of approximate input are no longer reported as exact, and keep the
  mark; `CriticalPoint.IsExact` says whether the coordinates are exact or rounded.
- [Calculus], [Statistics] `IsApproximate` on quadrature results, unit-root and nonparametric test results and Monte-Carlo
  p-values says when a value comes from a rule, an approximating distribution or a simulation.
- [Geometry] `Ellipse2D.PerimeterApproximation()` of numbers is a number marked as approximate.
- [Core] `Condition.Solve` returns the empty set only with a proof. Before, $\sin\frac1x = 0$, $\lfloor x\rfloor = 2$ or
  $\operatorname{sgn} x = 1$ gave $\emptyset$, and $|x| = x$ gave $\{0\}$; they now give families, step intervals and
  $[0, \infty)$, and equations no method decides throw `NotSupportedException`. Complex roots are no longer listed as real
  solutions. $\tanh x < 1$ and $\operatorname{erf} x < 1$ hold everywhere.
- [Dynamics] `PeriodDoubling.ToString` names the points of the orbit: two orbits that double at the same value were
  printed alike.
- [Core] An arc or area function compared with a value returned a rounded fraction as if it were exact
  (`arcosh x = 1`, `arccos x > 1`). All twelve are undone now (`arcosh x = 1` gives `cosh 1`), and a value outside the range
  gives no solution.
- [Core] A number that is only known numerically is written with `≈` (in solution sets and in LaTeX) and has
  `ConstantExpression.IsApproximate`, so it cannot be taken for an exact fraction.
- [Core] `exp(ln a)` for a positive constant and `erf(0)` simplify.
- [Core] The cube root of zero no longer appears in the roots of `x^3 = a` (`x^3 > 2` gives `(cbrt 2, ∞)`).
- [Core] `arcosh x > 0`, `arsech x > 0`, `arccos x > 0` and `arcsch x > 0` threw `NotSupportedException` (and `Problem.Solve`
  answered "unknown"). The domain of the function is part of the answer now, also for `arccos x < π`,
  `arcsin x < π/2` and `arcsch x` against a constant.
- [Core] `RootOfExpression.AllRoots` isolates the roots of a polynomial once instead of once per root.
- [Core] `Simplify` gives `atan2` of constants the exact angle for the special values of the arctangent, in all four quadrants
  and on the axes (`atan2(sqrt 3, -1)` is $2\pi/3$).
- [Physics] A formula took a negative mass given through `Is`; a certainly negative one is refused now.
- [Units] The product of a length and an angle given as results (`radius * angle`) did not compile (ambiguous call).
- [Audio] `new FdnReverb<T>(48000, default)`, and the same call of `RoomReverb`, `DelayEffect` and `PingPongDelay`, did not
  compile (ambiguous call).
- [Antennas] `Antenna.Dipole(length, wavelength)` and the other factories with two quantities did not compile (ambiguous
  call). The unit now decides between wavelength and frequency.
- [Core] `Solve` of an inequality with `arcosh` or `artanh` threw `UnknownFunctionException`, as did `coth`, `sech`, `csch`,
  `arcoth`, `arsech`, `arcsch`, `arcsec`, `arccsc`, `arccot` and `cbrt`. They are solved now, with the ends of their domains.
- [Calculus] The message for a pole inside the range names it (`t = sqrt(2)`, `t = pi/2`, or `t ≈ 1.133` where there is no
  closed form) instead of printing a long fraction. `3 tan t` and `tan t + t` from 0 to 2 throw instead of returning a value.
- [Calculus] Definite integrals with letters no longer give a value across a pole: `k/t^2` from -1 to 1 and `1/t^2` from
  -1 to `T` had finite values. A pole that certainly lies inside throws, a pole that depends on letters gives conditions
  (`DefiniteIntegral.Continuity()`, also recorded as steps), and continuity that cannot be decided is reported.
- [Core] Inequalities with `lambertwm` or `lambertw` no longer report an empty set where they have solutions
  (`Fn.LambertWm1(a) < 0`, `Fn.LambertW(a) < -1/2`): the ends of the domain cut the sign chart.
- [Core] Different variables of one name no longer keep `Simplify` from collecting like terms (`a b - b a` is 0), and
  `SimplifyFully` gives 0 for a difference whose normal form is zero.
- [Core] Complex solutions no longer carry conditions that the imaginary unit certainly satisfies, such as `i ≠ 0` for
  `x y = 1, x + y = 0`. An `i` that the equation itself contains keeps its conditions.
- [Core] A cubic or quartic with a rational root reports what solved it: `SolutionMethod.RationalRoots` (or `Factorisation`)
  instead of "Cubic formula".
- [Core] `sqrt(2)/sqrt(2)` and `pi/pi` simplify to 1 (so `asin(1/2 · sqrt(2)/sqrt(2))` is `pi/6`), and the negation of a
  negative number prints `(-(-1))` instead of `(--1)`.
- [Core] `sqrt(pi^2/4)` simplifies to `pi/2`, so `x (x - pi/2) + tan x - tan x = 0` discards `pi/2`, where `tan` is not
  defined, instead of listing it with an undecided condition.
- [Topology] Christoffel symbols, Riemann, Ricci and scalar curvature come out tidy: the plane in polar coordinates has curvature
  `0` and the unit sphere `2` instead of long unreduced expressions.
- [SignalProcessing] Turning exact filter sections into numbers (`FilterSections.ToFilter`) evaluates every repeated radical once:
  the elliptic filter of order 4 took about 1.3 s on a desktop (much longer in a browser) and now takes milliseconds.
- Fourier series by name, the first-order ODE solvers and vector-field potentials return the variables of their inputs instead of shared
  ones of the same name; `Substitute(x.Is(...))` and the cancellation of a common factor work with two variables of one name.
- Circuits: results carry the variables that went in (`Var.New()` letters stay themselves, not the shared variable of
  the same name): transfer functions, impedances, Laplace, DC, AC, transient and two-port results, their conditions, delays
  and stability conditions. The same holds for `Routh.StabilityConditions` and the symbolic Lyapunov results.
- Core: different variables that share a name were merged by several algorithms and gave wrong results (factorisation,
  parametric ranks, `Tidy`, polynomial rings, `Compile` with typed parameters and a context, infinite products, recurrences, circuit solutions,
  Routh ranges). They are now kept apart; analyses that only know names throw an `ArgumentException` naming the variable.
  Listed variables with equal names work in `Factor`, `KktPoints`, `CriticalSet` and quadratic programming.
- Core: a polynomial ring over typed variables returns those symbols from `ToExpression` and rejects other variables of the
  same name. A value bound by name (`("x", 2)`) still reaches every variable of that name.
- Core: `ln x = ln(-2)` has no real solution (it returned `exp(ln(-2))`); `log2(x*x) = 4` gives `4` and `-4` instead of an
  unreduced expression.
- Core: `Fn.Log2` and `Fn.Log10` equations have solutions (`log2((1-x)/x) = 0` gives `1/2`, `log10 x = 2` gives `100`);
  they work in inequalities and interval root finding and require a positive argument.
- Core: `Simplify` collects quotients that differ only in numbers, so terms in `1/ln 2` cancel.
- Core: an identity between logarithms no longer lists a condition that another one implies (`x*x > 0` beside `x > 0`).
- Core: conditions are read from an equation, inequality or system as written: `(x+3)(x-1) + ln x - ln x = 0` gives only
  `1` (it also gave `-3`), and `x/x - 1 = 0` lists `x != 0`.
- Core: `ln x + x = 3` is solved by `W(e^3)` (it reported no solution). Where roots exist without a closed form the
  method reads `Roots isolated, no closed form`, with the isolating intervals in the steps.
- Core: a polynomial in `log2`, `log10` or a logarithm to another base is solved in that logarithm: `log2(x)^2 = 4`
  gives `4` and `1/4` (it gave `exp(sqrt(...))` forms).
- Core: inequalities such as `ln((1-x)/x) > 0` are solved by comparing the arguments (they threw `NotSupportedException`).
- Core: `SolveSystem` tries both equations and unknowns for substitution, so `ln x + ln y = 3, x - y = 2` is solved
  (`Substitution failed` before); candidates outside a domain are skipped.
- [Core] A number marked `≈` no longer turns into an unmarked one: arithmetic, `Simplify`, `Expand`, `Substitute`, calculus,
  LaTeX/Typst/MathML output and complex numerical roots keep the mark, no cache swaps it for its exact twin, and exact
  algorithms refuse such input or report `IsExact = false`.
- [Calculus] `LHopitalRule` returns the exact term of a limit instead of its rounded value, and `ClassifyExtrema` marks a
  rounded extremum value.
- [Astronomy] [Statistics] [Optimization] [SignalProcessing] [Finance] Rounded results are marked `≈` (hyperbolic anomaly,
  evaluated orbit state, principal component variances, numerical optima, elliptic filter gain); `Money.Rounded` keeps
  `IsExact = false`.
- [Core] `Condition.Solve` answers an equation with infinitely many solutions with `InequalityResult.Families` instead of an
  `InvalidOperationException`, and no longer returns the empty set where the solutions are only unknown. An identity such as
  $x/x = 1$ gives every number at which both sides are defined.
- [Core] Inequalities with `acot`, `asec` and `acsc` are no longer refused because of a limit that is not attained or the
  end of the domain, and `floor`, `ceil` and `sgn` compared with a number are solved.

## [0.1.0-alpha.44] - 2026-12-31

### Added

- Calculus: `Limits.LimitCases` and `LimitAtInfinityCases` compare orders of growth with letters in bases, exponents and
  arguments: `a^x/b^x`, `a^x/(1 + a^x)`, `(x^a - 1)/(x^b + 1)`, `sin(ax)/sin(bx)` (for `b != 0`).
- Calculus: residues and Laurent coefficients at essential singularities of `exp(c/z^k)` over one linear factor, and of
  exp, sin and cos of `a + c/z^k`, such as `e^(1/z)/(1 - z)` and `cos(z/(z - 1))`.
- Documentation: new area "Papers" with a first page that follows the RSA paper of 1978 line by line in code.
- Color: ICC profiles of versions 2 and 4: reading with checks for damaged files, deterministic writing, conversion
  through matrix and gray profiles (exact, and for pixel buffers), rendering intents and black point compensation.
  Profiles with lookup tables are read and listed, not converted.
- Color: `RgbSpace.AdobeRgb` and `ColorSpaces.Adaptation` between two given whites.
- New package `AxiomSharp.Chemistry`: the 118 elements with configurations and NIST atomic weights, chemical formulas
  with molar mass, reactions balanced by the exact null space, oxidation numbers and half-equations.
- Chemistry: limiting reactant, masses, yield, empirical and molecular formulas, concentrations and dilution.
- Chemistry: law of mass action with exact roots, coupled equilibria, pH of acids, bases and buffers, titration curves
  and solubility products.
- Chemistry: rate laws, consecutive and reversible reactions, mechanisms as differential equations, Arrhenius, Hess's
  law, Gibbs energy, equilibrium constants, ideal gas, Nernst equation and Faraday's laws.
- New package `AxiomSharp.Optics`: ray transfer matrices with letters, thin and thick lenses, mirrors, cardinal points,
  imaging, resonator stability and modes, Gaussian beams; Snell, total reflection, Fresnel coefficients with absorbing
  media, thin film stacks, Cauchy and Sellmeier dispersion with your own coefficients, Abbe number and prisms.
- Optics: single, double and N-slit diffraction, gratings, the Airy pattern with zeros of J1, Fresnel integrals and the
  straight edge, two-beam interference, Fabry-Perot, Jones and Mueller calculus.
- Physics: analytical mechanics (`Mechanics`): Lagrangians from energies or point masses, equations of motion with forces,
  damping and constraints, Hamiltonians with Poisson brackets, conserved quantities, equilibria, normal modes and allocation-free
  symplectic simulation. `AxiomSharp.Physics` now depends on `AxiomSharp.Calculus`.
- Calculus: calculus of variations (`Variational.Functional`): Euler-Lagrange equations with steps for several functions and higher
  derivatives, cyclic and Beltrami first integrals, natural and transversality conditions, isoperimetric side conditions, first
  and second variation, the Legendre condition, and solving through the differential equation solvers.
- SignalProcessing: `SlidingMeter` (peak, mean square, RMS, crest factor) and `SlidingCorrelation` over the last samples of a
  stream, without allocation; `SlidingCorrelation.Of` for the exact correlation of two sequences.
- Audio: live meters for running signals: `LiveLoudness` (momentary, short-term, integrated, range, true peak; the same
  values as `LoudnessMeter`), `LevelMeter` (peaks with hold and fall, RMS, crest factor, clip counter) and `StereoMeter`
  (correlation, balance, mid and side).
- Audio: `DynamicsProcessor<T>` and `LookAheadLimiter<T>` report their gain reduction (`IGainReduction`).
- SignalProcessing: `SignalGenerator` (sine, sweeps, saw, square, white and pink noise as plain samples; exact sequences
  where the values are rational), `FftConvolver<T>` (partitioned block convolution), and `Periodogram`, `Welch` and
  `Spectrogram` of a function or expression on an interval. `ToneGenerator` and `ConvolutionReverb<T>` use them with the
  same output as before.
- New package `AxiomSharp.Color` (namespace `AxiomSharp.Colors`): typed colours in sRGB, linear RGB, HSL, HSV, HWB, CMYK,
  YCbCr, XYZ, Lab, LCh, Oklab and OkLCh, exact rational matrices derived from the primaries, Bradford adaptation, the sRGB
  transfer curve and the CIE daylight locus, with worked steps.
- Color: `CssColor` reads and writes hex, `rgb()`, `hsl()`, `hwb()`, `lab()`, `lch()`, `oklab()`, `oklch()` and named
  colours with exact numbers and error positions; `NamedColors`.
- Color: pixel values: `Quantization` (1 to 16 bits, full and limited range, exact error), `PixelPacking` (channel orders,
  RGB565, RGB555, 10-10-10-2) and `PremultipliedAlpha`.
- Color: `ColorMix` and `Gradient<T>` (nine spaces, four hue paths), Porter-Duff `Compositing`, WCAG `Contrast`,
  `ColorDifference` (CIE76, CIE94, CIEDE2000) and `Gamut.ReduceChroma`.
- Color: `ColorBlocks`, allocation-free span conversions for whole images with the values of the scalar path.
- Audio: `RoomReverb<T>`, a stereo room reverberator for listening (pre-delay, all-pass diffusion, eight damped delay lines;
  decay times at 0 Hz and at half the sample rate). `Mix` now also works for effects with one input and two outputs: the dry
  signal goes to both sides.

### Changed

- SignalProcessing: `Fft.Transform` of real samples needs a transform of half the length, and lengths that are not a power of two
  share one table of factors: about four times as fast for 242,970 samples, which spectra and periodograms gain from as well.
- **Breaking:** `BiquadCoefficients`, `BiquadCascade<T>`, `SampleConverter<T>`, `Resampler<T>`, `ArbitraryResampler<T>` and
  `ResampleFilter` moved from `AxiomSharp.Audio` to `AxiomSharp.SignalProcessing` (namespace and package), without
  forwarding types. Add `using AxiomSharp.SignalProcessing;`. `AudioBuffer<T>.Filter` and `Resample` are unchanged.
- Core: `Rational` keeps numerator and denominator in two machine words and switches to `BigInteger` only when a value does
  not fit. A value takes 24 bytes instead of 32, arithmetic and comparisons on word-sized values are faster and no longer
  allocate; results, hashing semantics and the public API are unchanged. A value beyond 64 bits costs 48 bytes more, and
  reading `Numerator` or `Denominator` of a word-sized value now constructs the `BigInteger`.
- LinearAlgebra: exact products of `Matrix<Rational>` whose scaled entries stay below $2^{31}$ in magnitude add their dot
  products with AVX-512, AVX2 or SSE4.1, with the results of the scalar path.

## [0.1.0-alpha.43] - 2026-12-30

### Added

- Core: `Fn.Atan2`, `Fn.Beta`, `Fn.Polygamma`, `Fn.BesselJ/Y/I/K`, `Fn.EllipticF/E/Pi` and `Fn.Hypergeometric1F1/2F1`, and
  `FunctionRegistry.Register(name, arguments, function)` for functions of several arguments.
- **Breaking:** `MultiArgFunctionExpression` moved from `AxiomSharp.Calculus` to `AxiomSharp.Core.Expressions`; the Geometry
  type `BinaryFunctionExpression` now derives from it, so its nodes are function nodes (LaTeX writes them as
  `\operatorname{atan2}(y, x)`, their equality and visitors are those of function nodes).
- Core: `Fn` has a typed member for every unary function the library evaluates (trigonometric, hyperbolic and their inverses,
  gamma family, error functions, exponential, sine and cosine integrals, `Li`, elliptic integrals, step and impulse
  functions), and `KnownFunctions` holds the canonical names. New evaluable names: `asec`, `acsc`, `arcoth`, `arsech`,
  `arcsch`, `round`, `frac`, `li`, `inverseerf`.
- Core: the error for a special function whose package is not referenced names the package.
- Analyzers: AXS0007 (info) reports a known function named by a string literal; the code fix writes the member of `Fn`.
- Antennas: new package `AxiomSharp.Antennas`; dipoles, small loop and monopole over ground with pattern, directivity, beam
  width and radiation resistance as closed forms and with `digits`.
- Antennas: linear and planar arrays with exact zeros, steering, grating lobes, directivity, binomial and Dolph-Chebyshev
  amplitudes and pattern multiplication.
- Antennas: radio link (Friis) with units, effective area and polarisation factor.
- Antennas: numerical method of moments for thin parallel wires (`NumericalWireModel`).
- Circuits: complex loads on transmission lines (reflection, accepted power, standing wave ratio, input impedance).
- Calculus: derivative rules for `si`, `ci`, `cin`, `li`, `inverseerf`, `digamma`, `polygamma`, `factorial`, `frac`, `round`
  (0, as `floor`), Bessel functions of every order, `beta`, and `Hypergeometric1F1/2F1` in `x`. A derivative in an order or
  parameter throws `NotSupportedException`; evaluating a derivative without a rule (`zeta'`) says so.
- Core: **changed output:** LaTeX, Typst and MathML write the special functions in the usual notation with the argument in
  parentheses (`\Gamma\left(x\right)`, `\psi^{\left(m\right)}\left(x\right)`, `\mathrm{B}`, `J_{n}`, `\operatorname{Si}`,
  `\operatorname{Ei}`, `\operatorname{erf}^{-1}`, `{}_{2}F_{1}\left(a, b; c; x\right)`), `factorial` as `x!` and `log10`,
  `log2` as `\log_{10}`, `\log_{2}`. `ToString` is unchanged.
- AdvancedFunctions: `SineIntegral`, `CosineIntegral` and `EntireCosineIntegral` with `digits`; the expressions `Si`, `Ci` and
  `Cin` can be evaluated.
- Calculus: `BoundaryValueProblems.WaveEquation` with Robin ends of different ratios (`digits`, enclosed eigenvalues); heat and
  wave forcing near resonance is solved by narrowing the eigenvalue enclosures instead of refusing.
- Calculus: `Limits.LimitCases` and `LimitAtInfinityCases` give limits with further letters case by case, each with its conditions.
- Calculus: `ResidueAt` and `LaurentCoefficients` take quotients of entire functions with letters, essential singularities at any
  point, and $e^{az + b/z}$ with Bessel values.
- Calculus: limit cases for $e^{ax}/x^b$ and $\ln(x)^b/x^a$ with letters; every case states that divisors with letters are not 0
  and that the base of $a^x$ is positive.
- Calculus: `SeriesAnalysis.Test` decides terms with several diverging or cancelling parts through one asymptotic expansion in
  powers of $n$ and $\ln n$, and says why when it stays undecided.
- Core: in the exact evaluation of a product or quotient a step function factor which is $0$ switches the term off, so
  $u(t-2)/\sqrt{t-2}$ is $0$ for $t<2$ instead of an exception.
- Core: the elementary functions of `ComplexOf<Rational>` take `digits` (1 to 9000, default 30) with an error bound per part,
  `z.Abs(digits)` and `z.Arg(digits)`; exact values at the special points and for integer powers.
- Documentation: hovering over an abbreviation (ODE, FFT, SVD, also in type names such as `SvdResult`) shows what it stands
  for, with mouse, touch and keyboard.
- Circuits: Verilog and VHDL export of Boolean expressions, gate networks and registers (`ToVerilog`, `ToVhdl`), synthesizable
  or with delays, and self-checking test benches (`ToTestBench`) whose expected values come from the exact simulation.
- SignalProcessing: fixed-point FIR filters and biquad cascades (`ToFixedPoint`) with stated word lengths, rounding and
  overflow, coefficient error, proven output bounds, Verilog and VHDL export and bit-exact test benches.
- Circuits: SPICE netlists of linear circuits (`ToSpice`) and Verilog-A `laplace_nd` models of transfer functions
  (`ToVerilogA`).
- Audio: real-time effects (`AudioEffect<T>`) for `float` and `double`: delay and ping-pong, chorus, flanger, vibrato, phaser,
  tremolo, ring modulator, auto-pan, panner, stereo width, drive with oversampling, bitcrusher, delay network and convolution
  reverb, streaming dynamics and a look-ahead limiter; chains, parallel branches and dry/wet mix with latency and tail.
- Circuits: gate networks with time (`GateNetwork`, `Gate`, `GateDelay`): exact event simulation with inertial or transport
  delay, feedback, periods, timing diagrams as SVG, and static and dynamic hazards with the consensus term that removes them.
  The module now depends on Logic.
- Circuits: static timing analysis (longest and shortest paths, arrival and required times, slack, with letters as maxima and
  minima), the true delay with false paths found by satisfiability search, and setup, hold, skew and smallest clock period of
  registers.
- Circuits: exact threshold and rise times of first order responses, Elmore delay of RC trees with letters beside the exact
  crossing time, and ideal lossless transmission lines with reflection factors, bounce table and staircases at both ends.
- Circuits: new package `AxiomSharp.Circuits`, exact analysis of linear circuits by modified nodal analysis with values as
  numbers or letters: DC operating point with power, s-domain solution, transfer functions, input impedance, natural-mode
  polynomial and stability conditions; resistors, capacitors, inductors, independent and controlled sources, ideal op-amps.
- Circuits: AC analysis with exact phasors, impedances and power (peak or RMS), superposition of frequencies; coupled
  inductors and ideal transformer; initial values and exact time responses with charge and flux conservation and reported
  impulses; state space models; Thevenin and Norton equivalents; two-ports with parameter conversion and connections.
- AlgebraicStructures: `MultivariatePolynomials.SolveRationalFunctions` and `SolveFractionFree` solve linear systems with letters
  by fraction-free elimination, with determinant and conditions; `Cancel`, `Quotient` and `ToQuotient` for quotients of
  polynomials. Control's symbolic Lyapunov and H2 computations use it.
- Combinatorics: finite and infinite products over factors with complex or other irrational zeros ($k^2+1$, $k^3-2$) as
  `exp` of root sums of `lngamma`, evaluable to any precision; `InfiniteProducts.Evaluate` handles a letter of open sign
  ($1 + a/k^2$) and states $a > 0$ in `Requirements`.
- Calculus: series over algebraic poles. Alternating rational series of any pole type are digamma and polygamma sums over the
  roots; real irrational pole pairs $x \pm \theta$ with whole or half-integer $2x$ give $\cot$, $\tan$, $\sin$, $\cos$ forms;
  `SumCases` sums repeated integer and half-integer poles with polylogarithms.
- Calculus: `Residues` with radical poles also splits binomial factors $z^n - b$ ($n$ = 3, 4, 6) in the same number field,
  such as $1/((z - \sqrt[3]2)(z^3 - 2))$; powers written with exponent $1/3$ are read as radicals.
- Elliptic integrals: a pole $1/(a + b\sin x)$ or $1/(a + b\cos x)$ next to $\sqrt{1 - m\sin^2x}$.
- Fourier transforms: decay rates given by letters with a positive domain, and a Gaussian over a quadratic.
- Laplace transforms: $t^a$ with a letter, Laguerre polynomials, $J_0(at)$, $I_0(at)$ and $\operatorname{Si}(at)$ with a letter,
  delayed special pieces, `Laplace.ConvergenceAbscissa`, and inverse pairs for $e^{-a\sqrt s}$, fractional powers, roots of
  quadratics, $e^{a/s}/s$, $\arctan(a/s)$ and logarithms. `sin(t)^2/t` now transforms in closed form.
- Calculus: Fourier series with closed coefficients in n for trigonometric polynomials over `a + b cos x + c sin x` and for
  its logarithm, with `FourierSeriesResult.Conditions` for letters; a non-integrable reciprocal is now refused.
- Audio: `AudioBuffer<T>.Periodogram`, `Welch` and `Spectrogram`, with the sample rate of the buffer, for one channel or the mix.
- SignalProcessing: short-time Fourier transform (`ShortTimeFourier`) with hop, zero padding and the classical or own windows,
  inverse by weighted overlap-add with a checked reconstruction condition, and spectrogram; exact with cyclotomic numbers for
  rational signals up to transform length 128.

### Changed

- Core: clearer XML summaries of `Expression` and `VariableExpression` and short examples on the ten most used members of `Expression`.

### Fixed

- Calculus: `SpecialFunctions.Hypergeometric.F1_1` and `F2_1` keep parameters and argument apart (they were added into one
  argument) and can be evaluated.
- Calculus: the angle of `CartesianToCylindrical` and `CartesianToSpherical` is `atan2(y, x)` with both arguments (it was
  `y/x`, which loses the quadrant); it can be evaluated and differentiated.
- Calculus: transformation rules no longer drop arguments of functions with several arguments.
- Visualization: the JavaScript translation of a function with several arguments no longer keeps only the first one (`atan2`,
  `min`, `max` are translated, the others are refused).
- Core: LaTeX of root sums writes powers of the root as $\alpha^2$ without needless parentheses.
- Audio: `ToMono()` of a mid/side buffer returned half of the mono signal; it now returns the mid channel, the average of left
  and right.

## [0.1.0-alpha.42] - 2026-12-30

### Added

- Core: `CompiledFunction<T>.ToCSharp` and `CompiledRecursion<T>.ToCSharp` write a compiled program as one C# file without
  a reference to AxiomSharp, with the same bits as the library on the same platform.
- NativeAOT probe `tools/aot/probe.sh` and a CI job: publishes an app with Core, SignalProcessing, Streaming and Audio,
  checks its results, compares exported C# code with the interpreter and limits the binary size.
- Calculus: `kronecker` compiles to the built-in operation of Core (same results), so it can be written as C#.
- Core: `CompiledRecursion<T>` compiles recursions in state form or as difference equations (`SampleSequence`) with sample
  and block calls, thread-safe parameter changes and no allocation while running.
- SignalProcessing, Control: `ToRecursion<T>()` turns a `DigitalFilter`, `FilterSections`, `DiscreteTransferFunction` or
  `DiscreteStateSpace` into a compiled recursion with exact coefficients rounded once.
- Streaming: `AsBlockProcessor()` turns a running recursion into a block processor.
- Realtime: new module `AxiomSharp.Realtime` for soft real-time block processing: a driver with one processor per channel
  and deadline statistics, warm-up, a dedicated-thread runner against a device interface with wake-up lateness, and a
  simulated device and clock. No hardware access, no hard real time. New article "Real time".
- Core: single calls of `CompiledFunction<T>` run as IL after 64 calls (same bits apart from the sign and payload of a NaN, several times faster);
  `CompiledFunction<T>.Prepare()` builds it beforehand. `ToFunc1`, `ToFunc2` and `ToFunc3` prepare, so they now build and run
  the function once with zeros.
- Streaming: new module with sample format conversions (integers, float, double) with defined rounding and saturation, and a block processor interface.
- Audio: new module with planar audio buffers (exact sample rate and duration) and signal generators.
- Audio: editing — cut, insert, mix, channel mapping, fades, crossfade, normalising, silence detection.
- Audio: WAV (PCM, float, extensible, RF64) reading and writing, AIFF reading, exact integer samples.
- Audio: sample rate conversion by polyphase FIR filters, exact for rational sequences, and by arbitrary ratios; streaming.
- Audio: real-time biquad cascades with click-free coefficient changes.
- Core: `Compile<double>`, `Compile<float>` and `Compile<Half>` compile expressions to fast floating-point functions without
  allocation per call; `CompiledFunction.Create<T>` compiles several outputs with shared subexpressions.
- Core: `CompiledFunction<T>.InvokeBlock` and `InvokePlanar` evaluate whole blocks in vectorised chunks, also in place.
- Core: `FunctionRegistry.RegisterNumeric<T>` and `EvaluationContext.WithNumericFunction<T>` add floating-point versions of user
  functions; `heaviside`, `step`, `rect` and `kronecker` have them built in (Calculus).
- Core: `NumericCompileOptions.Fast` opts in to fused multiply-add, Horner form and reciprocal division.
- Calculus: `CompileWithGradient<T>` compiles a function together with its symbolic gradient.
- Core: `Compile<decimal>` evaluates arithmetic, integer powers, `abs` and `sign` in `decimal`; constants are rounded once,
  other functions are rejected at compile time, overflow and division by zero throw.
- Core: `RunningRecursion<T>.Ramp` moves parameters linearly over a number of samples while running.
- Streaming: `Dither` adds reproducible, seeded dither in the conversions into integer formats; `DitherKind` moved into
  this assembly (namespace unchanged, forwarded from SignalProcessing).
- Streaming: `BlockPipeline<T>` runs stored samples through a block processor between streams, pipes, channels of
  `PooledBlock` and async sequences.

### Fixed

- Core: converting a `Rational` to `float` or `Half` rounds once, ties to even; rounding through `double` could miss by one unit.
- Core: `ExpressionOptimizer` and the `PowerOfPower` rule of `SimplificationEngine` no longer rewrite $(x^2)^{1/2}$ to $x$ (wrong for $x<0$):
  powers are combined only for an integer outer exponent and a root of odd degree. $e^{\ln x}$, $\ln a+\ln b$ and $0^x$ are
  rewritten only where the form shows that the arguments are positive.

## [0.1.0-alpha.41] - 2026-12-29

### Added

- Optimization: matrix games, Nash equilibria of bimatrix games, dominance elimination and the Shapley value.
- Statistics: principal components of exact data, and logistic regression to `digits` that detects separable data (`Statistics` now depends on `Optimization`).
- Statistics: exact bootstrap distributions with seeded resampling for larger samples, and power and sample size for z, t and proportion tests.
- Statistics: hidden Markov models with exact probabilities (forward, backward, smoothing, Viterbi with ties, one Baum-Welch step).
- Statistics: channel capacity (binary symmetric, erasure, Z and symmetric channels exact, proven bounds for general channels) and arithmetic coding with exact rational intervals.
- Algebraic structures: cyclic codes, BCH and Reed-Solomon codes with decoding of errors and erasures, cyclotomic cosets and parameterised CRCs.
- Algebraic structures: linear block codes over finite fields (dual code, exact minimum distance, weight enumerator, MacWilliams identity, syndrome decoding, Hamming codes) and the Singleton, Hamming and Gilbert-Varshamov bounds.
- Signal processing: comb filter notch and peak frequencies (`CombFilter`) and speaker delay alignment (`SpeakerAlignment`).
- Signal processing: reverberation time after Sabine and Eyring, room modes, critical distance, mode overlap frequency, sound
  pressure from sound power and travel times (`RoomAcoustics`, `RectangularRoom`).
- Signal processing: uniform quantisers, quantisation noise and sine SNR, rectangular and triangular dither, and error-feedback
  noise shaping (`Quantizer`, `NoiseShaper`).
- Signal processing: THD, THD+N, SNR, SINAD and effective number of bits (`Distortion`, `ToneAnalysis`), exact harmonics of
  clipped and polynomially shaped sines, and intermodulation (`Intermodulation`).
  `EffectiveNumberOfBitsAtFullScale` refers the effective bits to the full-scale amplitude; intermodulation from a
  spectrum rejects overlapping bands.
- Signal processing: static compressor, limiter, expander and gate curves with soft knee and make-up gain (`DynamicsCurve`),
  attack and release coefficients and processing of measured samples.
- Signal processing: Linkwitz-Riley (order 2, 4, 8) and odd-order Butterworth crossovers, analog and digital, with an exact
  proof that the sum of the ways is all-pass (`CrossoverNetwork.IsSumAllPass`).
- Signal processing: parametric equaliser (`EqualizerBand`, `Equalizer`): peaking, shelving, low-, high- and band-pass, notch and
  all-pass bands with exact analog prototypes and pre-warped digital biquads, cascades and a proof of the gain at the centre frequency.
  The rounded digital forms keep at least the requested decimals, more for small values, and are stable;
  symbolic frequencies report $f < f_s/2$.

### Fixed

- Signal processing: `FilterSections.ToFilter(digits)` rounded all numerator coefficients to zero at very low edges and could
  lose stability for narrow bands; it now keeps more decimals where they are needed.

## [0.1.0-alpha.40] - 2026-12-28

### Added

- Signal processing: musical intervals in cents and octaves, MIDI note frequencies and the mel and Bark scales.
- Signal processing: loudness after ITU-R BS.1770 and EBU R 128: K-weighting, momentary, short-term and integrated loudness with
  gating, loudness range, true peak, LUFS and LU and the gain to a target.
- Signal processing: base-10 octave and third-octave bands with exact mid and edge frequencies and nominal labels, band levels
  from power spectra and totals.
- Signal processing: frequency weightings A, B, C, D and Z (exact gain, analog transfer function, digital filters, weighted
  spectra and total levels) and the Fast and Slow time weightings.
- Signal processing: mean, mean square, RMS, peak and crest factor of sequences (exact) and of measured samples, the RMS of
  periodic expressions, RMS within a band of a power spectrum and Parseval for the two-sided DFT.
- Signal processing: decibel levels (`Levels`, `Level`) for power and field quantities with references dBu, dBV, dBm, dB SPL and
  dBFS (two explicit conventions), nepers, sums of uncorrelated and coherent sources, the equivalent continuous level and the
  distance law.
- Statistics: negative binomial, discrete uniform, multinomial, triangular, Weibull, Pareto, log-normal, Cauchy, Laplace and logistic distributions.
- Statistics: raw and central moments, skewness, excess kurtosis, moment and probability generating functions with their domain for the distributions.
- Statistics: finite Markov chains with exact n-step probabilities, classes, periods, stationary distributions, absorption, hitting and return times.
- Statistics: continuous-time Markov chains, birth-death chains and the queues M/M/1, M/M/c and M/M/1/K with exact key figures.
- Statistics: coefficient covariance and overall F test of a regression; one-way and two-way ANOVA tables.
- Statistics: distributions on finitely many rational values and order statistics of uniform, exponential and finite samples.
- Statistics: entropy, conditional entropy, mutual information, Kullback-Leibler divergence and Huffman codes.
- Statistics: closed-form maximum likelihood estimators.

### Fixed

- **Behaviour change:** a regression that fits the data exactly has empty `TStatistics` and `PValues` (before: $t=0$, $p=1$, which read as "not significant"); the Dickey-Fuller test throws `ArgumentException` for such a series.
- Signal processing: the one-sided spectrum of an odd-length signal now doubles the highest bin too (it is not the Nyquist bin).

## [0.1.0-alpha.39] - 2026-12-28

### Added

- Geometry: exact convex hulls in the plane (`ConvexHull.Of`) and in space (`ConvexHull.OfSpace`).
- Geometry: `PolygonGeometry` with signed area, centroid, second moments, simplicity test, point location, Pick lattice counts and ear-clipping triangulation.
- Geometry: `PolygonBoolean` union, intersection and difference of simple polygons, results with holes.
- Geometry: `PlaneCircle` and `CircleGeometry` (inversion, power, radical axis and centre, circle of Apollonius).
- Geometry: exact Delaunay triangulation and Voronoi diagram (`Delaunay`).
- Geometry: `Proximity` with smallest enclosing circle, diameter, width, closest pair, Minkowski sum of convex polygons and Hausdorff distance.
- Geometry: `BezierCurve` (with implicit equation and line intersection) and `BSplineCurve` with rational knots.
- GraphTheory: `GomoryHuTree` with minimum cut queries for all pairs.
- GraphTheory: `Dominators` (dominator tree and dominance frontiers).
- GraphTheory: `TransitiveReduction` for acyclic and general directed graphs.
- GraphTheory: `TreeDecomposition` and `Treewidth`, exact up to 20 vertices, proven bounds beyond.
- GraphTheory: `Chordality` with certificates; cliques, colouring, independent set and clique tree of chordal graphs.
- GraphTheory: `Girth`, `MinimumCycleBasis` and `EarDecomposition`.
- GraphTheory: `StableMatching` (incomplete lists, capacities) and `BlockingPairs`.
- GraphTheory: degree sequences (`IsGraphicalDegreeSequence`, `HavelHakimi`), `PruferCode`, `TreeFromPruferCode`, `LineGraph`.
- GraphTheory: exact `SteinerTree`, `MinimumDominatingSet` and `MinimumFeedbackVertexSet` with size limits.
- GraphTheory: `Planarity` returns a combinatorial embedding or a Kuratowski subgraph.
- `ModularArithmetic.ModularRoots`: all k-th roots modulo any integer; no root for one prime power gives `[]` even above the solution limit.
- `SumsOfSquares`: $r_2$, $r_4$, $r_8$ and representations as two, three or four squares.
- `BinaryQuadraticForm`: reduction, equivalence, composition, class groups and representation of integers.
- `LatticeReduction`: exact LLL with transformation matrix and integer relation candidates (`null` is no proof).
- `DirichletGroup` / `DirichletCharacter`: exact values, conductor, primitivity and Gauss sums.
- `PAdicNumber` and `TernaryForms`: $p$-adic arithmetic and roots (close roots are separated by refinement, with a work limit), Hilbert symbol, $ax^2+by^2=cz^2$.
- `Representations`: Farey, Stern–Brocot, Egyptian fractions (values up to 4), Zeckendorf, Frobenius number.
- `AngularMomentum`: Clebsch–Gordan, $3j$, $6j$, coupling and spin matrices, exact.
- `StabilizerState`, `PauliString`, `StabilizerCode`: Clifford simulation and error correction; `MeasureSyndrome` projects and samples undetermined outcomes.
- `Entanglement`: partial transpose, PPT test and two-qubit concurrence (positive semidefinite input required).

## [0.1.0-alpha.38] - 2026-12-28

### Added

- `RestrictedPartitions`: counts and generating functions of partitions and compositions with restricted parts, and the
  quasi-polynomial for parts from a finite set.
- `InfiniteProducts.Evaluate` handles telescoping trigonometric, hyperbolic and dyadic families such as cos(x/2^k) and
  1 + x^(2^k), with `InfiniteProduct.Requirements` for the convergence condition.
- Statistics: `ExactTests.Kendall`, the exact test of Kendall's rank correlation, ties included.
- Statistics: exact one- and two-sample Kolmogorov-Smirnov distribution and tests (`ExactTests.KolmogorovSmirnovTail`, `ExactTests.KolmogorovSmirnov`).
- Statistics: `ExactTests.Permutation` (difference of means), `ExactTests.Binomial` and `ExactTests.McNemar` with exact rational p-values.
- Statistics: `ExactTests.KruskalWallis` and `ExactTests.Friedman` with exact rational p-values, ties included.
- Control: `Routh.StabilityRegion` for two parameters (real, infinite and complex root boundaries, exact point test).
- Control: `ParametricTransferFunction.H2NormSquared()` (ISE with letters) and `MinimizeH2Norm()` for one parameter, including
  parameter values at which the degree of the denominator drops.
- Control: `Lyapunov.ContinuousSymbolic`/`DiscreteSymbolic` and `H2NormSquaredSymbolic()` for state-space models with
  letters (up to 4 states), with uniqueness and stability conditions; eliminations that grow beyond 1000 terms in one entry
  are rejected with `NotSupportedException`.
- Control: exact steady-state Kalman filters `KalmanFilter.Continuous`, `KalmanFilter.Discrete` (one output) and
  `KalmanFilter.ContinuousRational`.
- Control: `Lqr.Discrete(system, Q, r)`, the exact discrete regulator for one input and up to 4 states.

### Fixed

- Core: `Condition.Simplify` no longer calls a product nonzero when one factor can be 0 and the range of the other factor is an
  open interval. For real $x$, $\pi x^2 \ne 0$ and $\pi x^2 \gt 0$ were simplified to true although $x = 0$ gives 0.
- Control: `Lqr.Continuous` and `Lqr.ContinuousRational` throw `InvalidOperationException` when the Hamiltonian has the root 0
  (before: `NotSupportedException` and `null`).

## [0.1.0-alpha.37] - 2026-12-28

### Added

- Calculus: `BoundaryValueProblems.HeatEquation` with time-dependent data for Robin ends of different ratios (overload with
  `digits`): eigenvalues enclosed with error bounds, truncated series without error bounds.
- Calculus: `SeriesAnalysis.SumCases` accepts simple shifts with a denominator up to 12 (logarithms and arctangents in
  $x^{1/q}$ with the condition $0 \lt x \lt 1$).
- Calculus: `BoundaryValueProblems.SturmLiouvilleCauchyEuler` with `digits` for one Dirichlet and one Neumann end and
  $\alpha \ne 1$: the eigenvalue equation and eigenvalues enclosed with error bounds.
- Calculus: `ResidueCalculus.CauchyPrincipalValue` over the real line and over finite intervals for rational functions, also
  times $\cos ax$ and $\sin ax$, with simple real poles.
- Calculus: `ResidueCalculus.Residues` for poles given by radicals such as $1/(z - \sqrt[3]2)$, factors with different square
  roots that share a pole, and complex exponents $e^{(a + ib)z}$ such as $e^{iz}/(z^3 - 2)$.
- LinearAlgebra: `Decompositions.Polar` handles 2x2 matrices of polynomials in real letters;
  `PolarDecomposition.Conditions` lists the determinant.
- LinearAlgebra: structured symbolic eigenvalues and eigenvectors for skew-circulant matrices, symmetric arrowhead matrices
  with equal diagonal entries and symmetric block circulant matrices with 2x2 blocks.
- Optimization: `ConstrainedOptimization.CriticalSet` handles irrational algebraic critical values and inequality constraints
  (active sets with exact multiplier signs). `CriticalComponent.Inequalities` lists restrictions of a set.
- Numerical analysis: `MinimaxRationalResult.ProveLowerBound`, a proved lower bound of the best rational approximation error
  (de la Vallée Poussin with the defect of the degrees).

### Changed

- Optimization (breaking): `CriticalComponent.Value` is an `Expression` (was `Rational`), because critical values can be irrational.
- Optimization: `KktPoints` returns `null` for a variable whose declared domain is smaller than the real line. It ignored the
  range, so an empty list was no proof; state the range as an inequality.

### Fixed

- Linear algebra: a polynomial entry is zero only if its coefficients are. Before, a polynomial that vanishes at the seven sample
  points of the zero test counted as zero. Circulant and tridiagonal Toeplitz matrices are recognised only where the equality of
  the entries is proved, so constants that differ by less than the tolerance no longer count as equal.
- Calculus: `BoundaryValueProblems.SturmLiouville` with Robin ends no longer loops for an eigenvalue too close to zero for the
  working precision; it throws and asks for more digits.

## [0.1.0-alpha.36] - 2026-12-28

### Added

- Calculus: `BoundaryValueProblems.WaveEquation` with time-dependent sources and end values for Robin ends of equal ratio,
  including the mode $e^{hx}$ that grows and decays with $\cosh$ and $\sinh$.
- Calculus: `SeriesAnalysis.SumCases` for $\sum x^nP(n)/Q(n)$ with a parametric ratio, in logarithms with the conditions of
  convergence; `Sum` also answers irrational ratios such as $\sqrt2 - 1$.
- Calculus: Fourier transforms of $\operatorname{sech}$, $\tanh$, $1/|t|$, $\ln|t|$, $\operatorname{sech}^2$, $1/\sinh$, $\operatorname{sgn}(t)/t$ and $\ln t^2$ with linear
  arguments.
- Calculus: exact residue and Laurent coefficients at the essential singularity $0$ of $e^{c/z^k}$, $\sin(c/z^k)$ and
  $\cos(c/z^k)$ times Laurent polynomials.
- Statistics: `ExactTests` with Fisher's exact test for $r \times c$ tables and exact Mann-Whitney and Wilcoxon signed-rank
  tests with ties; `ConfidenceIntervals.ProportionClopperPearson`.
- Topology: `IsCombinatorialManifold` answers in dimension 4 and higher where the vertex links can be proved to be PL
  spheres or balls by bistellar moves, or disproved by their pseudomanifold property or homology; it throws otherwise.
- Combinatorics: `FiniteSums.ClosedForm` also splits expanded denominators of degree 3 to 6 whose further roots are affine
  in the parameters, such as `(k + a)(k + a + 1)(k + a + 2)` multiplied out.
- Graph theory: `GraphAlgorithms.TuttePolynomial` of graphs and multigraphs (at most 200 edges), with the counts of
  spanning trees, forests, spanning subgraphs and orientations and the chromatic and flow polynomials derived from it.
- Topology: `SimplicialComplex.Nerve` of a family of finite sets and `CechNerve` of a cover by subcomplexes, which proves that
  every intersection is acyclic, so that the cohomology and cup products of the nerve are those of the space.
- Combinatorics: `FiniteSums.ClosedForm` sums sines and cosines with polynomial weights and different frequencies, also their
  products; `ClosedSum.AngleCases` gives the values where a symbolic frequency is a multiple of 2π.
  Odd multiples of π give powers of −1.
- Calculus: `ResidueCalculus.PeriodicIntegral` and `PeriodicIntegralCases` for rational functions of $\cos x$, $\sin x$ over a period;
  `ImproperIntegrals.Evaluate` gives exact values for rational functions times $\cos ax$ or $\sin ax$ over the real line.
- Calculus: the Fourier transform handles odd powers of $\lvert t\rvert$, $\operatorname{sgn}(t)e^{-a\lvert t\rvert}$, rational functions with
  $\deg P \ge \deg Q$, and sines and cosines over polynomials such as $\sin t/t$ and $\cos 2t/(1+t^2)$.
- Calculus: `BoundaryValueProblems.SturmLiouvilleBasis` and `SturmLiouvilleCauchyEuler` give orthonormal eigenfunctions with exact
  eigenvalues, expansion coefficients and partial sums of a given function.
- Calculus: `BoundaryValueProblems.HeatEquation` takes time-dependent sources and end values for Robin ends with the same ratio
  $\alpha_0/\beta_0 = \alpha_1/\beta_1$ (end values as a tuple).
- Calculus: `ResidueCalculus.Residues` writes the poles and residues of binomial factors $z^n - c$ (degree at most 24) with radicals and
  cosines instead of `RootOf`, and takes a factor $e^{\lambda z}$ there.
- Linear algebra: `PseudoInverse` and `LeastSquares` also take matrices with letters of full row or column rank.
- Signal processing: `Dft.Exact` and its inverse take up to 128 points instead of 24.
- Optimization: `ConstrainedOptimization.CriticalSet` gives the critical points of polynomial problems with equality
  constraints also where they form curves or surfaces, with the exact objective value on each set.
- Numerical analysis: `MinimaxResult.ProveLowerBound` proves the de la Vallee Poussin lower bound, so that with `ProveError`
  the best polynomial error of an `Expression` function is enclosed.
- Linear algebra: `Decompositions.OrthogonalQR` (exact full QR, also rank-deficient) and `Decompositions.Polar` (exact $A = UH$)
  for rational matrices.
- Linear algebra: eigenvalues and eigenvectors of symbolic circulant, tridiagonal Toeplitz, rank-one update and Kronecker sum or
  product matrices of size 4 and larger.

### Fixed

- Core: `ToString` of a power writes a negative or fractional base in parentheses, `(-1)^n` and `(1/2)^n`; before, the text
  `-1^n` or `1/2^n` read as a different value.

## [0.1.0-alpha.35] - 2026-12-27

### Added

- Control: `DiscreteStateSpace.LiftedNetwork`, the exact lifted model of any series, parallel and feedback network of blocks with rational
  sample times and offsets.
- Control: `ParametricTransferFunction`, transfer functions with symbolic coefficients: connections, closed loop, DC gain, stability
  conditions, and the numeric `TransferFunction` at parameter values.
- Control: exact symbolic zero-order hold with a continuous input delay of any rational size
  (`StateSpace.ZeroOrderHoldSymbolic(sampleTime, delay)`, `DelayedTransferFunction.ZeroOrderHoldSymbolic(sampleTime)`).
- Control: model reduction for several inputs and outputs (`TransferMatrix.ReduceOrder`/`MatchMoments`, `StateSpace.MatchMoments`, also
  discrete), and `AdditiveDecomposition()` into a stable part and the rest. `ReduceOrder`, `MatchMoments` (with a pole at the expansion
  point) and `BalancedTruncation` now reduce the stable part of a model with integrators or unstable poles and keep the rest, instead of
  throwing. `DiscreteStateSpace.KalmanDecomposition()`.
- Calculus: `SeriesAnalysis.Sum` handles shift denominators up to 60 (was 12), even ones for negative ratios, and alternating sums over conjugate
  poles; `SeriesAnalysis.Test` decides sums of terms part by part.
- Calculus: `SeriesAnalysis.Sum` gives elementary values for mirrored conjugate pole pairs with any rational real part, such as
  $\sum_n \bigl(\frac{1}{(n+1/4)^2+1} + \frac{1}{(n+3/4)^2+1}\bigr)$.
- Combinatorics: `FiniteSums.Telescope` finds recurrences for sums such as $\sum_k (-1)^k \binom nk \binom{2k}n$ (all matchings of the
  factorials are tried for natural bounds) and sums over the range of the denominators, such as the Fibonacci sum $\sum_k \binom{n-k}k$.
- Combinatorics: `FiniteProducts.ClosedForm` handles irreducible cubics with three real zeros and biquadratic quartics with four.
- Core: `Expression.Binomial(n, k)`, the binomial coefficient as a polynomial or a factorial quotient, and a built-in `factorial` for
  integers from 0 to 100000.
- Combinatorics: `FiniteSums.ClosedForm` accepts parametric denominators written expanded, such as `k/(k^2+2ak+a^2)`.
- Combinatorics: `FiniteSums.Telescope` accepts `x^(a k)` with a letter `a` (`SumRecurrence.Substitutions`, `Coefficient`).
- Optimization: `ConstrainedOptimization.KktPoints`, the complete list of KKT points of a polynomial problem with multipliers and a
  second-order verdict per point, or `null` if completeness cannot be proved.
- LinearAlgebra: `Matrix<Rational>.SVD()`, the exact singular value decomposition (`null` without exact singular values).
- LinearAlgebra: symbolic quartic factors that are palindromic after a shift are solved by square roots instead of Ferrari's formula.
- NumericalAnalysis: `ProveError` also proves errors far below $10^{-15}|f|$ sharply (rational enclosures at the midpoints, higher Taylor order).
- Core: the polylogarithm of rational order for real arguments, `RationalMath.PolyLog(s, x, digits)` and
  `Expression.PolyLog(s, x)` with a proven error bound.
- Core: `Real.PolyLog(s, x)`, the polylogarithm for the constructive reals; `Real.FromExpression` accepts `polylog{s}`.
- Control: exact continuous LQR for single-input models with up to 8 states (`Lqr.Continuous(system, q, r)`), rational solutions for several inputs
  (`Lqr.ContinuousRational`); `Lqr.Discrete(..., digits)` now checks the Riccati residual and the stability of the closed loop;
  `StateSpace.ZeroOrderHoldSymbolic` takes up to 16 states (was 8).
- SignalProcessing: exact coefficients in radicals for Chebyshev II filters (`ChebyshevII.Sections`, `BandSections`, orders 1 to 8) and elliptic
  filters (`EllipticFilter.Sections`, `BandSections`, orders 1, 2 and 4).
- Calculus: `Residues` also finds poles that are square roots outside the field of the coefficients, such as those of `1/((z - √2)(z² - 3))` and `1/(z² - √2)`.
- Calculus: forward Laplace transform of higher powers of sine and cosine and of periodic waves written with `floor`, `abs`, `sign`, `asin(sin)`, `acos(cos)` and `atan(tan)`.
- Calculus: `LaurentCases` reports the radius of convergence of each case (`PoleDistances`, `OuterRadius`).
- Calculus: `Frobenius`, `FrobeniusRadical` and `FrobeniusSecondSolution` accept coefficients analytic at 0 with a
  rational Taylor series (exp, sin, cos, ln(1+x), roots, quotients).
- Calculus: `PoissonRectangle` and `PoissonDisk` solve the Poisson equation (stationary source) exactly with the boundary
  data of the Laplace solvers.
- Calculus: heat and wave equation on an interval with a time-dependent source q(x,t) and time-dependent Dirichlet or
  Neumann boundary values (lifting function and Duhamel's principle per mode, resonant modes included).

## [0.1.0-alpha.34] - 2026-12-27

### Added

- AdvancedFunctions: `RationalSpecialFunctions.Zeta`, `Beta`, `Erfi`, `EllipticK`, `EllipticE`, `EllipticF` and
  `EllipticPi` for complex arguments in arbitrary precision.
- Combinatorics: `FiniteSums.ClosedForm` solves definite sums whose recurrence has order two to four, when its
  hypergeometric solutions over $\mathbb{Q}$ (Petkovšek's algorithm) match the sum, such as
  $\sum_k\binom n{2k}4^k = (3^n+(-1)^n)/2$. Sums that returned `null` before can now have a closed form, and a `null`
  result can take longer to compute.
- AdvancedFunctions: `Gamma`, `LnGamma`, `Digamma`, `Polygamma`, `Erf`, `Erfc`, `Ei`, `E1`, `UpperIncompleteGamma`,
  `LowerIncompleteGamma` and `Polylogarithm` (integer order) for complex arguments in arbitrary precision.
- AdvancedFunctions: `ConfluentHypergeometric1F1`, `TricomiU` and `GaussHypergeometric2F1` for complex parameters and
  argument in arbitrary precision, including the logarithmic cases, the values on the cut and the neighbourhood of
  $e^{\pm i\pi/3}$.
- AdvancedFunctions: `RationalSpecialFunctions.BesselJ/Y/I/K(nu, z, digits)` for complex order and argument in arbitrary
  precision. Series orders very close to a negative integer no longer lose their accuracy.
- Core: `EquationSolver` solves the Lambert W forms also with letters, such as $x e^x = a$ or $e^x = ax + b$, and returns for each solution
  the conditions on the letters (`RequirementsOf`).
- Calculus: $\int A/\sqrt{P}\,dx$ reduces to $F$ also for a quartic with two rational roots and a complex pair, and for two complex pairs (factors over $\mathbb{Q}$,
  or $ax^4 + bx^2 + c$), such as $1/\sqrt{x^4 + 1}$; with two pairs the antiderivative is continuous on the whole line, and definite integrals may run from
  $-\infty$ to $\infty$.
- Calculus: for a quartic $P$ with four rational roots, $\int (A + Bx)/\sqrt{P}\,dx$ with $B \ne 0$ and $\int (A + Bx)/((x - p)\sqrt{P})\,dx$ with a rational $p$
  that is not a root reduce to $F$ and $\Pi$; definite integrals that diverge (to infinity with $B \ne 0$, or through the pole) are reported as divergent.
- Calculus: $\int R(x)\,P^{h/2}\,dx$ for a squarefree cubic or quartic $P$, odd $h$ and a rational $R$ with rational poles (also repeated ones and poles at
  roots of $P$) reduces to $F$, $E$, $\Pi$ and elementary terms, for cubics with one or three rational roots and quartics with two or four rational roots or two
  complex pairs. Divergence at a pole or at infinity is decided before anything is evaluated.
- Core: the polylogarithm of integer order, `Fn.PolyLog` / `RationalMath.PolyLog`: any number of digits for real $x \le 1$, derivative, typography and
  the classical special values. `IntegralRules.SpecialFunctions.Polylogarithm` with an integer order and `Dilogarithm` now build it.
- Calculus: `SeriesAnalysis.Sum` sums $\sum x^n P(n)/Q(n)$ with repeated rational poles through polylogarithms, and alternating series through
  zeta, powers of $\pi$ and polygamma values.
- Calculus: `SeriesAnalysis.Sum` sums $x^n P(n)/Q(n)$ for rational $-1 \le x \lt 1$ and simple rational poles with logarithms and arctangents, such as
  $\sum (1/2)^n/(n(n+1)) = 1 - \ln 2$ and $\sum (-1)^n/(3n+1)$.
- Calculus: series of rational functions with complex-conjugate poles return hyperbolic closed forms also for repeated quadratic factors and for poles
  whose real digamma parts cancel, such as $\sum 1/(n^4 + 4) = (\pi\coth\pi - 1)/8$ and $\sum 1/(n^2 + 1)^2$.
- Control: `DiscreteStateSpace.LiftedFeedback` closes loops at any rational rate ratio, also with the fast block in the feedback path, and takes
  offsets between the two samplers; the result is lifted to the common period. A ratio that is not an integer no longer throws.
- Control: `PlacePoles` and `PlaceObserver` take `PlacementGain.SmallNorm`, which searches the free parameters of a gain with several inputs for a
  small Frobenius norm and returns an exact rational gain with verified closed-loop poles.
- Control: `ZeroOrderHoldSymbolic` also handles factors of det(sI-A) of degree 3 and higher, as exact sums over their roots (it threw
  `NotSupportedException` before).
- SignalProcessing: `AdaptiveFilter.BlockLms` (block LMS, overlap-save): exact over the rationals, with `digits` and a proven error
  bound for longer signals, and in `double` with FFTs.

### Changed

- AlgebraicStructures: `MatrixSeries` computes with integers over common denominators (fraction-free elimination instead
  of the extended Euclidean algorithm over $\mathbb{Q}$, fixed-point series). A $9 \times 9$ logarithm and third root are
  about ten times faster. The number of guaranteed digits is unchanged; error bounds and digits beyond them differ slightly.

### Fixed

- AdvancedFunctions: `RationalSpecialFunctions.EllipticF`, `EllipticE` and `EllipticPi` of real arguments returned only
  about a third to a half of the requested decimals (two terms of the series in Carlson's $R_F$ were exchanged). Results
  beyond those decimals change.
- AdvancedFunctions: `BesselY`, `BesselK` and `HankelH1/H2` of complex arguments no longer return a wrong value (such as
  $0$) for an order so close to an integer that more than about $170$ digits cancel, such as $\nu = 10^{-200}$; they
  compute up to $800$ cancelling digits and throw `NotSupportedException` beyond that. Orders below about $10^{-308}$
  in modulus no longer fail with `ArgumentOutOfRangeException`.
- Core: `DomainAwareEvaluator` checks the argument of `arcsin` and `arccos`, not only of `asin` and `acos`.
- Docs: the architecture page (module diagram, number types, expression nodes, solving) and other pages with outdated statements now match the code.
- Docs: README, package README and feature index describe the current state: installation from nuget.org with `--prerelease`, playground, roadmap,
  module highlights and 15 features that were missing from the index.
- Calculus: `SeriesAnalysis.Sum` and `Test` no longer run for minutes and exhaust memory on terms such as $n^2 (1/2)^n/(n+1)$.
- Core: `RationalMath.Sinh` and `Cosh` failed with a division by zero, or lost accuracy, for large negative arguments.
- Calculus: limits and convergence tests with geometric summands such as $k^2 2^{-k} + 1/k - 3^{-k}$ no longer run out of memory: powers with a variable exponent are sampled with a bounded mantissa and a separate exponent.

## [0.1.0-alpha.33] - 2026-12-27

### Added

- Calculus: $\int (A + Bx)/\sqrt{P}\,dx$ for a cubic $P$ with three rational roots, and $\int A/\sqrt{P}\,dx$ for a quartic with four rational roots or a cubic with
  one rational root and a complex pair, reduce to the Legendre integrals $F$ and $E$; definite integrals may end at a root or at infinity, such as
  $\int_1^\infty dx/\sqrt{x^3 - x} = \Gamma(1/4)^2/(2\sqrt{2\pi})$.
- Core: `EquationSolver` solves equations with several rational powers of one polynomial, such as $x^{2/3} - x^{1/3} = 1$, also with letters, such as
  $a/(x + \sqrt x) = 1$, and returns the conditions on the letters.
- NumericalAnalysis: `ProveError` of a `MinimaxPolynomial` or `MinimaxRational` result for an `Expression` returns a proved upper bound of the error on the whole
  interval, or `null` if none can be proved.
- Core: the real branches of the Lambert W function, `Fn.LambertW` (`lambertw`) and `Fn.LambertWm1` (`lambertwm`), with any number of digits
  (`RationalMath.LambertW`, `RationalMath.LambertWm1`, `Real.LambertW`, `Real.LambertWm1`), derivatives, antiderivative and simplification rules.
- Core: `EquationSolver` solves $(ax + b)e^{kx} = c$, $x \ln x = c$, $a^x = bx + d$ and $x^x = c$ ($x > 0$) exactly with the Lambert W function.

### Changed

- AlgebraicStructures: `MatrixSeries.Pow(a, p/q)` returns an exact result when the principal power is a rational matrix, for example the cube root of the
  cube of a rational matrix, and takes $p/2$ through the exact square root. The root is accepted only after exact checks that it is the principal one.
- Core: equations such as $e^x + x = 2$, which were only solved numerically, now return an exact solution with `lambertw`.

### Fixed

- Core: a solution whose condition on a letter no real value satisfies is discarded instead of being returned.
- Core: `EquationSolver` no longer reports "no real solution" for equations in $x^x$ such as $x^x = 4$.

## [0.1.0-alpha.32] - 2026-12-27

### Added

- GraphTheory: `GraphAlgorithms.RouteInspection(streets, oneWay)` finds a shortest closed walk over all two-way and one-way streets of a mixed graph,
  exactly, by branch and bound over minimum-cost flows.
- AlgebraicStructures: `MatrixSeries.Sin`, `Cos`, `Sinh`, `Cosh`, `Sqrt` and `Pow` compute functions of a rational matrix to a chosen number of digits with a
  proven error bound, exactly for nilpotent or unipotent arguments, rational square roots and integer powers. `MatrixSeries.Log` now also checks that every
  square root it takes belongs to the principal branch.
- NumericalAnalysis: `Interpolation.MinimaxRational` finds a rational function with the smallest maximal error for given points or on an interval, with
  exact linear programs, a proved lower bound and a check for poles.
- Optimization: `QuadraticProgramming.MinimizeGlobally` finds and proves the global minimum of a quadratic program that is not convex, for small problems with a
  bounded feasible set.
- Control: balanced realisation and balanced truncation. `Balance(digits)` and `BalancedTruncation(order, digits)` of `StateSpace` and `DiscreteStateSpace` reduce a
  stable model, also with several inputs and outputs, and return the Hankel singular values and an upper bound on the $H_\infty$ error.
- Core: `EquationSolver` solves fractions whose numerator needs another method, such as $1/(\ln x + \ln(x + 1)) = 1$.

### Changed

- Optimization: the exact simplex method updates the reduced costs instead of computing them again in every step; the results are the same.
- NumericalAnalysis: `QuasiMonteCarloIntegration` has no limit of 20 dimensions any more and is more accurate in many dimensions, because the digits of the Halton
  points are permuted at random. The same seed therefore gives other numbers than before.

### Fixed

- Core: `EquationSolver` returned a fraction close to the root, marked as exact, when a root or power of an expression had an irrational value, for example for
  $1/(\sqrt{x + 1} - 1) = \sqrt{x + 1}$. The result is now the exact surd.

## [0.1.0-alpha.31] - 2026-12-27

### Added

- Control: model reduction for `TransferFunction` and `DiscreteTransferFunction`. `ReduceOrder(order)` (Routh approximation) keeps stability and the DC
  gain, `MatchMoments(order)` (Padé approximation) keeps twice as many moments, and `Moments(count)` returns them; all exact.
- Control: `SmithMcMillanForm` has the unimodular matrices of the transformation (`Left`, `Right`) and counts the poles and zeros at infinity
  (`OrdersAtInfinity`, `PolesAtInfinity`, `ZerosAtInfinity`).
- NumericalAnalysis: `Interpolation.MinimaxPolynomial` finds the polynomial with the smallest maximal error, exactly for given points and with the Remez
  algorithm for a function on an interval.
- Optimization: `QuadraticProgramming.Minimize` solves convex quadratic programs with linear inequalities and equations exactly, with multipliers, and
  tells infeasible from unbounded problems.
- GraphTheory: `TravellingSalesman` has no limit of 18 vertices any more. Larger graphs are solved exactly by branch and bound (60 points in the plane take
  seconds), and a `CancellationToken` can stop the search.

### Fixed

- Core: a function of a module replaces the built-in function of the same name as soon as the modules are loaded; functions that you registered yourself stay (already in 0.1.0-alpha.31).

## [0.1.0-alpha.30] - 2026-12-26

### Added

- Control: `StateSpace` and `DiscreteStateSpace` have `+`, `-` and `*` for parallel and series connections, and `StateSpace` has `Feedback`. Modes that
  cancel in the transfer function stay in the model.
- Control: `Lyapunov.Continuous` and `Lyapunov.Discrete` solve Lyapunov equations exactly; built on them are `ControllabilityGramian`,
  `ObservabilityGramian`, `H2NormSquared`, `H2Norm(digits)` and `HankelSingularValues(digits)` for continuous and discrete models.
- Control: `TransferFunction.PeakGain(digits)` and `HInfinityNorm(digits)` return the largest gain over all frequencies, with a Sturm sequence as proof.
  They also exist for `TransferMatrix` and `StateSpace` (largest singular value) and for the discrete models.
- Graph theory: `MinimumCostFlow`, `TravellingSalesman` (up to 18 vertices), `RouteInspection` (shortest closed walk over all edges, undirected or directed) and
  `GlobalMinimumCut`, all with exact weights.
- Graph theory: `SpanningTreeCount`, `SpanningTreeWeightSum`, `ArborescenceCount`, `ChromaticPolynomial`, `MaximalCliques`, `MaximumClique`,
  `MaximumIndependentSet`, `MinimumVertexCover`, `FindIsomorphism`, `AreIsomorphic` and `AutomorphismCount`.
- Graph theory: `BetweennessCentrality`, `ClosenessCentrality` and `PageRank` as exact fractions; `Graph.GetEdge(u, v)` looks up one edge.

### Fixed

- Core: expressions with `gamma`, `erf`, `zeta`, `heaviside` and the other special functions evaluate as soon as the module is referenced. Before, the
  evaluation threw `NotSupportedException` until some type of `AxiomSharp.AdvancedFunctions` or `AxiomSharp.Calculus` had been used. A function
  registered by the user under such a name is no longer replaced when the module is loaded for this.

## [0.1.0-alpha.29] - 2026-12-26

### Added

- Combinatorics: `FiniteProducts.ClosedForm` telescopes irreducible factors of any degree ($\prod_{k=1}^{n}\frac{k^2+k+1}{k^2-k+1} = n^2+n+1$,
  $\prod_{k=2}^{n}\frac{k^3-1}{k^3+1}$), also with letters ($\frac{k^2+x}{(k+1)^2+x}$), and factors expanded products such as $k^2-x^2$. It
  returned `null` before.
- Control: `DelayedTransferFunction` has time responses (`StepResponse`, `ImpulseResponse`, `Response`), the exact response of the unity feedback loop on
  a finite range (`ClosedLoopStepResponse`, `ClosedLoopResponse`), `GainMargin(digits)` over all phase crossovers and
  `ZeroOrderHold(sampleTime, digits)` for any delay, also one that is not a multiple of the sample time.
- Control: `StateSpace.KalmanDecomposition` and `MinimalRealization` split and reduce a model exactly, `TransferMatrix.ToStateSpace` returns a minimal
  realization; `MinimalRealization` and `ToStateSpace` also exist for discrete models. `ToTransferMatrix` accepts 32 states (8 before).

### Changed

- Combinatorics: irrational zeros and poles that differ by an integer, as in $\frac{k^2-2}{(k+1)^2-2}$, cancel to a rational function
  instead of leaving gamma values.

## [0.1.0-alpha.28] - 2026-12-26

### Added

- Combinatorics: `InfiniteProducts.Evaluate` takes letters in the coefficients ($\prod_{k\ge1}(1 - x^2/k^2) = \sin(\pi x)/(\pi x)$, also $\cos$,
  $\sinh$, $\cosh$ and quotients of gamma values). It returned `null` before. The package now depends on AxiomSharp.AlgebraicStructures.

## [0.1.0-alpha.27] - 2026-12-26

### Fixed

- Calculus: `ResidueCases` (and `Residues` with letters) read the variable `i` as a real letter, which gave wrong residues for functions
  such as $\frac{1}{(z - ia)(z^2 + a^2)}$ and cases such as $ia > 0$. `i` is now the imaginary unit, with a complete list of cases for
  poles that meet, also with a factor $e^{ibz}$. Denominators such as $z^2 - ia$ are refused.
- Calculus: `LaurentCases` refuses functions of `i` such as $\sqrt{ia}$ in the coefficients instead of reading them as real numbers.

## [0.1.0-alpha.26] - 2026-12-26

### Added

- Core: the equation solver solves equations with two different radicals of rational polynomials, also of one function
  of the variable ($\sqrt{x + 5} - \sqrt x = 1$, $\sqrt x + \sqrt[3]{x + 4} = 4$, $\sqrt[3]{x + 7} - \sqrt[3]x = 1$):
  both roots are eliminated, and every candidate is proved or refuted exactly. Indices $n m \le 12$, degree at most 24.
  Candidates of degree four and more are settled too ($\sqrt{x^2 + 1} - \sqrt x = 2$).
- Core: `ToReal()` accepts real `RootOf` values; equality and signs are proven with a separation bound, as for radicals.
  It threw `NotSupportedException` before.
- Calculus: `ComplexAnalysis.LaurentCases` expands rational functions with letters, square roots and `i` in the coefficients or in
  the centre, with one case per pole order ($\frac{1}{z(z - a)}$ at 0: $a \ne 0$ and $a = 0$; $\frac{1}{z^2 + a^2}$ at $ia$).

## [0.1.0-alpha.25] - 2026-12-26

### Added

- Calculus: the forward Laplace transform knows $\operatorname{erfc}$, $\operatorname{Si}(at)$, $\operatorname{Ci}(at)$,
  $\operatorname{Ei}(-at)$, $\lvert\sin at\rvert$, $\lvert\cos at\rvert$, $\operatorname{sign}(\sin at)$ and $\lfloor at\rfloor$.
- Calculus: `Residues`, `Residue`, `Laurent`, `LaurentAt` and the radius of convergence take rational functions with
  coefficients in one field $\mathbb{Q}(\sqrt d, i)$ (square roots of rationals, `i` as the imaginary unit), and
  `Residues` takes letters when the poles are the same for all general values.
- Control: `TransferFunction.ZeroOrderHold(sampleTime, digits)` samples a transfer function with every coefficient correct to
  `digits` decimal places.
- Control: discrete state-space models with several inputs and outputs (also lifted ones) are simulated exactly (`Simulate`
  with input vectors, `StepResponse` and `ImpulseResponse` per input), have a `DiscreteTransferMatrix`
  (`ToTransferMatrix`) and close static or dynamic feedback loops (`Feedback`), solving the algebraic loop.
- Control: `DiscreteStateSpace.LiftedFeedback` assembles the loop of a fast block with a slow controller or held gain at an
  integer rate ratio.
- Core: the equation solver solves two sines or cosines of equal amplitude in different linear arguments
  ($\sin 2(x + 1) + \sin x = 0$, $\cos(x + 1) + \cos 3x = 0$, $\sin x = \sin \sqrt2 x$) through equal sines or cosines.
- Core: `SolutionResult.RequirementsOf(solution)` (also on `ProblemSolution`, map `SolutionRequirements`) tells which
  root or family needs which condition. Requirements no longer contain weaker duplicates of a stronger condition on the
  same expression or conditions that always hold, such as $e^a \ne 0$.
- Core: the equation solver solves equations with one radical, also of a function of the unknown
  ($\sqrt{x + 1} = x - 1$ gives $3$, $\sqrt{e^x + 1} = e^x - 1$ gives $\ln 3$): the radical is isolated and raised to
  its index, and extraneous roots are discarded by exact sign checks.
- Core: the equation solver solves equations that are rational in a radical of one function of $x$, such as
  $\frac{1}{\sqrt x + 1} = \frac13$ and $\frac{1}{\sqrt{e^x - 1} + 1} = \frac13$, and discards the roots at poles.
- Core: the equation solver expands constant shifts of angles with the addition theorems, so that $\sin(x + 1) = \cos x$,
  $\sin(x + \frac\pi3) = \sin x$ and $\tan(x + 1) = \tan x$ (no solution) are solved with all families.
- Core: inverse-function solutions with a parameter on the right-hand side state in `Requirements` when they are real:
  $|a| \le 1$ for $\sin u = a$ and $\cos u = a$, $a \ge 0$ for $\sqrt x = a$, and the range of the inner argument
  ($\sin x^2 = a$, $\sin\sqrt x = a$, $\sin e^x = a$). Before, these families carried no such condition.
- SignalProcessing: `BiorthogonalFamily.Cdf97`, the 9/7 wavelet for `BiorthogonalWavelets.Forward`/`Decompose`, `WaveletPackets`
  and best basis (optional `digits`, default 30). Each lifting step is rounded to `digits` decimals, so reconstruction is exact
  and denominators do not grow from level to level.
- SignalProcessing: `AdaptiveFilter.GradientLattice`, the gradient adaptive lattice (exact with a rational step and optional `digits`,
  and in `double`), and a `double` overload of `LeastSquaresLattice`; both `double` forms return the new `LatticeResult`.
- SignalProcessing: `Butterworth.BandFactorization` gives the band-pass and band-stop with exact cyclotomic coefficients for rational
  pre-warped edges; `ChebyshevI.Sections` and `BandSections` give Chebyshev I filters as sections with coefficients in radicals
  (`FilterSections`, `ToFilter(digits)`).
- SignalProcessing: `WaveletPackets.BestBasis` now takes `WaveletFamily.Daubechies8` (it threw `ArgumentException` before). Zeros and
  signs are decided exactly in the field of degree 24 of its filter.
- AlgebraicStructures: `GroebnerAlgorithm.Modular` computes a reduced Gröbner basis over $\mathbb{Q}$ (graded orders) modulo word
  primes with Chinese remaindering and rational reconstruction, discards unlucky primes and verifies the result exactly. It is
  opt-in: it returns the same basis as the exact path but was slower on every system measured.
- AlgebraicStructures: `PolynomialIdeal.Decompose()` describes positive-dimensional solution sets exactly by cells with free
  variables, non-vanishing conditions and a parametrisation (`PolynomialSolutionSet`, `PolynomialSolutionCell`). `Solve` is
  unchanged for zero-dimensional ideals and its error message points to `Decompose`.

### Changed

- Calculus: `ComplexExpression.ToString()` (results of `Transforms.Fourier.Transform` and other complex-valued results) is plain text like `Expression.ToString()`; it was LaTeX, which showed up raw in string concatenation and console output. `ToLatex()` is unchanged.
- Core: `ToString()` prints the constant π as `pi` instead of `pi(1)` (for example `(2/3 * pi)`). `ToLatex()` and parsing are unchanged.
- LinearAlgebra: the product of `Matrix<Rational>` also works over one common denominator per row and column when entries
  exceed 62 bits, accumulating in `BigInteger` or, for large entries from dimension 16 on, by residues modulo several primes
  and Chinese remaindering; it is many times faster for large fractions with shared denominators and for large matrices, and
  the results are unchanged.
- LinearAlgebra: determinant, rank, inverse, linear solves and reduced row echelon forms of rational matrices are computed
  by fraction-free elimination in integers, several times faster with the same exact results.
- LinearAlgebra: determinants of large rational, `BigInteger` and `Integer` matrices are computed modulo several primes, and
  a full rank is certified with one prime; the results are unchanged.
- LinearAlgebra: linear solves and inverses of large non-singular rational matrices use the same modular computation.
- SignalProcessing: the Daubechies-8 best basis works on 24 integers over one denominator, multiplies by the filter through integer
  matrices and reads signs from fixed-point approximations. The results are unchanged and it is about 5 to 50 times faster.

## [0.1.0-alpha.24] - 2026-12-26

### Added

- Combinatorics: `FiniteSums.ClosedForm` solves recurrences of order one that have parameters, as in
  $\sum_k\binom nk\binom m{n-k} = \binom{m+n}{n}$ and $\sum_k\binom ak\binom b{n-k} = \binom{a+b}{n}$; factors with a
  parameter become quotients of gamma functions.
- Combinatorics: `FiniteSums.Telescope` and `ClosedForm` accept powers of symbolic bases with a negative constant exponent
  part or a symbolic denominator, as in $x^{k-1}$ or $\bigl(x/(x+1)\bigr)^{k+2}$.
- Combinatorics: `FiniteSums.Telescope` finds recurrences of order up to 4 (before: 3), as for $\sum_k\binom n{4k}2^k$.
- LinearAlgebra: `Decompositions.Eigenvalues` reports `Eigenspaces` (algebraic and geometric multiplicity, eigenvectors, Jordan
  chains), `IsComplete` and `Conditions`. Defective eigenvalues of symbolic matrices get exact Jordan chains as columns instead of
  a repeated eigenvector ($2\times 2$, $3\times 3$) or a `NotSupportedException` (larger); $a I$ of size 2 gets two independent
  eigenvectors.
- LinearAlgebra: `Spectral.Jordan` works for symbolic matrices with a closed-form spectrum ($AP = PJ$ exactly, generic
  parameter values, `JordanDecomposition.Conditions`).
- SignalProcessing: `WaveletFamily.Daubechies6` and `Daubechies8`, derived from the defining equations. `Wavelets.ScalingFilter`
  and `WaveletFilter` give the filters of every orthogonal family exactly in real radicals, the `Sequence` transforms are accurate
  to any `digits`, and `WaveletPackets.BestBasis` decides Daubechies-6 ties exactly in $\mathbb{Q}(\sqrt{5+2\sqrt{10}})$ (it is
  not offered for Daubechies-8).
- SignalProcessing: the CDF 9/7 wavelet by lifting: `BiorthogonalWavelets.Cdf97Forward`, `Cdf97Inverse`, `Cdf97Decompose`,
  `Cdf97Reconstruct` with periodic or symmetric boundaries, exactly invertible for every `digits`, and `Cdf97Lifting` with the
  constants exactly in radicals or as rationals.
- NumberTheory: `PrimalityCertificate` has a new method `PrimalityProofMethod.EllipticCurve` with the link `Curve`
  (`EllipticCurveStep`: curve, point, order, prime factor and the certificate of that factor), and `Verify()` checks such
  chains with exact modular arithmetic (Goldwasser–Kilian). `ProvePrime` falls back to a complex-multiplication search
  (Atkin–Morain) when $n - 1$ and $n + 1$ do not factor far enough, so primes of 30 to about 150 digits get a proof where it
  returned `null` before; the search is deterministic and bounded. `ProvePrime` now tries $n \mp 1$ with a small fixed
  factoring effort first, then the elliptic-curve search, and the full-effort $n \mp 1$ factoring last. Primes whose $n - 1$ or
  $n + 1$ is hard to factor therefore get a faster proof, possibly with a different method (for example `EllipticCurve` instead
  of `Morrison`), and some Pocklington proofs of 50 to 100 digits became Morrison proofs; easy primes keep their certificates.
- Calculus: improper integrals of sums, products and natural powers of sines and cosines with polynomial phases, such as
  $\int_0^\infty \frac{\sin^2 x}{1+x^2}dx$ and $\int_0^\infty \frac{\sin^3 x}{x}dx$, by the product-to-sum formulas, when every
  resulting term converges on its own; a removable singularity such as that of $\frac{1-\cos x}{x^2}$ is not split apart.
  `Evaluate` reports divergence when exactly one term diverges.
- Combinatorics: `FiniteProducts.ClosedForm` takes linear factors with parameter coefficients, such as
  $\prod_{k=1}^{n}(ak+b)$ (valid for $a\ne0$ and $1+b/a$ not a non-positive integer), and quadratic factors with real
  irrational zeros, such as $k^2-2$, as gamma quotients.
- Combinatorics: `InfiniteProducts.Evaluate` gives values for irrational and complex zeros that pair up by the reflection
  formula, such as $\prod_{k\ge1}(1+1/k^2) = \sinh\pi/\pi$ (quadratic factors $k^2+pk+q$ with an integer $p$, and quartics
  even around a centre in $\tfrac12\mathbb{Z}$); before, `Value` was `null`.
- Core: `EquationSolver` solves equations that are polynomial or rational in one function after an identity: exponentials of
  one base ($4^x - 3\cdot2^x + 2 = 0$, $e^x - 4e^{-x} = 3$), $\cos^2 = 1 - \sin^2$ and $1/\cos^2 = 1 + \tan^2$
  ($\cos^2x + \sin x = 1$). A logarithm of an exact power of a rational base is returned as that integer ($2^x = 8$ gives $3$).
- Core: `EquationSolver` solves exponentials on both sides, $c_1a^{F} = c_2b^{G}$ (for example $2^x = 3^{x-1}$), through exact
  logarithms, and $\ln f = \ln g$ with the check $f > 0$, for polynomials $F, G, f, g$.
- Core: periodic equations in a non-linear argument, such as $\sin x^2 = \frac12$, number their families so that exactly
  $k \ge 0$ gives the real roots, and state this in `Requirements`.
- Core: the equation solver applies $\ln x^n = n \ln |x|$ on each admissible sign of $x$ and combines sums of logarithms,
  so that $\ln x^2 + \ln x = 3$ and $\ln x + \ln(x - 1) = \ln 2$ are solved with the domain of every logarithm kept.
- Core: the equation solver writes $\sinh$, $\cosh$ and $\tanh$ through $e^x$, so that $\cosh x = 2$ and
  $\sinh x + 2\cosh x = 3$ are solved exactly.
- Core: $a \sin u + b \cos u = c$ is solved in the amplitude-phase form $R \sin(u + \varphi) = c$ with exact $R$ and
  $\varphi$, including $\sin x = \cos x$; $|c| > R$ is reported as having no real solution.
- Core: the equation solver expands integer multiples of one angle and separates sine and cosine, so that
  $\cos 2x + \sin x = 0$, $\sin 2x = \cos x$, $\tan 2x = 3\tan x$ and $\sin x = \tan x$ are solved with all real families.

### Changed

- LinearAlgebra: `SymbolicEigenvalues` returns closed forms in radicals (or the trigonometric form) for blocks of size 3 or 4 with
  rational entries whose eigenvalues are not all in a field $\mathbb{Q}(\sqrt d,i)$, where it returned approximations; so
  `Decompositions.Eigenvalues` now finds eigenvectors for a parametric matrix with such a block instead of throwing
  `NotSupportedException`. A quartic factor whose resolvent cubic has a positive rational root is written with square roots only.
- LinearAlgebra: `SymbolicEigenvalues` and `Eigenvalues` also solve a parametric quartic with long coefficients (for example the
  companion matrix with four letters, or a generic symbolic $4\times4$ matrix), where the spectrum was returned incomplete; the
  radicals of such roots are not simplified.
- Combinatorics: `InfiniteProducts.Evaluate` applies Gauss's multiplication formula to complete sets of gamma values, so
  results such as $\Gamma(\tfrac18)\Gamma(\tfrac58)$ become $2^{3/4}\sqrt\pi\,\Gamma(\tfrac14)$; some results without gamma
  values are written with other radicals than before (equal values).
- SignalProcessing: the numerators of the band-stop, Chebyshev II and elliptic designs are built from their unit-circle zeros
  as exact products of $1 - 2\cos\omega\, z^{-1} + z^{-2}$ and $1 \pm z^{-1}$, with rounding only of irrational cosines. They are
  exactly (anti)palindromic and multiple zeros keep their multiplicity; before, each coefficient was rounded on its own.
  Filter coefficients of these designs change at rounding level and have longer numerators and denominators.
- SignalProcessing: the band, elliptic and Chebyshev designs with `double` edges keep the exactly known zeros (at
  $z = \pm 1$, and a band-stop centre with rational cosine) through the final rounding. Their coefficients change at rounding
  level and are no longer all `double` values.
- Core: `Compile` evaluates a repeated subexpression (such as an exponential that occurs many times in a derivative) once per
  call, with identical values. `RiemannianMetric.GeodesicDistance` gets several times faster on non-polynomial metrics.
- Core: `CertifiedEigenvalues` uses about half the CPU time of before (measured on its tests, unoptimised build) with the same
  bounds: symmetric Taylor enclosures are computed from their magnitudes, and interval arithmetic compares endpoints directly.
- NumericalAnalysis: heat and wave equations on rectangles reuse the values of built-in functions in the source and the
  boundary values; a manufactured wave problem with sines and cosines takes less than half the CPU time, with the same results.

### Fixed

- Core: `EquationSolver` no longer reports complex values as real roots when the equation inside an exponential or
  logarithm is a quadratic with transcendental coefficients and a negative discriminant, for example
  $2e^{x^2} = 1$, which now has no solution.
- LinearAlgebra: `Decompositions.Eigenvalues` of a symbolic $3\times3$ matrix with a multiple eigenvalue, such as
  $\operatorname{diag}(a,a,b)$, returned zero eigenvector columns; it now returns independent eigenvectors, and such a double
  root is no longer written as $(a+b\pm\sqrt{(a-b)^2})/2$.
- LinearAlgebra: for symbolic matrices of size 4 and larger, eigenvectors of a multiple eigenvalue of a cubic or quartic factor
  (for example of two equal blocks) are computed over $\mathbb{Q}(\text{parameters})[L]/(g)$ instead of throwing
  `NotSupportedException`, and some quartic companion matrices no longer throw `IndexOutOfRangeException`.
- Calculus: `ImproperIntegrals.Evaluate` without digits could report a wrong value, for example $0$ for
  $\int_0^\infty e^{-(x-1000)^2}dx$, since its floating-point rules returned their last estimate. It now uses the rules of
  `Quadrature` (about 15 digits) and reports `Convergent` with `Value = null` when they do not agree.

## [0.1.0-alpha.23] - 2026-12-25

### Added

- Control: `DiscreteStateSpace.Resample(N)` and `Lift(N)` give the exact model at the sample time $NT_s$, for an input held over $N$
  periods or changing every period.
- Control: `StateSpace.ZeroOrderHold(Ts, digits)` gives $A_d$ and $B_d$ correct to `digits` decimal places for any $A$;
  Control now depends on AlgebraicStructures.
- Combinatorics: `FiniteSums.Telescope` takes summands with parameters besides $n$, such as $\binom nk x^k$ or
  $\binom ak\binom b{n-k}$; `SumRecurrence` has `Parameters` and `ParameterCoefficients` (`Coefficients` is empty then).
- Combinatorics: `FiniteSums.ClosedForm` takes upper bounds $an+b$, including definite sums such as
  $\sum_{k=0}^{2n}\binom nk = 2^n$ when the bounds are proved to contain the support; `ClosedSum.Upper` holds the bound.
- Calculus: the same methods compute polynomial phases of degree three or more with several terms, such as
  $\int_0^\infty \sin(x^3+x)\,dx$, by inverting the phase with Newton's method beyond the roots of its derivative.

### Changed

- Control: `PlacePoles` and `PlaceObserver` succeed for every controllable (observable) pair and take up to 16 states, inputs and
  outputs (before 8, and only when one direction with entries $0\ldots3$ reached all states). With several inputs the returned gain
  can differ from the earlier one.
- Control: `DiscreteTransferFunction.FrequencyResponseAt(w, digits)` returns $H(1)$ exactly at $\omega = 0$ and raises its working
  precision until both parts are correct to `digits` places. Next to a pole on the unit circle it lost accuracy or reported
  a pole that is not there.
- AlgebraicStructures: lexicographic and elimination Gröbner bases of zero-dimensional ideals are computed in grevlex and
  converted by exact linear algebra (FGLM). `Groebner.Basis`, `PolynomialIdeal.Solve` and `Eliminate` return the same
  results; systems such as three dense quadratics in three variables take well under a second instead of more than a
  minute. Worked solutions then show the grevlex computation and the change of order instead of a lexicographic
  Buchberger run.
- SignalProcessing: the numerators of the Butterworth low-pass and of the Chebyshev I low-pass and high-pass are exactly
  $b_0(1 \pm z^{-1})^N$. Before, each coefficient was rounded on its own and the $N$-fold zero held only approximately. $b_0$
  follows from the unchanged gain condition on the rounded denominator; for even-order Chebyshev I it is now taken to `digits`.
- Calculus: the oscillatory quadrature is several times faster for features far out: the nodes are shared by the half
  periods, a half period is computed only to the accuracy that counts in the sum, and large root bounds are sharpened, so
  that peaks farther out than before stay within the limit on half periods.
- Core: `CertifiedEigenvalues` takes about 30 % fewer integration steps with the same bounds: it tries the mesh that decided
  the last count first, and leaves out the longest cut near a continuous spectrum when it cannot add an eigenvalue.
- AlgebraicStructures: finite `SetObject`s look their listed elements up by hash instead of scanning the list, so
  `SetConstructions.Pushout`, `SetMorphism.Apply` and `ExtensionallyEqual` take linear instead of quadratic time on large sets.
  Elements must have consistent `Equals` and `GetHashCode`.

## [0.1.0-alpha.22] - 2026-12-25

### Added

- SignalProcessing: the span-based `BiorthogonalWavelets.Cdf53Forward` and `Cdf53Inverse` take `BoundaryExtension.Symmetric`.
- SignalProcessing: `Butterworth.HighPass` and `HighPassAt` build the high-pass filter, with the overloads of the low-pass.
- SignalProcessing: the biorthogonal wavelet and wavelet packet transforms take `BoundaryExtension.Symmetric`
  (mirrored about the end samples) besides the periodic default, with exact reconstruction.
- SignalProcessing: `WaveletPackets.BestBasis` and `Reconstruct` also take the orthogonal families Haar and Daubechies-4; the
  costs use the orthonormal normalisation and are compared exactly (entropy to its digits), coefficients come to `digits`.
- SignalProcessing: `Butterworth.Factorization(order, t, highPass: true)` gives the high-pass exactly; the result has
  `IsHighPass` and `Numerator`.
- Calculus: the same methods compute slowly decaying oscillations $h(x)\sin(ax+b)$ and $h(x)\cos(ax+b)$ with monotone $h \to 0$,
  such as $\int_1^\infty \frac{\sin x}{x}\,dx$, by the Ooura-Mori double-exponential formula for Fourier integrals; phases
  $ax^n+b$, as in $\int_0^\infty \sin x^2\,dx$, through $u = x^n$.
- Calculus: the Dirichlet test proves eventual monotonicity from the dominant term of sums of powers and logarithms, so that
  `ImproperIntegrals` decides and computes $\int_1^\infty \frac{\ln x\,\sin x}{x}\,dx$.
- Calculus: `ImproperIntegrals.Quadrature` and `Evaluate` with digits compute oscillations with any quadratic phase, such as
  $\int_0^\infty \sin(x^2+x)\,dx$, by completing the square.
- Calculus: the oscillatory quadrature sums half periods up to features of the factor far out, as in
  $\int_0^\infty \frac{\sin x}{(x-1000)^2+1}\,dx$, up to $\min(2048, 50\,000/\max(25, d))$ half periods for $d$ digits.

### Changed

- LinearAlgebra: the documentation no longer says that there are no matrix functions for the generic matrix;
  $e^A$ and $\log A$ of a `Matrix<Rational>` to a chosen number of digits are `MatrixSeries.Exp`/`Log` in
  AlgebraicStructures.
- AlgebraicStructures: `MatrixSeries.Log` (and `LogarithmWithBound`) sums the atanh form of the series after inverse
  scaling and squaring whenever $\|A - I\|_\infty > 1/2$, instead of the plain series up to norm $1$: milliseconds instead
  of minutes near norm $1$, same error bound; the entries are now rounded to $d + 3$ digits and `Terms` is much smaller.

## [0.1.0-alpha.21] - 2026-12-25

### Added

- AlgebraicStructures: multivariate factorisation over finite fields takes $p$-th roots (inverse Frobenius) and keeps
  multiplicities divisible by the characteristic in the square-free decomposition, so $p$-th powers no longer go to the
  Kronecker subset search.
- Core: `Expression.Simplify` collects like terms of expressions with constants of a domain $R$ (`Expression<R>` trees)
  using the arithmetic of $R$, including coefficients that become zero.
- LinearAlgebra: the product of `Matrix<Rational>` uses one common denominator per row and column and integer dot
  products; several times faster from $16 \times 16$ on, with identical results.
- Combinatorics: `FiniteSums.ClosedForm` sums rational functions of the index with parameters in the denominator, such as
  $\sum k/(2k+a)$ or $\sum k^2/(ak+b)^2$, by polynomial division and partial fractions over the parameters.
- Calculus: `SeriesAnalysis.Sum` sums such terms as infinite series when they converge.
- Calculus: `ImproperIntegrals.Evaluate(f, x, a, b, digits)` and `ImproperIntegrals.Quadrature` compute improper integrals without
  closed form with any number of digits by double-exponential (tanh-sinh, exp-sinh, sinh-sinh) quadrature; agreement of two step
  sizes is an estimate, not a proof, and divergence or slowly decaying oscillation throws `ArithmeticException`.
- SignalProcessing: `WaveletPackets.BestBasis` selects the cheapest basis of a packet tree for an additive `WaveletCost`
  (nonzero count, threshold count, $\ell^1$, custom, or entropy to `digits`), with exact reconstruction.
- SignalProcessing: `Butterworth.Factorization(order, t)` gives the low-pass exactly: poles, gain and denominator
  as cyclotomic numbers.

### Fixed

- Statistics: quantiles found by Newton's method keep their significant digits when they are tiny (below $10^{-5}$) or far
  out instead of coming back as 0 or with few digits; `RegularizedGammaQ` for a tiny shape and `RegularizedBeta` for a tiny
  second shape no longer lose the complement $1-\dots$ to cancellation.
- Calculus: `ResidueCalculus.Residues` and `ContourIntegral` handle poles of order above 1 off the real axis under a
  numerator with unknown zeros, such as $(e^z+z)/(e^z-1)^2$ at $2\pi i$, and lower the order by zeros of that numerator.
- Calculus: `ComplexSeries.RadiusOfConvergence` decides whether a numerator with unknown zeros (such as `e^z + z` or a quintic
  factor) cancels a denominator zero off the real axis, instead of refusing.
- Core: the certified root centres of tiny irrational roots are no longer 0 or rounding noise; they are accurate relative to
  the size of the root.
- Calculus: the numeric fallback of `FieldIntegrals` no longer rounds tiny integrands and results (below $10^{-30}$) to 0.
- Statistics: densities, tail probabilities and the Beta and regularised incomplete functions keep their significant digits
  below $10^{-5}$ (down to $10^{-2000}$) instead of rounding to 0 or to a few digits; `PoissonDistribution.SurvivalProbability`
  is computed from the incomplete gamma function and the normal lower tail without cancellation.
- Control: `RootLocus` decides the sign of the gain at irrational breakaway points exactly; points with $0<K\le10^{-12}$
  were dropped before.
- SignalProcessing: `Jury.Analyze` (and `DigitalFilter.Jury`) decides marginal versus unstable exactly; a root without an
  exact form within about $10^{-12}$ of the unit circle was counted as on the circle.

## [0.1.0-alpha.20] - 2026-12-25

### Added

- Calculus: residues and contour integrals accept denominators $s\,e^{az+b} + t$ with rational $a$, $b$, $s$, $t$, such as
  $2e^z - 4$ or $e^{z+1} - 1$.
- Calculus: the Laplace transform of $e^{-pt^2+qt+r}$ also takes letters when $p$ is known to be positive, such as
  $e^{-at^2}$ under `Assumptions.That(a > 0)`.
- Combinatorics: `FiniteSums.ClosedForm` sums terms $c/(ak+b)^m$ with a parameter $a$ through digamma and polygamma, such
  as $\sum 1/(ak+b)$; the new `ClosedSum.Requirements` states $a \ne 0$.
- SignalProcessing: `Multirate.AntiAliasFilter(factor, digits)`, windowed-sinc taps with DC gain exactly 1 and exact polyphase branch sums.
- SignalProcessing: biorthogonal families `Cdf13`, `Cdf53`, `Cdf93`, `DeslauriersDubuc42` and `DeslauriersDubuc44` by exact lifting
  (`BiorthogonalWavelets.Forward`, `Inverse`, `Decompose`, `Reconstruct` with a `BiorthogonalFamily`), and `WaveletPackets` for these and for Haar
  and Daubechies-4.
- SignalProcessing: `AdaptiveFilter.LeastSquaresLattice`, the exact least-squares lattice.

### Changed

- SignalProcessing: `Multirate.Resample` (and the delay-compensated `Decimate` and `Interpolate`) works in polyphase form. The results are unchanged; the
  limit of $2^{20}$ now counts the products of taps and nonzero samples instead of output length times taps, so larger calls are accepted.
- SignalProcessing: **behaviour change** for factors above 65: the default filter of `Multirate.Decimate` and `Interpolate` without
  `compensateDelay` is now `AntiAliasFilter` instead of a moving average cut to 65 taps, which aliased and left gaps in interpolated signals. The
  results differ, the delay is $4M$ samples of the higher rate, and the polyphase limit of $2^{20}$ products applies. Factors up to 65 are unchanged.

### Fixed

- Core: `CubicFormula.Roots` approximations and `AlgebraicNumber.Approximate` keep `digits` significant digits for tiny values
  instead of losing them to cancellation and decimal rounding (the root $10^{-40}$ of $x^3 + x - 10^{-40}$ was 0).
- Statistics: the exact `Correlation`, `CorrelationAsync` and `SpearmanCorrelation` throw `ArgumentException` for constant
  data (correlation undefined) instead of returning 0, like the generic overloads.
- Geometry: `Ellipse2D.PerimeterValue` no longer returns 0 for tiny ellipses.
- AlgebraicStructures: ambiguous XML-doc references (`Einstein`, `Polynomial<T>.ToString`) point to the intended overload (CS0419).
- Control docs: the root-locus description states the $10^{-12}$ gain threshold for breakaway points at irrational roots.
- Calculus: `ResidueCalculus.Residues` no longer lists a removable point off the real axis as a pole with residue 0 when
  the numerator is a sum with unknown zeros, such as $(\cosh z + 1)/\sinh z$ at $i\pi$.

## [0.1.0-alpha.19] - 2026-12-25

### Added

- Calculus: `ResidueCalculus.Residues` and `ContourIntegral` handle higher-order poles off the real axis (such as
  $1/(e^z-1)^2$ at $2\pi i$) and denominators $e^{az} - c$ with any rational $c \ne 0$, whose poles involve $\ln|c|$.
- Calculus: Fourier series of products of polynomials, exponentials and sines or cosines of linear arguments, such as
  $e^x\sin x$, have their coefficients in closed form in $n$ (`An`, `Bn`); resonant indices keep their own exact values.
- Calculus: exact residues, contour integrals over circles and radius of convergence for quotients of elementary functions such as $1/\sin z$, $e^z/(z^2+1)$ and $z/(e^z-1)$; `ResidueCalculus.Residues(f, z, center, radius)`.
- Calculus: forward Laplace transforms of $1/(t+c)^n$ and $\ln(at+b)$ (exponential integral), of $\cos a\sqrt t$, $\cosh a\sqrt t$, $\sin a\sqrt t/\sqrt t$ (error functions) and the inverse of $-e^{cs}\operatorname{Ei}(-cs)$; `RationalSpecialFunctions.Ei` and `Erfi`, evaluable as `Ei` and `erfi` with derivative rules.
- Combinatorics: `FiniteSums.ClosedForm` sums multiple poles at any rational number with the polygamma functions and parameter
  denominators $(qk+p)^m$; `RationalSpecialFunctions.Polygamma` evaluates them.
- Logic: the parser reads `iff`, so the default `ToString()` of every propositional formula parses back.
- Logic: `KarnaughMap.ToTypst` draws the group outlines (also wrapped ones) over its table; `ToTikz` gives the picture with outlines for LaTeX.

### Fixed

- NumberSystems.Conversion: `ToBase` chose one fractional digit too few for large bases where $\lceil m \ln B / \ln B' \rceil$ is
  only barely above an integer; the count is now decided with integers.
- Control: `PhaseRadiansAt(omega, digits)` (also `Bode` with `digits` and delayed systems) decides the number of full turns exactly; next
  to a zero or pole on or very close to the imaginary axis it could be off by a turn.
- Calculus: `ClassicalProblems.CylinderSurfaceAreaOptimization` works for volumes beyond the range of `double`; it evaluates the closed
  form of the minimum (`Iterations` is 0) and throws `ArgumentOutOfRangeException` for a volume that is not positive.
- Core: `RationalMath.Sqrt`/`Root` keep `digits` significant digits for tiny roots instead of rounding them to decimal places
  (a root of $10^{-80}$ was 0); `RiemannianMetric.CurveLength` no longer returns 0 for tiny arcs.
- Statistics: the exact `Skewness` and `Kurtosis` (also async) of constant data throw the documented `ArgumentException` instead of returning 0.
  Bayes factor labels, the $z$-score of the `FixedBayesianInference` intervals and the order statistic of the Shapiro-Wilk Monte-Carlo critical
  value are chosen by exact comparison.
- Core: `RationalMath.Pow` and `RationalMath.Log` keep their accuracy for arguments beyond the range of `double` and for bases next to
  $1$, and `Real.Log` recognises exact powers there.
- Control: `RootLocus` no longer drops a critical gain that is positive but below the range of `double`.
- AdvancedFunctions: `RationalSpecialFunctions.GaussHypergeometric2F1` loses no accuracy when $x$ is closer to $1$ than a `double` can tell, and
  `Zeta` works arbitrarily close to its pole (it threw `DivideByZeroException` from about $1+10^{-310}$).

## [0.1.0-alpha.18] - 2026-12-25

### Added

- Logic: one text syntax for formulas: `~a`, `-a`, `a'`, `not a`, `and`, `or`, `xor`, `nand`, `nor`, `*`, `·`, `+`, `0`, `1` and engineering notation (`ab' + c`); the operators `~p` and `-p`; `BooleanExpression.Variables` for `var (a, b, c) = ...`; `ToString(BooleanStyle)` in symbol, C# or engineering notation.
- Arbitrary precision next to the `double` methods: `ValueAt(x, digits)` of differential equations and systems (closed form, or
  extrapolation of the modified midpoint rule, confirmed by a second run), `RationalSpecialFunctions.HankelH1`/`HankelH2` over
  `ComplexOf<Rational>` and `RationalSpecialFunctions.HurwitzZeta` for real and complex arguments (Euler-Maclaurin).
- Control: `TransferMatrix` connections (`+`, `-`, series `*`, `Feedback`), `TransferMatrix.Of`/`Identity`, `Poles`, `TransmissionZeros` and
  value equality; the exception of `StateSpace.ToTransferFunction` names `ToTransferMatrix()`.
- Control: `Routh.StabilityConditions` gives the exact Hurwitz inequalities of a polynomial with any number of symbolic parameters.
- Control: `TransferFunction.PadeDelay` (Padé approximation of $e^{-sT}$ of any order up to 64) and `WithDelay`/`DelayedTransferFunction` for the
  true delay: frequency response, phase crossovers, phase margin, closed-loop right-half-plane poles, stability and `DelayMargin`.
- Combinatorics: `FiniteSums.ClosedForm` sums simple poles at any rational number and terms $c/(k+p)$ with a parameter $p$ with the
  `digamma` function, and accepts rational poles up to $5000$; `FiniteProducts.ClosedForm` takes factors $k + p$ with a parameter $p$
  (gamma quotients).
- A logo: icon of the NuGet packages, header and favicon of the documentation site, word mark in the README.
- Rational overloads with `digits` of `WaveEquations.Solve` and of the two-dimensional time-dependent `Solve` methods (`RationalPlaneEvolution`),
  and of the continuous matrix LQR (`Lqr.Continuous(system, q, r, digits)`).
- The rational overload of `ParabolicEquations.Solve` on an interval takes `unknown` for a nonlinear source or a diffusion coefficient $a(u)$.
- Fourier series have closed forms in $n$ for polynomials times $\sin$ or $\cos$ and for $|\sin x|$-type pieces; resonant
  indices are listed in `FourierSeriesResult.ResonantIndices`.
- `ComplexAnalysis.LaurentCoefficients` and `ResidueCalculus.ResidueAt`: exact Laurent coefficients and residues of
  meromorphic quotients such as $e^z/z^3$, $1/\sin z$, $z/(e^z-1)$ or $\cot z$ at rationals and multiples of $\pi$.
- The forward Laplace transform has closed forms for Bessel functions, functions of $\sqrt t$, $e^{-c/t}$, Gaussians,
  $\operatorname{erf}(a/\sqrt t)$, $\ln^2 t$ and non-integer powers times $\sin$, $\cos$ or $\ln$.

### Changed

- Logic: in formula text a prime is a negation (`p'` was a variable named `p'`), and `and`, `or`, `not`, `xor`, `nand`, `nor` are reserved words (a lone one was a variable).
- Breaking: `ParabolicEquations.SolveExact`, `EllipticEquations.SolveExact` and `Dft.InverseExact` are now overloads named `Solve` and
  `Dft.Inverse`. In the rational grid solvers `digits` moved from after the boundary values to the last parameter and defaults to 30;
  pass it by name (`digits: 20`), a call without it returns the `double` grid.

### Fixed

- `QuantityDifferentialSolution.ValueAt` computed in `double` and returned the result as an exact quantity; it now computes to
  `digits` places (default 30).
- Statistics: roots of values below 1 (standard deviation, z-scores, skewness, correlation, regression standard errors, geometric mean, tests and
  intervals) now keep `Digits` digits relative to their size. Before, they were rounded to 30 decimal places, so data around $10^{-40}$ gave a
  standard deviation and skewness of 0 and `Correlation` threw `DivideByZeroException`.
- Statistics: the generic floating-point overloads recognise constant data. Before, the rounding of the mean gave e.g. seven values `0.1` a
  positive variance, skewness 1 and kurtosis $-2$ instead of variance 0 and the documented `ArgumentException`.
- Core: `Rational.FromDouble` returns every decimal of at most 14 significant digits exactly; before, some were replaced
  by a nearby simple fraction. Longer doubles are still approximated (see `FromShortestDecimal` for a round trip).
- Core: `Rational.ToDouble` is correctly rounded (nearest, ties to even, including subnormals and overflow); before, it
  truncated numerator and denominator beyond $2^{53}$ and could be off in the last place.
- Core: `RiemannSphereDomain.Infinity` and the projection of the north pole threw; both are now `null`, so their type is
  `ComplexOf<Rational>?`.
- Core: `Rational.FromDouble` (and the implicit conversions from `float` and `double`) no longer turns small values such as $10^{-20}$ into $0$ or
  saturates large ones such as $10^{20}$; converting a `Real` to `decimal` no longer goes through `double`; `ToDecimal` keeps all digits when numerator or denominator exceed the `decimal` range; `FixedPoint32/64/128.FromDouble`
  no longer loses a unit (`0.29` with two places gave `0.28`).
- Core: `OnUnitCircle`, `InUnitDisk` and the stereographic projection of the complex domains compare rationals exactly instead of using a `double` tolerance.
  The decimal exponent in polynomial root bounds works below the range of `double`.
- Calculus: p-series and power-sequence terms are exact for integer exponents; the root test works for terms outside the range of `double`; integer
  square and higher roots of huge numbers no longer go through `double`; Rodrigues' formula rejects a non-integer degree instead of truncating it,
  and `Gamma` and the reduction formulas guard against huge integers.
- Statistics: binomial and geometric distributions floor their argument exactly ($3-10^{-30}$ counts as below $3$).
- Control: root locus and margins decide signs exactly; a breakaway point with a tiny positive gain is no longer dropped.
- Units and FunctionalAnalysis: `decimal` quantities from large fractions no longer overflow or lose digits; `IsBounded` is no longer `false` for a
  norm beyond the range of `double`.

## [0.1.0-alpha.17] - 2026-12-25

### Added

- Exact counterparts of `double`-only methods: Control frequency responses, margins, Bode/Nyquist/singular-value data, discrete matrix LQR and `RationalKalmanFilter`; `ParabolicEquations.SolveExact` and `EllipticEquations.SolveExact`; further functions in `RationalSpecialFunctions`; `DensityMatrix` measures with `digits`; Newton and secant iteration, `VonMangoldtFunction` and `Point.Create2D`/`Create3D` over `Rational`.
- A test that fails when a new public method takes or returns only `double`/`Complex` without an exact sibling or a stated reason.
- SignalProcessing: rational paths with a requested accuracy next to the `double` ones: `Sequence` overloads of `Signal`, `WindowFunctions.Exact`,
  `FirDesign` with `Rational` cutoffs and `Gain(Sequence, ...)`, Haar and Daubechies-4 transforms on `Sequence` (`ExactWaveletDecomposition`),
  exact LMS, NLMS and RLS (`ExactAdaptiveResult`), and `Rational` overloads with `digits` for the Butterworth, Chebyshev and elliptic designs.
- SignalProcessing: `Sequence` paths for `Dft.Transform`, `Hilbert`, `SpectralEstimation.Periodogram` and `Welch` (`ExactPowerSpectrum`), and
  `DigitalFilter.ResponseAt` and `FrequencyResponse` with `digits` (`ExactFrequencyResponseData`). The guard test now lists the
  SignalProcessing exceptions one by one and also flags methods that return a record holding only floating-point data.

### Changed

- Units: in the solver with units, a bare number (including $0$) compared with or equated to a temperature on an offset scale
  (°C, °F, ...) now throws a `DimensionalAnalysisException` that asks for the unit. Before, `Tc > 0` silently meant above $0$ K and
  accepted $-5\,^\circ$C. Kelvin, temperature differences and declared domains are unchanged.
- SignalProcessing: Butterworth, Chebyshev, band-pass, band-stop and elliptic designs no longer compute through `double`. Designs with `Rational`
  arguments have coefficients to 30 decimals by default; designs with `double` edges are rounded to `double` once at the end. The pole tests of
  `Jury.Analyze` compare rationals, and
  `DigitalFilter.IsStable` uses the fraction-free Schur-Cohn reduction.

### Fixed

- SignalProcessing: `Hilbert.AnalyticSignal`, `Transform` and `Envelope` of odd length now double the highest positive frequency; before, it
  was kept once, so that component had half its amplitude.
- AlgebraicStructures: `ExteriorAlgebra.TotalDimension` and `CliffordAlgebra.Dimension` throw `OverflowException` for 31 and more
  dimensions instead of returning a wrapped number.
- AlgebraicStructures: `SymmetricAlgebra.GradedDimension` and `ExteriorAlgebra.GradedDimension` throw `OverflowException` instead of returning a wrapped number when the dimension does not fit into an `int`.

## [0.1.0-alpha.16] - 2026-12-25

### Fixed

- Statistics: `StatisticalTests.MannWhitneyUTest` no longer overflows `int` for samples of about 1000 observations and more.
- Statistics: the Wilcoxon and Mann-Whitney continuity corrections no longer move a statistic past its mean (p = 1 there).
- Statistics: `KolmogorovSmirnovTest` uses left limits for discrete distributions instead of overstating the distance.
- Statistics: the Anderson-Darling test counts far outliers correctly and no longer returns p = 1 for extremely large statistics.
- Statistics: `PoissonDistribution.ProbabilityMass` with a large $\lambda$ returned wrong values or $0$; the densities of
  the gamma, beta, chi-squared and F distributions with large parameters returned $0$, wrong values or threw
  `DivideByZeroException`.
- Statistics: distribution functions far in the tails (normal at $z = 300$, gamma and chi-squared at large arguments)
  threw `ArgumentOutOfRangeException` instead of returning $0$ or $1$.
- Sets: `SetNormalizationUtilities.FindSimplestForm` threw `InvalidOperationException` for expressions containing an empty
  finite set; the double-complement rule and pattern cancelled complements taken in different universes.
- Core: `Rational.Log`, `Exp`, `Sin`, `Cos`, `Tan` and the extension `Sqrt` computed via `double` (about 15 digits,
  failing beyond the range of `double`); they now use `RationalMath` with 30 decimal digits.
- Core: `RationalMath.Sin`, `Cos`, `Tan` and `Exp` failed for arguments beyond the range of `double`.
- Units: `QuantityConverter.ConvertNumericType` converted through `double`, so `decimal` and large integer values lost
  digits (e.g. $2^{53}+1$ became $2^{53}$). Conversions between `Rational`, `BigInteger`, `decimal` and the integer types
  are now exact.

## [0.1.0-alpha.15] - 2026-12-24

### Added

- Calculus: `SeriesAnalysis.Sum` sums arithmetic-geometric series $\sum P(n)r^n$ (rational $|r|<1$), $\sum r^n/n$ and
  $\sum (-1)^{n+1}/n^{2l}$ ($l \le 4$); they returned `null` or did not finish before.
- `AxiomSharp.LinearAlgebra`: the result of `Matrix<Rational>.Eigen()` also reports the irrational and complex eigenvalues:
  `NonRationalEigenvalues()` gives exact radicals with exact eigenvectors for quadratic factors, and approximations with error
  bounds and eigenvectors exact over $\mathbb{Q}(\theta)$ for other irreducible factors. New
  `IsDiagonalizableOverComplex()`.
- `AxiomSharp.Control`: `StateSpace.ZeroOrderHoldSymbolic` also covers defective matrices (double integrator, repeated
  poles) and complex or irrational eigenvalue pairs.
- `AxiomSharp.Control`: `TransferFunction.PhaseRadians`/`PhaseDegrees` accept poles and zeros on the imaginary axis
  (undamped resonator, ideal notch) as a `heaviside` jump instead of throwing.
- `AxiomSharp.Combinatorics`: `FiniteSums.Telescope` finds recurrences of order at most 3 with a certificate for definite
  hypergeometric sums with natural bounds (creative telescoping), and `FiniteSums.ClosedForm` uses recurrences of order
  one to close further definite sums such as $\sum_k\binom nk\binom{2n}{k}$.
- `AxiomSharp.NumericalAnalysis`: `MonteCarloIntegration` over boxes in any dimension with a standard error, and
  `QuasiMonteCarloIntegration` (randomly shifted Halton points) for much faster convergence.
- `MullerComplex` with an expression evaluates inverse trigonometric and area functions, the reciprocal functions and
  `log10`/`log2` at non-real points, with principal branches.

### Changed

- Performance, same results: `Expression.Simplify` on long sums, `Matrix.Determinant` of numeric matrices from 5x5 on and
  `RationalPolynomials.Factor` / `PolynomialRing<Rational>.Gcd` are several times faster and allocate less.
- Performance, same results: `Expression.GetVariables` (also speeds up differentiation of long sums),
  `Graph<T>.Edges` (with it `KruskalMST` and other edge-based algorithms) and `StronglyConnectedComponents` are
  several times faster and allocate less.

### Fixed

- `AxiomSharp.Core`: `Rational.FromDecimal` (and the implicit conversion from `decimal`) no longer returns a wrong value
  when a 32-bit word of the decimal's mantissa has its top bit set (for example `0.123456789012345m` or `-2147483648m`).
- `AxiomSharp.Calculus`: `ImproperIntegrals.Evaluate` no longer reports convergence with a finite value when a pole at an
  irrational point lies inside the interval (for example `tan(x)` over `[1/10, 4]`); the result is undecided.
- `AxiomSharp.Formulas`: `SymbolicIntegral.MultipleIntegral` no longer returns a finite number for divergent integrals such
  as $\int_{-1}^{1}x^{-2}\,dx$; convergent improper integrals are evaluated by `ImproperIntegrals`.
- `AxiomSharp.Calculus`: `ImproperIntegrals.Evaluate` and limits answer quickly instead of running practically forever for
  integrands such as $e^x/x$ or $e^{-x^2}/x^2$ near $0$: `exp`, `cos`, `cosh`, `sin`, `sinh` and `tan` of an argument
  tending to $0$ have leading terms, and L'Hôpital's rule gives up when the derivatives grow too large.
- `AxiomSharp.Formulas`: `SymbolicIntegral.MultipleIntegral` throws `ArgumentException` for divergent integrands without an
  antiderivative (such as $e^x/x$ over $[-1,1]$) instead of a `DivideByZeroException` or a meaningless number; a quadrature
  whose error estimate stays large throws as well.
- `AxiomSharp.Calculus`: the quadrature of `IteratedIntegrals` no longer rounds nodes close to an end-point singularity at
  $0$ onto it.
- `AxiomSharp.Core`: `PolynomialRoots.Factor` no longer reports a reducible factor as irreducible when a factor found before
  has a smaller leading coefficient than the polynomial (the cofactor then had non-integer coefficients).
- `AxiomSharp.NumericalAnalysis`: `MullerComplex`, `MullerMethod` and `SecantMethod` no longer report convergence at a
  point that is not a zero when a very steep first step is tiny (for example `exp(x) + 1` from 40, 41, 0).
- `AxiomSharp.Calculus`: `DefiniteIntegral.Compute` now rejects integrands with a pole between or at limits such as
  multiples of pi (for example `1/cos(x)^2` over `[0, pi]`) instead of returning a finite number.
- `AxiomSharp.GraphTheory`: `PrimMST` no longer throws when two candidate edges have the same weight.
- `AxiomSharp.GraphTheory`: `Dijkstra` no longer throws `ArgumentException` on equal distances when the vertex type is not `IComparable`; ties are broken by insertion order.
- `AxiomSharp.Control`: `PhaseMargin()` reports the critical gain crossover (smallest margin magnitude), not always the
  largest one, when there are several.
- `AxiomSharp.Optimization`: `BarrierMethod` no longer runs practically for ever on an unbounded problem; the constrained
  iterative methods stop when the iterates diverge, and the barrier, penalty and augmented Lagrangian methods report
  `Converged = false` instead of success when there is no minimiser.
- `AxiomSharp.Optimization`: `LagrangeMultipliers` removes linearly dependent polynomial equalities (multiplier 0, not
  unique) instead of failing, and reports inconsistent ones as infeasible.
- Calculus: a definite integral without a closed form evaluated to `0` (for example `Exp(-x*x - y*y)` integrated over
  $[0,1]^2$ one variable after the other), because the limits could not be put into the unevaluated antiderivative and
  $F - F$ cancelled. It now stays unevaluated and `Evaluate` throws `NotSupportedException`; substituting a value into an
  `IndefiniteIntegral` no longer returns the integral unchanged, and `IntegralExpression.Evaluate` throws instead of returning `0`.
- Calculus: `Taylor` threw `DivideByZeroException` at a removable singularity such as $\sin x / x$ or $x/(e^x-1)$ at $0$.
- Calculus: Cauchy-Euler equations such as $x^2y'' - 2y = 0$ were reported as unsolved.
- Calculus: limits such as $x\sin(1/x)$ and $x(e^{1/x} - 1)$ at infinity or $(\sin x/x)^{1/x^2}$ at $0$ did not terminate.

## [0.1.0-alpha.14] - 2026-12-24

### Added

- `AxiomSharp.Combinatorics`: `FiniteSums.ClosedForm` sums rational functions with integer or half-integer poles through
  harmonic numbers (functions `harmonic`, `harmonic2`, ...), including shifts beyond the range of Gosper's search.
- `AxiomSharp.Combinatorics`: `FiniteSums.ClosedForm` finds closed forms of definite binomial sums
  $\sum p(k)\binom nk x^k y^{n-k}$ (also with $1/(k+1)$) and $\sum p(k)\binom nk^2$.
- `AxiomSharp.Combinatorics`: `FiniteSums.ClosedForm` also sums $p(k)\binom{n+k}{k}$, $\binom{n+k}{k}2^{-k}$,
  $(-1)^k\binom nk^2$, binomial sums with weights $1/((k+a)(k+b)\cdots)$ for distinct $1 \le a, b \le 10$, and
  $\binom nk^2$ or $\binom{n+k}{k}$ with a weight $p(k)/(k+1)$.
- `AxiomSharp.Optimization`: `ConstrainedOptimization.BarrierMethod` accepts linear equality constraints: they are
  eliminated exactly, hold exactly at every iterate and get their multipliers.

### Fixed

- `AxiomSharp.Optimization`: `ConstrainedOptimization.LagrangeMultipliers` missed KKT points that Newton's method did not
  reach from the start point (also reporting "not converged" or a maximiser). Small polynomial problems (degree and number
  of variables at most 4) are now solved exactly: all real KKT points are compared, the result is exact, also with
  irrational coordinates, and the start point is not used.

### Changed

- `AxiomSharp.Optimization`: `NewtonsMethod` is damped (backtracking on the gradient norm, or on the objective where the
  Hessian is positive definite) and uses a regularised step where the Hessian is singular, so it no longer diverges from
  poor starts or stops at the first singular Hessian.
- `AxiomSharp.NumericalAnalysis`: `Error` of the trapezoid, midpoint and Simpson rules is now a Richardson estimate of the
  error (before: the step-size factor of the error term). Where the nodes cannot be reused this costs extra function
  evaluations, counted in `FunctionEvaluations`.

## [0.1.0-alpha.13] - 2026-12-24

### Added

- `AxiomSharp.Calculus`: `BoundaryValueProblems.Frobenius`, `FrobeniusSecondSolution` and `FrobeniusRadical` accept rational
  functions $p$, $q$ that are finite at $0$ (before: polynomials only).
- `AxiomSharp.Combinatorics`: `FiniteProducts.ClosedForm` finds closed forms of finite products (rational factors with
  rational zeros and poles, constant^polynomial factors), and `InfiniteProducts.Evaluate` decides the convergence of
  infinite products of rational functions with exact values through gamma quotients.

### Changed

- `FiniteSums.ClosedForm` (Gosper cases) and `SeriesAnalysis.Sum` (rational series with denominators of high degree) are
  faster by orders of magnitude on large inputs, with the same results.

## [0.1.0-alpha.12] - 2026-12-24

### Added

- `AxiomSharp.Combinatorics`: `FiniteSums.ClosedForm` finds closed forms of finite sums with a symbolic upper bound
  (Faulhaber, polynomials times $q^k$, Gosper's algorithm for quotients and factorials).
- `AxiomSharp.NumericalAnalysis`: `RootFinding.MullerComplex` takes non-polynomial expressions (elementary functions and $\psi$
  in complex arithmetic, principal branches) instead of throwing `ArgumentException`.
- `AxiomSharp.Calculus`: `SeriesAnalysis.Sum` sums rational series whose Hurwitz zeta values have no form in $\zeta(m)$, such as
  $\sum 1/(3n+1)^2$, as polygamma sums over the poles instead of returning `null`.
- `AxiomSharp.LinearAlgebra`: `Matrix.ComputeRank()` (the rank as `int`), `Matrix.Eigenvalues()` and
  `Matrix.CharacteristicPolynomial()`; `Matrix<Expression>` gets `ComputeRank()` and `Eigenvalues()`.
- `AxiomSharp.Optimization`: `LagrangeMultipliers` accepts inequality constraints (KKT conditions over all active sets, at most 10
  inequalities) instead of throwing.
- `AxiomSharp.Core`: `TypstReader` evaluates integer `+ - *`, `and`, `or`, `not` and parentheses in `#if` conditions and computed
  `#let` constants.
- Documentation: tutorials for new users on solving equations, calculus, linear algebra, and control and signals.

## [0.1.0-alpha.11] - 2026-12-23

### Fixed

- `AxiomSharp.Core`, `.Calculus`: long products (`Differentiate`, `Tidy`) and deeply nested functions (`Simplify`, LaTeX and Typst
  output) no longer overflow a 1 MB thread stack; `Expression.Parse` throws a `FormatException` for text nested more than 400 levels deep
  instead of crashing.
- `AxiomSharp.Calculus`: the steps of `ResidueCalculus.RealIntegral` no longer repeat gcd and factorisation blocks, and the list of poles is
  typeset as `$...$`.

### Changed

- `AxiomSharp.Core`, `.LinearAlgebra`: `Expand` of powers and products is about 15 times faster, and determinants and characteristic
  polynomials of numeric `Matrix<Expression>` from 5x5 on are computed on rationals (20x20: seconds to milliseconds); same results.

### Added

- `AxiomSharp.Logic`: `KarnaughMap.ToTypst()` writes the map as Typst tables with Gray-code labels, group letters and a legend of the terms.

## [0.1.0-alpha.10] - 2026-12-23

### Added

- `AxiomSharp.Control`: `TransferMatrix.SmithMcMillan()` gives the exact Smith-McMillan form of a MIMO transfer matrix with its
  poles, transmission zeros and McMillan degree.
- `AxiomSharp.SignalProcessing`: `Multirate.Decimate` and `Interpolate` can compensate the filter delay (`compensateDelay`).

### Changed

- `AxiomSharp.Core`: `PolyMath.Gcd` over $\mathbb{Q}$ runs on integer coefficients with a modular coprimality test; same monic result,
  several to hundreds of times faster (degree 8 and above).
- `AxiomSharp.Core`: `Expression.Substitute` no longer collects the variables of every subtree; same result, about 7 times faster or more
  with over 90 % less allocation.

### Fixed

- `AxiomSharp.Core`, `.Calculus`: long sums (a few thousand terms) no longer overflow a 1 MB thread stack in `Simplify`,
  `Differentiate`, `Compile`, LaTeX/Typst/MathML output, equality and hashing; nested fences in Typst output are no longer exponential.
- `AxiomSharp.SignalProcessing`: delay compensation in `Multirate.Decimate` and `Interpolate` accepts symmetric FIR filters whose end
  taps are zero.
- `AxiomSharp.NumberTheory`: `ModularArithmetic.DiscreteLog` with a small order bound below the true order returns `null` instead of a
  solution above the bound.
- `AxiomSharp.AlgebraicStructures`: `SetConstructions.Pushout` no longer overflows the stack for long chains of identifications, and
  `UniversalMorphism` of `SetConstructions.Limit` throws `ArgumentException` for morphisms that are no cone.
- `AxiomSharp.Core`: `LatexReader` stops a recursive macro whose replacement grows with every step instead of running out of memory.
- `AxiomSharp.Logic`: `KarnaughMap.ToLatex` names the groups beyond the 26th `AA`, `AB`, ... instead of using punctuation characters that
  break the formula.

## [0.1.0-alpha.9] - 2026-12-23

### Added

- `AxiomSharp.SignalProcessing`: elliptic band-pass and band-stop filters (`EllipticFilter.BandPassAt`, `BandStopAt`,
  `BandPassOrder`, `BandStopOrder`).
- `AxiomSharp.SignalProcessing`: `Multirate.Resample` can compensate the delay of symmetric odd-length taps (`compensateDelay`).
- `AxiomSharp.Calculus`: `BoundaryValueProblems.HeatEquation` and `WaveEquation` with Robin ends accept a time-independent source
  term `q(x)`.
- `AxiomSharp.Control`: `Lqr.TwoByTwo` also returns the exact Riccati solution as `ExactLqrResult.RiccatiMatrix`.
- `AxiomSharp.Logic`: `KarnaughMap` draws maps of 7 and 8 variables (8 or 16 Gray-ordered layers; `MaxVariables` is 8).

### Fixed

- `AxiomSharp.Control`: `Routh.Analyze` no longer throws `NotSupportedException` when a second zero pivot or an all-zero row follows the
  epsilon rule; the roots are then counted exactly with a Cauchy index (`RouthResult.UsedCauchyIndex`). The same count fixes wrong
  axis and left half plane numbers when the epsilon rule met roots in pairs `r, -r` (e.g. `s(s^2+1)(s^3+1)`).
- `AxiomSharp.Core`: `LatexReader` expands `\let` definitions.
- `AxiomSharp.Core`: `EquationSolver.SolveSystem` applies the domains and guards of the unknowns; a tuple with a disallowed
  value is discarded and reported in `Discarded`.
- `AxiomSharp.AlgebraicStructures`: `SetConstructions.Pushout` and `SetConstructions.Limit` construct pushouts and limits of finite
  diagrams of finite sets (`Pushout<,>`, `Limit<,>`, `CompatibleFamily`).
- `AxiomSharp.Algorithms`: every `DistributionSort` method, and `Radix` with items, sorts `Int128` and `UInt128`.

## [0.1.0-alpha.8] - 2026-12-23

### Added

- `AxiomSharp.Calculus`: `BoundaryValueProblems.HeatEquation` and `WaveEquation` with Dirichlet/Neumann ends accept a
  time-independent source term `q(x)`.
- `AxiomSharp.LinearAlgebra`: `Matrix<Rational>.Cholesky()` returns the exact factor $L$ with $A = LL^{\mathsf T}$, square roots kept
  symbolic.

### Fixed

- `AxiomSharp.NumberTheory`: `DiscreteLog` accepts an order bound above 2^32 that is not a multiple of the order and returns the least
  solution up to that bound instead of throwing.

## [0.1.0-alpha.7] - 2026-12-23

### Changed

- `AxiomSharp.Logic`: `QuineMcCluskey` lists every minimal cover in `MinimalCovers` also for more than 62 candidate implicants or a
  Petrick product above 200000 terms (exact branch and bound, second pass for ties; the optimum stays first).

### Added

- `AxiomSharp.SignalProcessing`: `EllipticFilter` (Cauer) low-pass and high-pass filters, `LowPassAt` and `HighPassAt` with passband ripple, stopband attenuation and two edges, plus `Order` and `MaxOrder` 8; equiripple in both bands, poles and zeros from the Jacobi functions with the nome series.
- `AxiomSharp.Control`: `DiscreteTransferFunction.Delay(d)` adds a pure delay of $d$ sampling periods, $z^{-d}H(z)=N(z)/(z^dD(z))$, exactly.
- `Lqr.DiscreteScalar(a, b, q, r)`: exact solution of the scalar discrete LQR problem (the Riccati quadratic in closed form, gain and closed-loop pole).
- `AxiomSharp.SignalProcessing`: `ChebyshevII.BandPassAt` and `ChebyshevII.BandStopAt` (order $2N$ band designs from the Chebyshev II low-pass
  prototype with its finite zeros; the edges are the stopband edges).
- `AxiomSharp.Algorithms`: `NetworkSort` sorts `Int128` and `UInt128` (two stable network passes over the 64-bit halves) and takes an `IComparer<T>` for any type
  (`Sort`, `SortDescending`, `ArgSort`, `Smallest`, `Largest`; a scalar network, stable for `ArgSort`). `DistributionSort.Radix` sorts `Int128` and `UInt128`.

### Changed

- `AxiomSharp.LinearAlgebra`: the exact `QR` over $\mathrm{GF}(p)$ is pinned for dependent columns (a zero column of $Q$, no error); the documented
  limitation now names only the isotropic-pivot case.

## [0.1.0-alpha.6] - 2026-12-22

### Added

- `AxiomSharp.SignalProcessing`: `BiorthogonalWavelets.Cdf53Forward` and `Cdf53Inverse` (one level of the biorthogonal CDF 5/3 lifting transform,
  exact over the rationals, periodic boundaries); `AdaptiveFilter.Rls` (recursive least squares, at most 64 taps); `Butterworth.BandPassAt`,
  `Butterworth.BandStopAt`, `ChebyshevI.BandPassAt` and `ChebyshevI.BandStopAt` (order $2N$ band designs from the low-pass prototype).
- `ConstrainedOptimization.IsSecondOrderSufficient`: exact test of the second-order sufficient condition (positive definite reduced Lagrangian Hessian
  on the tangent space) at a point of the equality-constrained problem.
- `ProvePrime` also proves primality from a factored part of $n + 1$ (Morrison's Lucas-sequence theorem, method
  `PrimalityProofMethod.Morrison`, parameters in the new `PrimalityCertificate.Lucas`). `Verify()` checks all Lucas
  conditions and rejects a Morrison certificate without them; the $n - 1$ method is still tried first.
- `Vector` accepts seven-component tuples (`Vector v = (1, 2, 3, 4, 5, 6, 7);`).
- `Dft.Exact` and `Dft.InverseExact` accept lengths up to 24 (was 8): roots of unity of any order are cyclotomic numbers.
- `BarrierMethod` accepts a start point that is not strictly feasible: a phase I finds the interior point (or throws
  `ArgumentException` when the inequalities have none).
- `Fft` accepts any length up to $2^{18}$ (Bluestein's method; `Fft.MaxArbitraryLength`). `Hilbert.AnalyticSignal` and the periodogram
  and Welch estimators of `SpectralEstimation` therefore accept any length as well.
- `AxiomSharp.SignalProcessing`: `ChebyshevI` and `ChebyshevII` low- and high-pass designs (bilinear transform, ripple and stopband attenuation in dB,
  order up to 8, consistent with `Butterworth`), `Multirate` (exact downsampling, upsampling, decimation, interpolation and polyphase rational
  resampling), `SpectralEstimation` (periodogram and Welch power spectral density with the FFT), `Wavelets` (orthogonal Haar and Daubechies-4 transform
  with inverse and multi-level decomposition, periodic boundaries) and `AdaptiveFilter` (LMS and normalised LMS).
- `SolverOptions` with `RecordSteps`, and `Problem.Solve(SolverOptions)`: `RecordSteps = false` skips the worked steps in the unified
  solver; solutions, status and discarded points are unchanged. Measured 20 to 30 percent less time on small problems.
- `AxiomSharp.Control`: `StateSpace.PlacePoles` places the poles of a model with several inputs exactly, by a reduction to one input (the closed-loop
  polynomial is verified); `StateSpace.ZeroOrderHoldSymbolic` gives the exact zero-order hold of a model whose $A$ is diagonalisable over the rationals,
  with symbolic exponentials (`SymbolicZeroOrderHold`); `TransferMatrix.SingularValuesAt` and `SingularValueResponse` give the singular values of
  $G(j\omega)$ over frequency (`SingularValueData`); `DiscreteTransferFunction.FrequencyResponseAt` evaluates $G(e^{j\omega T_s})$.
- `AxiomSharp.AlgebraicStructures.CategoryTheory`: `Pullback` (fibre product, pairing delegate) and `Equalizer` (factorization delegate) implement `ILimit`.
- `Calculus`: integrals $\int e^{rx}(A + B\sqrt{q})\,dx$ with rational $r \ne 0$, $A, B \in \mathbb{Q}(x)$ and linear $q$ are decided
  (`RischIntegration`, the verdict is `NotElementary` for $\int\sqrt x\,e^x\,dx$ and $\int\frac{e^x}{\sqrt{x+1}}\,dx$, which were `Undecided`);
  elementary results are checked by differentiation as before.

### Changed

- `AdaptiveFilter.Lms` and `Nlms` throw `InvalidOperationException` when the iteration diverges (the error becomes infinite) instead of returning infinite weights.
- `Half` is documented as a supported type of the generic `Cholesky`, `Svd` and `ConditionNumber` (it satisfies `IFloatingPointIeee754<T>`); the docs said `double`/`float` only.
- `StateSpace.PlaceObserver` accepts several outputs, through the same reduction applied to the dual model.
- `AxiomSharp.Units`, `AxiomSharp.Calculus` and `AxiomSharp.Physics` are marked `IsAotCompatible` and `IsTrimmable`.
  `Quantity<T>` converts to and from `Rational` by type tests on the built-in number types (`double`, `float`, `decimal`,
  `Half`, the integer types, `Int128`, `UInt128`, `BigInteger`, `Rational`, `Rational<int|long|BigInteger>`, `Real`) instead of reflection. Other `INumber<T>`
  implementations convert integer values only, through reflection where dynamic code is available (not under NativeAOT).

### Fixed

- `InequalitySolver` no longer returns an empty solution for a polynomial whose two irrational roots lie closer than $10^{-45}$
  (e.g. the roots $10^{50}$ and $\sqrt{10^{100}+1}$): `RealOrder` orders such endpoints through `Real`.
- Typed quantities of integer number types (for example `Length<int>`) convert every unit whose factor the type can hold; a unit
  whose factor is fractional (such as centimeter) throws `ArgumentException` only when it is used, instead of on any conversion.
- The XML documentation of `Lqr.Discrete` lists all parameters and states the iteration cap correctly.
- `Graph.AddEdge` is faster again after the edge index and in-degree counter were added: 20k undirected edges take 2.9 ms
  (was 4.5 ms; 3.6 ms before the index), and `HasEdge` and `GetInDegree` keep their O(1) cost.
- `JavaScriptTranslator.StringLiteral` uses source-generated JSON metadata instead of reflection; the output is unchanged.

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

[Unreleased]: https://github.com/theolymp/AxiomSharp/compare/v0.1.0-alpha.51...HEAD
[0.1.0-alpha.51]: https://github.com/theolymp/AxiomSharp/compare/v0.1.0-alpha.50...v0.1.0-alpha.51
[0.1.0-alpha.50]: https://github.com/theolymp/AxiomSharp/compare/v0.1.0-alpha.49...v0.1.0-alpha.50
[0.1.0-alpha.49]: https://github.com/theolymp/AxiomSharp/compare/v0.1.0-alpha.48...v0.1.0-alpha.49
[0.1.0-alpha.48]: https://github.com/theolymp/AxiomSharp/compare/v0.1.0-alpha.47...v0.1.0-alpha.48
[0.1.0-alpha.47]: https://github.com/theolymp/AxiomSharp/compare/v0.1.0-alpha.46...v0.1.0-alpha.47
[0.1.0-alpha.46]: https://github.com/theolymp/AxiomSharp/compare/v0.1.0-alpha.45...v0.1.0-alpha.46
[0.1.0-alpha.45]: https://github.com/theolymp/AxiomSharp/compare/v0.1.0-alpha.44...v0.1.0-alpha.45
[0.1.0-alpha.44]: https://github.com/theolymp/AxiomSharp/compare/v0.1.0-alpha.43...v0.1.0-alpha.44
[0.1.0-alpha.43]: https://github.com/theolymp/AxiomSharp/compare/v0.1.0-alpha.42...v0.1.0-alpha.43
[0.1.0-alpha.42]: https://github.com/theolymp/AxiomSharp/compare/v0.1.0-alpha.41...v0.1.0-alpha.42
[0.1.0-alpha.41]: https://github.com/theolymp/AxiomSharp/compare/v0.1.0-alpha.40...v0.1.0-alpha.41
[0.1.0-alpha.40]: https://github.com/theolymp/AxiomSharp/compare/v0.1.0-alpha.39...v0.1.0-alpha.40
[0.1.0-alpha.39]: https://github.com/theolymp/AxiomSharp/compare/v0.1.0-alpha.38...v0.1.0-alpha.39
[0.1.0-alpha.38]: https://github.com/theolymp/AxiomSharp/compare/v0.1.0-alpha.37...v0.1.0-alpha.38
[0.1.0-alpha.37]: https://github.com/theolymp/AxiomSharp/compare/v0.1.0-alpha.36...v0.1.0-alpha.37
[0.1.0-alpha.36]: https://github.com/theolymp/AxiomSharp/compare/v0.1.0-alpha.35...v0.1.0-alpha.36
[0.1.0-alpha.35]: https://github.com/theolymp/AxiomSharp/compare/v0.1.0-alpha.34...v0.1.0-alpha.35
[0.1.0-alpha.34]: https://github.com/theolymp/AxiomSharp/compare/v0.1.0-alpha.33...v0.1.0-alpha.34
[0.1.0-alpha.33]: https://github.com/theolymp/AxiomSharp/compare/v0.1.0-alpha.32...v0.1.0-alpha.33
[0.1.0-alpha.32]: https://github.com/theolymp/AxiomSharp/compare/v0.1.0-alpha.31...v0.1.0-alpha.32
[0.1.0-alpha.31]: https://github.com/theolymp/AxiomSharp/compare/v0.1.0-alpha.30...v0.1.0-alpha.31
[0.1.0-alpha.30]: https://github.com/theolymp/AxiomSharp/compare/v0.1.0-alpha.29...v0.1.0-alpha.30
[0.1.0-alpha.29]: https://github.com/theolymp/AxiomSharp/compare/v0.1.0-alpha.28...v0.1.0-alpha.29
[0.1.0-alpha.28]: https://github.com/theolymp/AxiomSharp/compare/v0.1.0-alpha.27...v0.1.0-alpha.28
[0.1.0-alpha.27]: https://github.com/theolymp/AxiomSharp/compare/v0.1.0-alpha.26...v0.1.0-alpha.27
[0.1.0-alpha.26]: https://github.com/theolymp/AxiomSharp/compare/v0.1.0-alpha.25...v0.1.0-alpha.26
[0.1.0-alpha.25]: https://github.com/theolymp/AxiomSharp/compare/v0.1.0-alpha.24...v0.1.0-alpha.25
[0.1.0-alpha.24]: https://github.com/theolymp/AxiomSharp/compare/v0.1.0-alpha.23...v0.1.0-alpha.24
[0.1.0-alpha.23]: https://github.com/theolymp/AxiomSharp/compare/v0.1.0-alpha.22...v0.1.0-alpha.23
[0.1.0-alpha.22]: https://github.com/theolymp/AxiomSharp/compare/v0.1.0-alpha.21...v0.1.0-alpha.22
[0.1.0-alpha.21]: https://github.com/theolymp/AxiomSharp/compare/v0.1.0-alpha.20...v0.1.0-alpha.21
[0.1.0-alpha.20]: https://github.com/theolymp/AxiomSharp/compare/v0.1.0-alpha.19...v0.1.0-alpha.20
[0.1.0-alpha.19]: https://github.com/theolymp/AxiomSharp/compare/v0.1.0-alpha.18...v0.1.0-alpha.19
[0.1.0-alpha.18]: https://github.com/theolymp/AxiomSharp/compare/v0.1.0-alpha.17...v0.1.0-alpha.18
[0.1.0-alpha.17]: https://github.com/theolymp/AxiomSharp/compare/v0.1.0-alpha.16...v0.1.0-alpha.17
[0.1.0-alpha.16]: https://github.com/theolymp/AxiomSharp/compare/v0.1.0-alpha.15...v0.1.0-alpha.16
[0.1.0-alpha.15]: https://github.com/theolymp/AxiomSharp/compare/v0.1.0-alpha.14...v0.1.0-alpha.15
[0.1.0-alpha.14]: https://github.com/theolymp/AxiomSharp/compare/v0.1.0-alpha.13...v0.1.0-alpha.14
[0.1.0-alpha.13]: https://github.com/theolymp/AxiomSharp/compare/v0.1.0-alpha.12...v0.1.0-alpha.13
[0.1.0-alpha.12]: https://github.com/theolymp/AxiomSharp/compare/v0.1.0-alpha.11...v0.1.0-alpha.12
[0.1.0-alpha.11]: https://github.com/theolymp/AxiomSharp/compare/v0.1.0-alpha.10...v0.1.0-alpha.11
[0.1.0-alpha.10]: https://github.com/theolymp/AxiomSharp/compare/v0.1.0-alpha.9...v0.1.0-alpha.10
[0.1.0-alpha.9]: https://github.com/theolymp/AxiomSharp/compare/v0.1.0-alpha.8...v0.1.0-alpha.9
[0.1.0-alpha.8]: https://github.com/theolymp/AxiomSharp/compare/v0.1.0-alpha.7...v0.1.0-alpha.8
[0.1.0-alpha.7]: https://github.com/theolymp/AxiomSharp/compare/v0.1.0-alpha.6...v0.1.0-alpha.7
[0.1.0-alpha.6]: https://github.com/theolymp/AxiomSharp/compare/v0.1.0-alpha.5...v0.1.0-alpha.6
[0.1.0-alpha.5]: https://github.com/theolymp/AxiomSharp/compare/v0.1.0-alpha.4...v0.1.0-alpha.5
[0.1.0-alpha.4]: https://github.com/theolymp/AxiomSharp/compare/v0.1.0-alpha.3...v0.1.0-alpha.4
[0.1.0-alpha.3]: https://github.com/theolymp/AxiomSharp/releases/tag/v0.1.0-alpha.3
