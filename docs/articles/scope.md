# Mathematical Scope

This page lists the topics that AxiomSharp covers, ordered by its modules. A topic that several modules share stands at the module that does most
of the work; the links lead to the details.

Status legend:

* ✅ implemented: the topic is available and the known tests pass.
* ⚠️ partial: only special cases exist, or the module has documented bugs (see the
  *Limitations and known issues* section of the linked module page).
* ❌ missing: no implementation.

The status was derived from the sources and from the limitation lists of the module pages, so it is deliberately
conservative: a topic with a known wrong result is marked ⚠️ even though the type exists.

## Core

| Topic | Status | Module / type |
|---|---|---|
| Fixed-point numbers | ✅ | [Core](../modules/core.md): `FixedPoint32/64/128`; multiplication and division truncate by definition |
| Exact rational numbers, integer powers | ✅ | [Core](../modules/core.md): `Rational`, `RationalMath` |
| Exact real numbers (surd algebra, $\pi$, $e$, arbitrary precision) | ✅ | [Core](../modules/core.md): `Real` (exact $\sqrt2\cdot\sqrt2=2$, digits on demand, `Expression.ToReal()`) |
| Roots and non-integer powers | ✅ | [Core](../modules/core.md): `RationalMath`, exact for perfect powers, otherwise to `EvaluationContext.Digits` |
| Logarithms and exponentials | ✅ | [Core](../modules/core.md): `RationalMath.Ln/Exp`, `FunctionExpression` evaluated to `EvaluationContext.Digits` |
| Fast floating-point evaluation of expressions | ✅ | [Core](../modules/core.md): `Compile<T>` for `double`, `float`, `Half`, block and planar calls; also gamma, error and Bessel functions of integer order ([Compiled functions](compiled-functions.md)) |
| Complex numbers (rational components) | ✅ | [Core](../modules/core.md): generic `ComplexOf<T>` (`ComplexOf<Rational>` = exact Gaussian rationals with `Exp/Log/Sqrt/...`) (Gaussian rationals, `Real`, `double`; matrices over them); exact field operations, magnitude and argument through `RationalMath` |
| Linear, quadratic, cubic and quartic equations | ✅ | [Core](../modules/core.md): `EquationSolver` (solution formulas, Cardano, Ferrari, rational roots, exponential, logarithmic and trigonometric equations by inverse functions, real Lambert $W$ forms, worked steps) |
| General polynomial equations | ✅ | [Core](../modules/core.md): `PolynomialRoots` – exact factorisation over $\mathbb{Q}$, exact roots in $\mathbb{Q}(\sqrt d, i)$, exact `RootOf` for irreducible factors of degree $\ge 5$ in `EquationSolver`, guaranteed error bounds for the numerical values |
| Inequalities | ✅ | [Core](../modules/core.md#inequalities): `InequalitySolver`, `IntervalSet` – polynomial, rational, absolute-value and square-root inequalities, systems; exact endpoints, steps |
| Elementary functions (polynomial, rational, exponential, logarithmic, trigonometric, hyperbolic) | ✅ | [Core](../modules/core.md): symbolic and evaluable through the function registry; [Calculus](../modules/calculus.md) |

## NumberSystems.Conversion

| Topic | Status | Module / type |
|---|---|---|
| Positional number systems (bases 2 to 36), BCD | ✅ | [NumberSystems.Conversion](../modules/number-systems-conversion.md): `PolyadicNumber` (exact `Rational` value, sign, exact or rounded base change), `BCDNumber` (signed, fractional, packed decimal) |
| Roman numerals, floating-point machine numbers | ✅ | [NumberSystems.Conversion](../modules/number-systems-conversion.md): `RomanNumeral` (with bar notation up to 3 999 999), `FloatFormat`/`MachineNumber` (IEEE 754 binary formats, special values, correctly rounded arithmetic, `Sqrt`, fused multiply-add, rounding modes), `DecimalFloatFormat`/`DecimalMachineNumber` (decimal32/64/128, BID and DPD encodings, cohorts and preferred exponents, binary-decimal conversion) |

## Logic

| Topic | Status | Module / type |
|---|---|---|
| Propositional logic: connectives, truth tables, tautology, equivalence | ✅ | [Logic](../modules/logic.md): `BooleanExpression`, `PropositionalLogic`; truth tables with a defined row order and per-row steps |
| Boolean algebra laws, normal forms (DNF, CNF), minimization | ✅ | [Logic](../modules/logic.md): `BooleanNormalForms` (NNF/DNF/CNF by rewriting with steps), `QuineMcCluskey` (minimal DNF/CNF, don't cares), `KarnaughMap` (KV diagrams of 1–8 variables, groups, minimal DNF/CNF), `BooleanAlgebra` (canonical forms) |
| Predicate logic with quantifiers $\forall$, $\exists$ | ✅ | [Logic](../modules/logic.md): `Interpretation<T>` evaluation over finite structures, `PredicateLogic` (substitution, NNF, miniscoping, prenex normal form, Skolemisation with minimal arity), `Resolution` (clause form, unification, refutation proofs of validity, built-in equality by ordered paramodulation and demodulation with the Knuth–Bendix ordering) |

## Sets

| Topic | Status | Module / type |
|---|---|---|
| Set operations, laws of set algebra, power set, Cartesian product | ✅ | [Sets](../modules/sets.md): `SetExpression`, `SetRewriter` (laws, explicit sets, steps), `SetAlgebra` |
| Relations, intervals | ✅ | [Sets](../modules/sets.md): `RelationAlgebra`, `IntervalAlgebra.Interval` (union, intersection, difference) |
| Fuzzy sets | ✅ | [Sets](../modules/sets.md): `FuzzySet<T>` with t-norms, t-conorms and $\alpha$-cuts |

## AlgebraicStructures

| Topic | Status | Module / type |
|---|---|---|
| Algebraic structures: groups, rings, fields | ✅ | [AlgebraicStructures](../modules/algebraic-structures.md): `PolynomialRing<T>`, factorisation over $\mathbb{Z}_p$, $\mathbb{Q}$ (Zassenhaus with LLL/van Hoeij recombination) and number fields (Trager), multivariate gcd and factorisation (Hensel lifting), ideals and Gröbner bases (Buchberger, F4; membership, elimination, exact solving with algebraic solutions), `GaloisField` (Conway polynomials), permutation groups (Schreier–Sims) and Cayley-table groups, cosets, quotients, $\mathbb{Z}_n$ |
| Tensor, Lie and category theory | ✅ | [AlgebraicStructures](../modules/algebraic-structures.md): index notation, Levi-Civita, metric raising/lowering, Lie exp/log exact or with proven bound (log far from $I$ by inverse scaling and squaring), tensor algebra normal form, typed categories, monads and adjunctions on finite data |
| Error-correcting codes | ✅ | [AlgebraicStructures](../modules/algebraic-structures.md): linear, cyclic, BCH and Reed-Solomon codes over finite fields with decoding of errors and erasures, code bounds, CRCs |

## Geometry

| Topic | Status | Module / type |
|---|---|---|
| Plane figures: triangle, circle, polygons, quadrilaterals | ✅ | [Geometry](../modules/geometry.md): `Triangle`, `Circle`, `Polygon`; roots and $\pi$ evaluate exactly or to the context accuracy |
| Solids: volume and surface area | ✅ | [Geometry](../modules/geometry.md): `Solids` (cube, cuboid, prism, pyramid, frustums, cylinder, cone, sphere, cap, segment, sector, torus) |
| Plane trigonometry | ✅ | [Geometry](../modules/geometry.md): `Trigonometry`; see also [Functions](../modules/advanced-functions.md) |
| Spherical trigonometry | ✅ | [Geometry](../modules/geometry.md): `SphericalTrigonometry` (cosine laws, law of sines, excess, area, great-circle distance) |
| Conic sections (circle, ellipse, parabola, hyperbola) | ✅ | [Geometry](../modules/geometry.md): `ConicSections` (exact `Contains`, degenerate classification) |
| Quadric surfaces | ✅ | [Geometry](../modules/geometry.md): `GeneralConic`, `GeneralQuadric` – exact classification by invariants, principal-axis form (exact also for irrational eigenvalues, in $\mathbb{Q}(\sqrt d)$ or $\mathbb{Q}(\theta)$), foci, directrices, asymptotes, tangents |
| Computational geometry | ✅ | [Geometry](../modules/geometry.md): `ConvexHull` (plane and space), `PolygonGeometry`, `PolygonBoolean`, Delaunay triangulation and Voronoi diagram, proximity queries, `CircleGeometry`, Bézier and B-spline curves |
| Coordinate transformations | ✅ | [Geometry](../modules/geometry.md): `CoordinateTransform3D` (rotation, translation, polar, cylindrical, spherical) |

## LinearAlgebra

| Topic | Status | Module / type |
|---|---|---|
| Systems of linear equations | ✅ | [LinearAlgebra](../modules/linear-algebra.md): `LinearSystems` – Rouché–Capelli ranks, general solution, Cramer, least squares, elimination tableau as steps; `ParametricLinearSystems` case analysis in one parameter, `ParametricLinearAlgebra` (Gröbner bases) in several |
| Matrix arithmetic, transpose, trace | ✅ | [LinearAlgebra](../modules/linear-algebra.md): `Matrix`, `MatrixOperations`; generic `Matrix<T>` over any ring (`int`, `Integer`, `Rational`, `double`, `GF<P>`) |
| Determinant and inverse | ✅ | [LinearAlgebra](../modules/linear-algebra.md): `Matrix`, `LinearSystems` (Laplace expansion, division-free Berkowitz for symbolic n ≥ 5, Gauss-Jordan with steps); generic `Matrix<T>`: exact Gauss-Jordan over fields (`Rational`, `GF<P>`), Bareiss for integer types, pivoting for `double` |
| Rank | ✅ | [LinearAlgebra](../modules/linear-algebra.md): `Matrix.Rank`, `Decompositions.Rank` (exact elimination) |
| Linear systems (Gaussian elimination, LU) | ✅ | [LinearAlgebra](../modules/linear-algebra.md): `LinearSystems.Solve/RowReduce` with steps, `Decompositions.LU` with row exchanges; generic `Matrix<T>.LU()` ($PA=LU$, exact over `Rational`/`GF<P>`) |
| Eigenvalues and eigenvectors | ✅ | [LinearAlgebra](../modules/linear-algebra.md): `Spectral` – exact over $\mathbb{Q}(\sqrt d, i)$, roots of other irreducible factors exact in $\mathbb{Q}(\theta)$ (closed form for cubics) with guaranteed bounds; multiplicities, diagonalisation, spectral theorem, principal axes, definiteness; generic `Matrix<Rational>.Eigen()` (rational eigenvalues/eigenvectors, the others via `NonRationalEigenvalues()`), Berkowitz `CharacteristicPolynomial()`, Jacobi `SymmetricEigen()` |
| QR, Cholesky | ✅ | [LinearAlgebra](../modules/linear-algebra.md): `Decompositions` (exact Gram-Schmidt, roots symbolic); generic `Matrix<T>.QR()` (unnormalised exact, Householder for `double`), exact `Ldlt()` and `Cholesky()`, numeric `Cholesky()` |
| Singular value decomposition, Jordan form | ✅ | [LinearAlgebra](../modules/linear-algebra.md): full SVD, pseudo-inverse, `Spectral.Jordan`, `MatrixFunctions.Exp` ($e^{At}$); generic `Matrix<double>.SVD()` (one-sided Jacobi), `Matrix<Rational>.SquaredSingularValues()` |
| Scalar, cross and triple products | ✅ | [LinearAlgebra](../modules/linear-algebra.md): `Vector`; [Geometry](../modules/geometry.md): `Vector3D` |
| Lines and planes in space | ✅ | [LinearAlgebra](../modules/linear-algebra.md): `VectorGeometry`; [Geometry](../modules/geometry.md): `Line3D`, `Plane3D` (exact predicates and intersections) |

## AdvancedFunctions

| Topic | Status | Module / type |
|---|---|---|
| Gamma, beta, error function, Bessel, elliptic, zeta | ✅ | [AdvancedFunctions](../modules/advanced-functions.md): `SpecialFunctions` (double/complex), `RationalSpecialFunctions` (any precision), registered for `Expression.Evaluate`; Bessel of real order (Hankel expansion for large $x$) and of complex order and argument, ${}_2F_1$ continued to the whole plane, ${}_1F_1$ and ${}_2F_1$ in any precision for real arguments |
| Orthogonal polynomials (Legendre, Hermite, Laguerre, Chebyshev) | ✅ | [AdvancedFunctions](../modules/advanced-functions.md) |

## Formulas

| Topic | Status | Module / type |
|---|---|---|
| Definite integrals | ✅ | [Formulas](../modules/formulas.md): `DefiniteIntegral` (rejects poles of polynomial denominators); [Calculus](../modules/calculus.md): `DefiniteIntegral` |

## Calculus

| Topic | Status | Module / type |
|---|---|---|
| Function properties (domain, zeros, poles, symmetry) | ✅ | [Calculus](../modules/calculus.md): `CurveAnalysis.AnalyzeFunction` – domain, zeros, poles, symmetry, monotonicity, extrema, inflection points, asymptotes |
| Limits | ✅ | [Calculus](../modules/calculus.md): `Limits` (cancellation, L'Hôpital, poles, $x\to\pm\infty$), `Sequences.ComputeLimit` |
| Complex functions, residues | ✅ | [Calculus](../modules/calculus.md): `ResidueCalculus` (exact residues, also at roots of irreducible cubics; contour and real integrals, also for quotients of elementary functions on circles), Cauchy–Riemann, Möbius transformations, Laurent series, singularity classification, branches |
| Derivatives of one variable, standard rules | ✅ | [Calculus](../modules/calculus.md), [Formulas](../modules/formulas.md): `SymbolicDifferentiation`, `SymbolicDerivative` |
| Partial derivatives, gradient, Jacobian, Hessian | ✅ | [Calculus](../modules/calculus.md): `MultivariableFunction` |
| Taylor series | ✅ | [Calculus](../modules/calculus.md): `TaylorSeries.Expand`, `Coefficients`, `MaclaurinSeries` |
| Extrema of one variable | ✅ | [Calculus](../modules/calculus.md): `ExtremaFinder` (exact roots for polynomials, scan otherwise), higher-derivative test |
| Extrema of several variables, Lagrange multipliers | ✅ | [Calculus](../modules/calculus.md): `MultivariableExtrema` – exact critical points, Hessian classification, Lagrange with bordered Hessian |
| Curve discussion (tangent, curvature) | ✅ | [Calculus](../modules/calculus.md): `CurveAnalysis` – tangent, normal, curvature, osculating circle, arc length |
| Antiderivatives: power rule, sums, substitution, by parts | ✅ | [Calculus](../modules/calculus.md): `Antiderivatives` engine (substitution, partial fractions, by parts; results verified; transcendental Risch algorithm as fallback, proves non-elementarity e.g. of $e^{x^2}$), used by `SymbolicIntegration`, `Integration`, [Formulas](../modules/formulas.md) |
| Improper integrals | ✅ | [Calculus](../modules/calculus.md): `ImproperIntegrals` – limits of the antiderivative, p-integral comparison; undecided only for conditionally convergent integrals without antiderivative |
| Multiple integrals | ✅ | [Calculus](../modules/calculus.md): `IteratedIntegrals` – variable bounds, change of variables with Jacobian, mass, centroid, moments of inertia; [Formulas](../modules/formulas.md): `MultipleIntegral` |
| Line and surface integrals | ✅ | [Calculus](../modules/calculus.md): `FieldIntegrals` – line, surface, flux and volume integrals, exact via the antiderivative engine, numerical fallback flagged |
| Applications (area, volume, arc length, centroid) | ✅ | [Calculus](../modules/calculus.md): `IntegralApplications` (exact by the fundamental theorem when possible, exact $\pi$) |
| Gradient, divergence, curl | ✅ | [Calculus](../modules/calculus.md): `VectorField` (curl needs three components) |
| Conservative fields and potentials | ✅ | [Calculus](../modules/calculus.md): `VectorField.IsConservative`, `FindPotential` |
| Integral theorems (Gauss, Stokes, Green) | ✅ | [Calculus](../modules/calculus.md): `IntegralTheorems` computes both sides and reports the check as steps |
| Curvilinear coordinates | ✅ | [Calculus](../modules/calculus.md): `CoordinateSystem` – Jacobian, metric, scale factors, grad/div/curl/Laplacian for any orthogonal system (Cartesian, polar, cylindrical, spherical predefined) |
| First-order ODEs (separable, linear, Bernoulli, exact) | ✅ | [Calculus](../modules/calculus.md): `FirstOrderODE`, `OrdinaryDifferentialEquations` (with steps; `IsExact = false` if an integral has no closed form) |
| Higher-order linear ODEs with constant coefficients | ✅ | [Calculus](../modules/calculus.md): `LinearODESolver` (characteristic equation of any order, multiplicities, complex pairs, undetermined coefficients) |
| Systems of ODEs | ✅ | [Calculus](../modules/calculus.md): $x' = Ax + b(t)$ exactly via the matrix exponential; `Solver.Differential` for systems |
| Calculus of variations | ✅ | [Calculus](../modules/calculus.md#calculus-of-variations): Euler-Lagrange equations, first integrals, boundary conditions, isoperimetric problems, variations |
| Numerical ODE solvers (Euler, Runge-Kutta) | ✅ | [Calculus](../modules/calculus.md): `OrdinaryDifferentialEquations` |
| Laplace-transform solution methods | ✅ | [Calculus](../modules/calculus.md): `SolveInitialValueProblem` with steps and verification by substitution |
| Partial differential equations (basics) | ✅ | [Calculus](../modules/calculus.md): classification, separation of variables (heat, wave, Laplace on rectangle and disk; Dirichlet/Neumann, non-zero boundary values), d'Alembert, Sturm–Liouville incl. Robin conditions; [Numerical Analysis](../modules/numerical-analysis.md#partial-differential-equations-by-finite-differences): heat, wave and elliptic equations with variable coefficients |
| Special-function ODEs (Bessel, Legendre) | ✅ | [Calculus](../modules/calculus.md): Frobenius series, Legendre and Bessel solutions (no logarithmic second solution) |
| Sequences, convergence tests, power series | ✅ | [Calculus](../modules/calculus.md): `SeriesAnalysis` – proven convergence tests, closed-form sums (rational terms via digamma/zeta), exact radius and endpoint tests |
| Fourier series | ✅ | [Calculus](../modules/calculus.md): `FourierSeries.Compute` – closed-form $a_n$, $b_n$, $c_n$, piecewise functions, partial sums, Parseval, rational and logarithmic functions of one cosine/sine combination |
| Fourier transform | ✅ | [Calculus](../modules/calculus.md): `Transforms.Fourier` – table and rules (shift, scaling, modulation, derivative, convolution), rational functions by residues, inverse by duality, lettered decay rates, Gaussian over a quadratic |
| Laplace transform | ✅ | [Calculus](../modules/calculus.md): `Transforms.Laplace` – rule-based table (incl. $f(t)/t$, $\ln t$, erf, $1/(t+c)$ and $\ln(t+c)$ by the exponential integral, periodic functions, Bessel and $\sqrt t$ pairs, Gaussians), shift/scaling/derivative/integral/convolution rules, exact inverse via partial fractions, region of convergence, inverse pairs for $e^{-a\sqrt s}$, fractional powers, arctangent and logarithms |
| Z-transform | ✅ | [Calculus](../modules/calculus.md): `ZTransform` – table, shift theorems, inverse via partial fractions, `SolveDifferenceEquation` |
| Tabulated antiderivatives | ✅ | [Calculus](../modules/calculus.md): `IntegralTables.LookupIntegral` (pattern list, falls back to the rule engine), `IntegralRules` |
| Special-function integrals | ✅ | [Calculus](../modules/calculus.md): exact table (gamma, beta, Gaussian moments, Wallis, Dirichlet, Fresnel, Bessel), each entry verified |
| Reduction formulas and substitutions | ✅ | [Calculus](../modules/calculus.md): `TransformationRules`, `IntegralTables.ApplyReductionFormula` |

## Statistics

| Topic | Status | Module / type |
|---|---|---|
| Descriptive statistics (location, spread, shape, correlation) | ✅ | [Statistics](../modules/statistics.md): `DescriptiveStatistics` (exact roots where rational, steps) |
| Probability distributions | ✅ | [Statistics](../modules/statistics.md): normal, $t$, $\chi^2$, F, gamma, beta, exponential, Poisson, binomial, hypergeometric, uniform, negative binomial, multinomial, triangular, Weibull, Pareto, log-normal, Cauchy, Laplace and logistic with PDF, CDF, quantile |
| Moments, generating functions and order statistics | ✅ | [Statistics](../modules/statistics.md): raw and central moments, `MomentGeneratingFunction` with its domain, `FiniteDistribution`, `UniformOrderStatistic`, `ExponentialOrderStatistic` |
| Markov chains and queues | ✅ | [Statistics](../modules/statistics.md): exact stationary distributions, absorption, hitting and return times; continuous-time chains, birth-death chains, M/M/1, M/M/c and M/M/1/K |
| Entropy, mutual information, Huffman codes | ✅ | [Statistics](../modules/statistics.md): exact expressions and numeric values to any number of digits |
| Source coding, dictionary compression | ✅ | [Statistics](../modules/statistics.md#source-coding): r-ary Huffman, Shannon-Fano-Elias, arithmetic coding, unique decodability, LZ77/LZ78/LZW |
| Convolutional and LDPC codes | ✅ | [Algebraic structures](../modules/algebraic-structures.md#convolutional-codes): free distance, transfer function, Viterbi, bit flipping and sum-product |
| Digital modulation and link budgets | ✅ | [Statistics](../modules/statistics.md#modulation-and-link-budget): exact constellations, error rates named exact or bound, capacities |
| Channel capacity and arithmetic coding | ✅ | [Statistics](../modules/statistics.md): exact capacity of the standard channels, proven bounds for general channels, arithmetic coding with exact rationals |
| Hidden Markov models | ✅ | [Statistics](../modules/statistics.md): forward, backward, smoothing, Viterbi and one Baum-Welch step with exact probabilities |
| Bootstrap, power and sample size | ✅ | [Statistics](../modules/statistics.md): exact bootstrap distributions, seeded resampling, power of z, t and proportion tests |
| Principal components, logistic regression | ✅ | [Statistics](../modules/statistics.md): components of exact data, logistic fits to any number of digits with exact detection of separable data |
| Estimation, confidence intervals | ✅ | [Statistics](../modules/statistics.md): `ConfidenceIntervals` (mean, proportion, variance); closed-form maximum likelihood estimators |
| Hypothesis tests (t, $\chi^2$, ANOVA, non-parametric) | ✅ | [Statistics](../modules/statistics.md): `StatisticalTests`, `AdvancedHypothesisTesting` with p-values, critical values and steps; Shapiro–Wilk, sign test, Pearson/Spearman correlation tests (exact Spearman for $n \le 16$, Edgeworth beyond), Kruskal–Wallis with tie correction |
| Measurement uncertainty | ✅ | [Statistics](../modules/statistics.md): `Measured` with units, propagation by exact derivatives with correlations and budget, second order, Monte Carlo |
| Curve fitting | ✅ | [Statistics](../modules/statistics.md): `CurveFit` (linear models exact, Levenberg–Marquardt otherwise), parameters with covariance, bands, $\chi^2$, AIC/BIC; one independent variable |
| Regression | ✅ | [Statistics](../modules/statistics.md): `Regression` (simple, polynomial, multiple; exact normal equations) |
| Bayesian inference, time series | ✅ | [Statistics](../modules/statistics.md): `BayesianInference`, `TimeSeriesAnalysis` (ARIMA by conditional least squares or exact maximum likelihood, forecasts with prediction intervals, exact stationarity test) |

## Combinatorics

| Topic | Status | Module / type |
|---|---|---|
| Binomial theorem, factorials, Pascal's triangle | ✅ | [Combinatorics](../modules/combinatorics.md): `Combinatorics`, `PascalsTriangle` (grows on demand, steps per row) |
| Permutations, variations, combinations | ✅ | [Combinatorics](../modules/combinatorics.md): `Permutations` (also multisets), `Variations`, `Combinations`, inclusion-exclusion, generating-function coefficients |
| Finite sums and series of numbers, means, inequalities | ✅ | [Combinatorics](../modules/combinatorics.md): `FiniteSums` (arithmetic, geometric, Faulhaber power sums, Bernoulli numbers, `Sum`/`Product` over expressions, recurrences for definite sums by creative telescoping, closed forms with a symbolic upper bound by Faulhaber, Gosper and binomial sum identities), `Means` ($H \le G \le A \le Q$ decided exactly), `Inequalities` (Cauchy-Schwarz, Bernoulli, triangle); infinite series: [Calculus](../modules/calculus.md) |
| Combinatorial probability | ✅ | [Combinatorics](../modules/combinatorics.md): `Probability` (Laplace, conditional, Bayes, urn models), `FiniteProbabilitySpace<T>`; exact |

## NumericalAnalysis

| Topic | Status | Module / type |
|---|---|---|
| Nonlinear systems | ✅ | [NumericalAnalysis](../modules/numerical-analysis.md): Newton (symbolic Jacobian) and Broyden; [Core](solving.md): `Solver.Solve` chooses substitution, Gröbner bases or Newton |
| Numerical integration (trapezoid, Simpson, Gauss) | ✅ | [NumericalAnalysis](../modules/numerical-analysis.md): `NumericalIntegration` (Newton-Cotes, Romberg, Gauss-Legendre/Kronrod, Clenshaw-Curtis, double-exponential for improper integrals, adaptive Simpson, Monte Carlo and randomised quasi-Monte Carlo over boxes) |
| Numerical analysis (root finding, interpolation, quadrature) | ✅ | [NumericalAnalysis](../modules/numerical-analysis.md) |

## Optimization

| Topic | Status | Module / type |
|---|---|---|
| Optimization, linear programming | ✅ | [Optimization](../modules/optimization.md): Newton, BFGS, L-BFGS, trust region, conjugate gradients; SQP, barrier, augmented Lagrangian; exact convex quadratic programs; simplex, dual, revised, interior point; exact second-order sufficiency test `IsSecondOrderSufficient` |
| Game theory | ✅ | [Optimization](../modules/optimization.md): exact matrix games, Nash equilibria of bimatrix games, dominance, Shapley value |

## NumberTheory

| Topic | Status | Module / type |
|---|---|---|
| Number theory (primes, modular arithmetic, factorisation) | ✅ | [NumberTheory](../modules/number-theory.md): BigInteger primality (Miller–Rabin, Baillie–PSW, n − 1 proofs with certificates) and Pollard–Brent, elliptic-curve (ECM) and quadratic-sieve (SIQS) factorisation, CRT, discrete log (Pohlig–Hellman, index calculus for large prime factors), continued fractions, linear and Pell equations, modular roots, sums of squares, quadratic forms and class groups, Dirichlet characters and Gauss sums, p-adic numbers, ternary quadratic equations, LLL reduction |
| Quantum computing | ✅ | [Quantum](../modules/quantum.md): states, gates, circuits, density matrices, quantum Fourier transform, Grover, Shor, stabilizer simulation and codes, entanglement measures, Clebsch–Gordan coefficients, Wigner 3j and 6j symbols, spin matrices |

## GraphTheory

| Topic | Status | Module / type |
|---|---|---|
| Graph theory | ✅ | [GraphTheory](../modules/graph-theory.md): shortest paths, spanning trees, flows, exact planarity, Euler/Hamilton, colourings, bipartite and general (blossom) matching, multigraphs (parallel edges, loops, Euler tours over edge ids, walk counts), minimum-cost flow, travelling salesman, route inspection, global minimum cut, spanning tree counts, chromatic polynomial, cliques, isomorphism, centrality, Gomory–Hu tree, dominators, transitive reduction, treewidth, chordal graphs, minimum cycle basis, stable matching, Prüfer codes, Steiner trees, planarity certificates |

## FunctionalAnalysis

| Topic | Status | Module / type |
|---|---|---|
| Vector norms, matrix norms | ✅ | [FunctionalAnalysis](../modules/functional-analysis.md): exact or 30-digit roots; spectral operator norm |
| Functional analysis | ✅ | [FunctionalAnalysis](../modules/functional-analysis.md): function spaces, Gram–Schmidt and orthogonal polynomials, best approximation, exact norms, finite-dimensional spectra (Hermitian and normal spectral theorem), complex function spaces, improper inner products, Nyström spectra and certified eigenvalue enclosures (Weyl bound) of integral operators |

## Units

| Topic | Status | Module / type |
|---|---|---|
| Physical units and dimensional analysis | ✅ | [Units](../modules/units.md): unit parsing, dimension-checked `Quantity` arithmetic, Buckingham $\pi$, rational dimension exponents, exact angle units and affine °C/°F, parameters as quantities or plain SI numbers (`Si<TKind>`), `IDimensional` on all quantity types, [units in the solver](solving.md#solving-with-units) |

## Physics

| Topic | Status | Module / type |
|---|---|---|
| Physics formulas | ✅ | [Physics](../modules/physics.md): 70 exact formulas (mechanics, rotation, waves, electromagnetism, thermodynamics, optics) with units and steps; solving for any variable (isolation, radical elimination with check of spurious roots); vector laws |
| Decay chains, special relativity, stress and strain | ✅ | [Physics](../modules/physics.md#decay-chains): `DecayChain`, `LorentzTransformation`, `StressTensor`; no nuclide or material data |
| Analytical mechanics | ✅ | [Physics](../modules/physics.md#analytical-mechanics): Lagrange and Hamilton equations, constraints, conserved quantities, normal modes, symplectic simulation |
| Collisions, statics and contacts | ✅ | [Physics](../modules/physics.md#collisions-and-impulse): impact laws with friction and spin, lever statics, contacts as simulation events |

## Control

| Topic | Status | Module / type |
|---|---|---|
| Transfer functions, poles and zeros, series/parallel/feedback algebra | ✅ | [Control](../modules/control.md): `TransferFunction` over $\mathbb{Q}$ with exact cancellation, exact poles and zeros, DC gain, closed loop |
| Routh–Hurwitz stability | ✅ | [Control](../modules/control.md): `Routh` with zero-pivot and zero-row rules, stability range of one symbolic gain as an `IntervalSet`, Hurwitz inequalities for several parameters |
| State-space models, controllability and observability | ✅ | [Control](../modules/control.md): `StateSpace`, ranks of the controllability and observability matrices, conversion to and from transfer functions, connections, Gramians, $H_2$ and $H_\infty$ norms |
| Model reduction | ✅ | [Control](../modules/control.md#model-reduction): exact moments, Routh approximation (keeps stability) and Padé approximation of scalar models, proven error by the $H_\infty$ norm |
| Step and impulse responses | ✅ | [Control](../modules/control.md): exact time-domain expressions by partial fractions and inverse Laplace transform |
| Frequency response, Bode and Nyquist data, gain and phase margins, Nyquist criterion | ✅ | [Control](../modules/control.md): exact $G(j\omega)$, magnitude and phase expressions, crossover polynomials in $\omega^2$, closed-loop right-half-plane poles through Routh; dead time with delay margin and Padé approximation |
| Root locus basics | ✅ | [Control](../modules/control.md): asymptotes, centroid, breakaway points, imaginary-axis crossing gain |
| Discrete-time systems, Tustin and zero-order-hold discretisation, Jury stability | ✅ | [Control](../modules/control.md#discrete-time): `DiscreteTransferFunction`, `DiscreteStateSpace`, exact Tustin, ZOH by the matrix exponential |
| State feedback, observers, LQR, Kalman filter, MIMO transfer matrix | ✅ | [Control](../modules/control.md#state-feedback-and-observers): Ackermann placement, `Lqr`, `KalmanFilter`, `ToTransferMatrix` with series, parallel and feedback connections, poles and transmission zeros; multi-input pole placement |

## Circuits

| Topic | Status | Module / type |
|---|---|---|
| Per unit, load flow (Newton, exact two-bus case with collapse limit) | ✅ | [Circuits](../modules/circuits.md#per-unit-and-load-flow): `PerUnitBase`, `LoadFlow`; no shunt elements, one slack bus |
| DC motor with exact start, induction machine equivalent circuit | ✅ | [Circuits](../modules/circuits.md#machines): `DcMotor`, `InductionMachine`; linear magnetics, no iron losses |
| Buck, boost, buck-boost, periodic steady state, PWM spectrum | ✅ | [Circuits](../modules/circuits.md#switched-converters): `SwitchedConverter`, `PulseWidthModulation`; ideal switches, open loop |
| Linear circuits by modified nodal analysis: DC, s-domain, AC with power, transients with initial values, state space, equivalents, two-ports, coupled inductors | ✅ | [Circuits](../modules/circuits.md): `Circuit`, `TwoPort`; state space needs numbers, no switches or nonlinear elements |
| Gate delays: event simulation, hazards | ✅ | [Circuits](../modules/circuits.md#gate-networks-with-time): `GateNetwork`, `FindHazards`; hazards of single input changes, no transistor models or metastability |
| Static timing analysis, false paths, register timing | ✅ | [Circuits](../modules/circuits.md#timing-analysis): `AnalyzeTiming`, `TrueDelay`, `AnalyzeClock`; no multicycle paths |
| Export to hardware and simulation tools: Verilog, VHDL, test benches, fixed-point filters, SPICE, Verilog-A | ✅ | [Circuits](../modules/circuits.md#verilog-and-vhdl), [Signal processing](../modules/signal-processing.md#fixed-point-filters); gate level and linear elements only, no VHDL-AMS |
| Threshold times, Elmore delay, ideal transmission lines | ✅ | [Circuits](../modules/circuits.md#where-delay-comes-from): `TimeToReach`, `RcTree`, `TransmissionLine`; no lossy lines or crosstalk |
| Three-phase systems: star and delta, neutral, symmetrical components, power and compensation, bus faults, Clarke and Park | ✅ | [Circuits](../modules/circuits.md#three-phase-systems): `ThreePhaseSource`, `SequenceNetwork`, `Clarke`; steady state, lumped loads, no network of several buses |
| Scattering parameters, matching, amplifier stability, Smith chart | ✅ | [Circuits](../modules/circuits.md#scattering-parameters): `ScatteringParameters`, `Matching`, `SmithChart`; real reference resistances, one frequency at a time |

## Colour

| Topic | Status | Module / type |
|---|---|---|
| Colour spaces: sRGB, linear RGB, HSL, HSV, HWB, CMYK, YCbCr, XYZ, CIE Lab and LCh, Oklab and OkLCh | ✅ | [Colour](../modules/color.md#colour-spaces): `Srgb<T>` and the other types; textbook CMYK without ink profiles |
| ICC profiles: reading and writing versions 2 and 4, matrix, gray, RGB and CMYK table profiles, soft proof and gamut check, rendering intents, black point compensation, pixel buffers | ✅ | [Colour](../modules/color.md#icc-profiles): `IccProfile`, `IccDevice`, `IccTransform` |
| ICC profiles with lookup tables (printers, CMYK) | ⬜ | read and listed, conversion refused |
| Colour notations: hex, `rgb()`, `hsl()`, `hwb()`, `lab()`, `oklch()`, names | ✅ | [Colour](../modules/color.md#notations): `CssColor`; no `none`, `calc()` or `color()` |
| Pixel values: 8 to 16 bits, full and limited range, packing, premultiplied alpha | ✅ | [Colour](../modules/color.md#pixel-values): `Quantization`, `PixelPacking`; no planar or subsampled frames |
| Mixing, gradients, Porter-Duff compositing | ✅ | [Colour](../modules/color.md#mixing-compositing-and-measures): `ColorMix`, `Gradient<T>`, `Compositing` |
| Contrast, colour differences, gamut reduction | ✅ | [Colour](../modules/color.md#mixing-compositing-and-measures): `Contrast`, `ColorDifference`, `Gamut`; no CMC or appearance models |
| Block conversion of images | ✅ | [Colour](../modules/color.md#whole-images): `ColorBlocks`; no video frames |

## Antennas

| Topic | Status | Module / type |
|---|---|---|
| Elements: short dipole, thin dipole, small loop, monopole over perfect ground | ✅ | [Antennas](../modules/antennas.md#elements): `Antenna`; assumed currents, lossless |
| Arrays: array factor, exact zeros, steering, grating lobes, directivity, binomial and Dolph-Chebyshev weights, planar arrays | ✅ | [Antennas](../modules/antennas.md#arrays): `LinearArray`, `PlanarArray`; no mutual coupling |
| Radio link: Friis, effective area, polarisation factor; complex loads on lossless lines | ✅ | [Antennas](../modules/antennas.md#radio-link-and-matching): `RadioLink`, `TransmissionLine.Reflection`, `InputImpedance`; free space only |
| Method of moments for thin parallel wires (input impedance, currents, gain, Yagi) | ✅ | [Antennas](../modules/antennas.md#numerical-wire-model): `NumericalWireModel`, numerical; parallel wires only, no ground, no error bound |

## Optics

| Topic | Status | Module / type |
|---|---|---|
| Paraxial rays: lenses, mirrors, ray transfer matrices, cardinal points, imaging | ✅ | [Optics](../modules/optics.md#rays-and-lenses): `RayMatrix`, `Lens`; paraxial, rotationally symmetric, no aberrations |
| Resonators and Gaussian beams | ✅ | [Optics](../modules/optics.md#resonators-and-gaussian-beams): `Resonator`, `GaussianBeam`; fundamental mode only |
| Refraction, total reflection, Fresnel coefficients, thin film stacks | ✅ | [Optics](../modules/optics.md#interfaces-and-thin-films): `FresnelCoefficients`, `ThinFilm`; isotropic, coherent layers |
| Dispersion and prisms | ✅ | [Optics](../modules/optics.md#dispersion-and-prisms): `Dispersion`, `Prism`; no material catalogue |
| Diffraction: slits, gratings, circular opening, straight edge | ✅ | [Optics](../modules/optics.md#diffraction-and-gratings): `Diffraction`, `Grating`; scalar, Fresnel case for the edge only |
| Interference, Fabry-Perot, Jones and Mueller calculus | ✅ | [Optics](../modules/optics.md#interference-and-polarisation): `Interference`, `FabryPerot`, `JonesMatrix`, `MuellerMatrix` |

## Financial mathematics

| Topic | Status | Where |
|---|---|---|
| Financing with down payment, commission and residual value, solved for any one quantity; two unknowns as a relation | ✅ | [Finance](../modules/finance.md): `Financing`; one rate, equal payments at equal intervals |
| Repayment schedules, explicit rounding, comparison of offers | ✅ | [Finance](../modules/finance.md#schedule-and-totals): `RepaymentSchedule`, `FinancingComparison`; totals not discounted |

## Astronomy

| Topic | State | Where |
|---|:---:|---|
| Nominal solar and planetary constants (IAU 2015) | ✅ | [Astronomy](../modules/astronomy.md#nominal-constants): `NominalConstants` |
| Orbits in their plane: ellipse, parabola, hyperbola, anomalies, Kepler's and Barker's equations, position after a time | ✅ | [Astronomy](../modules/astronomy.md#orbits-in-their-plane): `Orbit`, `OrbitFormulas`; no orientation in space, transfers or three bodies yet |
| Orbits in space: state vectors and orbital elements, degenerate cases by type, radial motion | ✅ | [Astronomy](../modules/astronomy.md#orbits-in-space): `OrbitState`, `OrbitalElements`; no perturbations |
| Transfers: Hohmann, bi-elliptic with their comparison, plane change, rocket equation | ✅ | [Astronomy](../modules/astronomy.md#transfers-and-the-rocket-equation): `OrbitTransfer`, `OrbitFormulas.Rocket`; coplanar circles, impulsive burns |
| Restricted three-body problem: Lagrange points, zero-velocity function, Jacobi constant, linear stability | ✅ | [Astronomy](../modules/astronomy.md#restricted-three-body-problem): `RestrictedThreeBody`, `ThreeBodySystem`; circular orbits of the two bodies, L1 to L3 for rational mass ratios |

## Earth

| Topic | State | Where |
|---|:---:|---|
| Ellipsoids, geodetic and earth-centred coordinates, radii of curvature, meridian arc | ✅ | [Earth](../modules/earth.md#ellipsoids-and-points): `Ellipsoid`, `GeodeticPoint` |
| Shortest paths on the ellipsoid, great circles, rhumb lines | ✅ | [Earth](../modules/earth.md#geodesics): `Geodesic`, `GreatCircle`, `Rhumb`; no polygon areas |
| Map projections with distortion and inverse: Mercator, transverse Mercator and UTM, Lambert conic, Albers, azimuthal, sinusoidal | ✅ | [Earth](../modules/earth.md#map-projections): `MapProjection`, `UtmZone`; sinusoidal on the sphere only, azimuthal too except polar stereographic |
| Hydrostatic atmosphere layers, potential temperature, dew point, geostrophic wind | ✅ | [Earth](../modules/earth.md#atmosphere): `AtmosphereLayer`, `Atmosphere`; dry air, constant gravity |
| Linear water waves: dispersion relation in every direction, deep and shallow limits with their error | ✅ | [Earth](../modules/earth.md#water-waves): `WaterWave`; small amplitudes, flat bottom |
| Zero-dimensional energy balance with ice-albedo feedback: equilibria, stability, hysteresis | ✅ | [Earth](../modules/earth.md#energy-balance): `EnergyBalance`, `Albedo`; no space or time |
| Coordinate reference systems and conversion between them | ✅ | [Earth](../modules/earth.md#reference-systems): `Datum`, `ProjectedSystem`, `Position.To`; no vertical datums |
| Datum shifts: Helmert with 3, 7 and 14 parameters, estimation from common points | ✅ | [Earth](../modules/earth.md#datum-shifts): `HelmertShift`, `TimeDependentHelmert`, `HelmertFit`; one published set shipped (DHDN to ETRS89, 3 m) |
| Datum shifts from NTv2 grid files | ✅ | [Earth](../modules/earth.md#grid-files-ntv2): `Ntv2Grid`; no grid files included |
| Degrees-minutes-seconds, MGRS, geohash | ✅ | [Earth](../modules/earth.md#notations): `SexagesimalAngle`, `MgrsSquare`, `GeohashCell` |
| Local east-north-up and north-east-down frames, azimuth, elevation and range | ✅ | [Earth](../modules/earth.md#local-frames): `LocalFrame`; no refraction |
| Seismic travel times in flat layers and the model back from picks | ✅ | [Earth](../modules/earth.md#layered-earth): `LayeredEarth`, `TwoLayerFit`; uniform flat layers |
| Epicentre location, elastic wave speeds, seismic moment and moment magnitude | ✅ | [Earth](../modules/earth.md#earthquakes): `Epicentre`, `ElasticMedium`, `SeismicSource`; plane geometry, one speed |

## Biology

| Feature | Status | Where, limitations |
| --- | --- | --- |
| DNA, RNA, protein: complement, transcription, translation, reading frames | ✅ | [Biology](../modules/biology.md#sequences-and-alignment): `Dna`, `Rna`, `Protein`; standard code only |
| Pairwise alignment: global, local, semi-global, affine gaps, edit distance | ✅ | [Biology](../modules/biology.md#sequences-and-alignment): `Alignment`; no multiple alignment, no shipped matrices |
| Crosses with linkage, Hardy-Weinberg with exact test, kinship and inbreeding | ✅ | [Biology](../modules/biology.md#heredity): `Cross`, `HardyWeinberg`, `Pedigree`; autosomal genes, two linked genes |
| Sex linkage, pedigree probabilities, chi-square of counts, Punnett squares | ✅ | [Biology](../modules/biology.md#sex-linkage-pedigrees-and-counts): `XLinkedCross`, `PedigreeAnalysis`; one gene |
| Moran and Wright-Fisher: fixation probability, expected time, heterozygosity | ✅ | [Biology](../modules/biology.md#small-populations): `Moran`, `WrightFisher`; two alleles, constant size |
| Compartment models: $R_0$ by next-generation matrix, herd immunity, SIR/SEIR/SIS, final size, peak | ✅ | [Biology](../modules/biology.md#epidemics-and-populations): `CompartmentModel`, `Epidemic`; well mixed, no data fitting |
| Logistic growth in every direction, predator and prey with invariant | ✅ | [Biology](../modules/biology.md#epidemics-and-populations): `LogisticGrowth`, `PredatorPrey` |
| Enzyme kinetics: King-Altman steady state, inhibition laws, integrated rate law | ✅ | [Biology](../modules/biology.md#enzyme-kinetics): `EnzymeMechanism`, `MichaelisMentenLaw`; up to 12 states, no cooperativity |
| Trees from distances (UPGMA, neighbour joining), parsimony on a tree, Newick | ✅ | [Biology](../modules/biology.md#trees-of-descent): `DistanceMatrix`, `DescentTree`; no tree search, no likelihood |
| Substitution models of Jukes-Cantor and Kimura with distances | ✅ | [Biology](../modules/biology.md#trees-of-descent): `SubstitutionModel`; equal base frequencies |
| Membrane potentials, integrate-and-fire, FitzHugh-Nagumo, Hodgkin-Huxley, passive cable | ✅ | [Biology](../modules/biology.md#membranes-and-nerve-cells): `LeakyNeuron`, `HodgkinHuxley`, `NerveCable`; single compartments and uniform cylinders |

## Languages

| Feature | Status | Where, limitations |
| --- | --- | --- |
| Finite automata: determinise, minimise, set operations, equivalence with a shortest counterexample | ✅ | [Languages](../modules/languages.md#automata): `FiniteAutomaton`; no transducers, no automata on infinite words |
| Regular expressions: operators, to and from automata, laws | ✅ | [Languages](../modules/languages.md#regular-expressions): `RegularExpression`; no shortest form, no back references |
| Counting words: recurrence, generating function, growth rate, random words | ✅ | [Languages](../modules/languages.md#counting-words): up to 400 states for the recurrence; closed form in one quadratic extension |
| State diagrams | ✅ | [Languages](../modules/languages.md#state-diagrams): circle layout up to 40 states, DOT beyond |
| Context-free grammars: cleaning, Chomsky normal form, parsing, tree counts | ✅ | [Languages](../modules/languages.md#grammars): `Grammar<T>`; unambiguity only proved for LL(1); no LR, nothing beyond context-free |
| Pushdown automata with traces | ✅ | [Languages](../modules/languages.md#pushdown-automata): `PushdownAutomaton`; no conversion back into a grammar |
| Turing machines with traces and loop proofs | ✅ | [Languages](../modules/languages.md#turing-machines): `TuringMachine<T>`; one tape, deterministic |

## Dynamical systems

| Topic | Status | Where |
|---|---|---|
| Fixed points of autonomous systems with families and sets, type by linearisation, undecided cases reported | ✅ | [Dynamical systems](../modules/dynamics.md): `DynamicalSystem`, `FixedPoint` |
| First integral check, stability of centres by a first integral, Hamiltonian test in the plane | ✅ | [Dynamical systems](../modules/dynamics.md#first-integrals-and-hamiltonian-systems); no search for first integrals |
| Iterated maps: periodic orbits, multiplier, period doublings, exact and compiled orbits | ✅ | [Dynamical systems](../modules/dynamics.md#iterated-maps): `IteratedMap`; limits on the module page |
| Type of a fixed point by regions of the parameters | ✅ | [Dynamical systems](../modules/dynamics.md#type-by-the-values-of-the-parameters): `Regions` |
| Fold, transcritical, pitchfork and Hopf bifurcations in one parameter | ✅ | [Dynamical systems](../modules/dynamics.md#bifurcations): `Bifurcations`; Hopf for two states |
| Numerical trajectories, Poincaré sections, largest Lyapunov exponent, bifurcation diagrams of maps | ✅ | [Dynamical systems](../modules/dynamics.md#numerical-trajectories): `Compile<T>`; approximations and estimates, not proofs |
| Global bifurcations, codimension two | ❌ | |

## Chemistry

| Topic | Status | Module / type |
|---|---|---|
| Hueckel method, isotope patterns, point groups, crystals and diffraction | ✅ | [Chemistry](../modules/chemistry.md#hueckel-molecular-orbitals): `PiSystem`, `IsotopePattern`, `PointGroup`, `Crystal`; no space groups |
| Elements, formulas, molar masses | ✅ | [Chemistry](../modules/chemistry.md#elements-and-formulas): `Element`, `ChemicalFormula`; no structures or isomers |
| Balancing, oxidation numbers, half-equations, stoichiometry | ✅ | [Chemistry](../modules/chemistry.md#reactions): `Reaction`, `Stoichiometry`; rule-based oxidation numbers |
| Equilibria, pH, titration, solubility | ✅ | [Chemistry](../modules/chemistry.md#equilibria-acids-and-solubility): `MassAction`, `AqueousSolution`; ideal solutions |
| Kinetics, thermochemistry, ideal gas, electrochemistry | ✅ | [Chemistry](../modules/chemistry.md#rates-energy-and-cells): data from the caller; no stiff nonlinear solver |

## Signal processing

| Topic | Status | Module / type |
|---|---|---|
| Discrete sequences: convolution, correlation, moving average, differences and running sums | ✅ | [SignalProcessing](../modules/signal-processing.md): `Sequence` over $\mathbb{Q}$ (convolution is polynomial multiplication in $z^{-1}$), `Signal` for `double` spans |
| z-transform of finite sequences, polynomial bridge | ✅ | [SignalProcessing](../modules/signal-processing.md): `Sequence.ToPolynomial`, `ZTransform` |
| Digital filters, difference equations, impulse and step response | ✅ | [SignalProcessing](../modules/signal-processing.md): `DigitalFilter` with exact direct form II transposed, closed forms by the inverse z-transform; Butterworth and Chebyshev band-pass and band-stop designs |
| Stability of discrete systems (Jury criterion) | ✅ | [SignalProcessing](../modules/signal-processing.md): `Jury.Analyze` with exact conditions and table, stable, marginal or unstable |
| Frequency response of digital filters | ✅ | [SignalProcessing](../modules/signal-processing.md): exact $\lvert H\rvert^2$ as a rational function of $\cos\omega$, numeric samples of magnitude and phase |
| Window functions and FIR design | ✅ | [SignalProcessing](../modules/signal-processing.md): `WindowFunctions`, `FirDesign` (low-, high-, band-pass by windowed sinc) |
| Butterworth low-pass design | ✅ | [SignalProcessing](../modules/signal-processing.md): bilinear transform, coefficients to any number of digits, exact squared magnitude, order up to 8 |
| Discrete Fourier transform, FFT, Hilbert transform | ✅ | [SignalProcessing](../modules/signal-processing.md): `Dft.Exact` with cyclotomic numbers for $N \le 128$, `Fft` (radix-2 and Bluestein for any length), `Hilbert` analytic signal |
| Chebyshev type I and II low- and high-pass design | ✅ | [SignalProcessing](../modules/signal-processing.md): `ChebyshevI`, `ChebyshevII` by the bilinear transform, ripple and stopband attenuation in dB |
| Multirate: downsampling, upsampling, decimation, interpolation, rational resampling | ✅ | [SignalProcessing](../modules/signal-processing.md): `Multirate`, exact polyphase resampler over $\mathbb{Q}$ |
| Test signals, sample rate conversion, real-time biquad cascades and block convolution for any sampled signal | ✅ | [SignalProcessing](../modules/signal-processing.md): `SignalGenerator`, `Resampler<T>`, `BiquadCascade<T>`, `FftConvolver<T>` |
| Short-time Fourier transform, inverse and spectrogram | ✅ | [SignalProcessing](../modules/signal-processing.md): `ShortTimeFourier`, exact with cyclotomic numbers up to length 128 |
| Periodogram and Welch power spectral density | ✅ | [SignalProcessing](../modules/signal-processing.md): `SpectralEstimation` with the FFT and the window functions |
| Discrete wavelet transform (Haar, Daubechies-4/6/8, CDF 5/3 and 9/7), multi-level | ✅ | [SignalProcessing](../modules/signal-processing.md): `Wavelets`, orthogonal with periodic boundaries; CDF 5/3 and 9/7 by exact lifting |
| LMS, normalised LMS and RLS adaptive filters | ✅ | [SignalProcessing](../modules/signal-processing.md): `AdaptiveFilter`; RLS |
| Decibel levels, RMS, weightings A to D, octave bands | ✅ | [SignalProcessing](../modules/signal-processing.md): `Levels` (dBu, dBV, dBm, dB SPL, dBFS), `Sequence.Rms`, `Weighting`, `OctaveBand` with exact gains and edges |
| Loudness (LUFS), pitch and critical-band scales | ✅ | [SignalProcessing](../modules/signal-processing.md): `KWeighting`, `LoudnessGating`, `LoudnessMeter` for measured audio (true peak is an estimate); `PitchScales` |
| Parametric equaliser: peaking, shelving, notch, all-pass and pass bands | ✅ | [SignalProcessing](../modules/signal-processing.md): `Equalizer`, `EqualizerBand` with exact analog prototypes and pre-warped biquads |
| Crossovers: Linkwitz-Riley and odd-order Butterworth | ✅ | [SignalProcessing](../modules/signal-processing.md): `CrossoverNetwork`, analog and digital, with an exact proof that the ways add up to an all-pass |
| Dynamics: compressor, limiter, expander, gate | ✅ | [SignalProcessing](../modules/signal-processing.md): `DynamicsCurve` with soft knee and make-up gain, attack and release |
| Quantisation, dither and noise shaping | ✅ | [SignalProcessing](../modules/signal-processing.md): `Quantizer`, `NoiseShaper`, exact noise power and sine SNR |
| Distortion measures: THD, THD+N, SINAD, ENOB, intermodulation | ✅ | [SignalProcessing](../modules/signal-processing.md): `Distortion`, `ToneAnalysis`, `Intermodulation`, exact harmonics of clipped sines |
| Room acoustics: reverberation time, room modes, comb filters, delay alignment | ✅ | [SignalProcessing](../modules/signal-processing.md): `RoomAcoustics`, `RectangularRoom`, `CombFilter`, `SpeakerAlignment` |

## Audio

| Topic | Status | Module / type |
|---|---|---|
| Audio buffers with exact rates and durations, test tones | ✅ | `AudioBuffer<T>`, `ToneGenerator` |
| Periodogram, Welch and spectrogram of a buffer | ✅ | `AudioBuffer<T>.Periodogram`, `Welch`, `Spectrogram` |
| Editing: cut, insert, mix, channel mapping, fades, normalising, silence | ✅ | `AudioBuffer<T>` |
| WAV and AIFF files, exact integer samples | ✅ | `Wav`, `WavReader`, `WavWriter`, `AiffReader`, `PcmAudio` |
| Effects: delay, modulation, stereo, drive, bitcrusher, chaining | ✅ | `AudioEffect<T>`, `EffectChain<T>` |
| Reverb (delay network, partitioned convolution) | ✅ | `RoomReverb<T>`, `FdnReverb<T>`, `ConvolutionReverb<T>` |
| Streaming dynamics and look-ahead limiter | ✅ | `DynamicsProcessor<T>`, `LookAheadLimiter<T>` |
| Live meters: loudness, levels, stereo correlation, gain reduction | ✅ | `LiveLoudness`, `LevelMeter`, `StereoMeter`, `IGainReduction` |

## Streaming

| Topic | Status | Module / type |
|---|---|---|
| Sample format conversions and block processing | ✅ | `SampleConvert`, `IBlockProcessor<T>` |

## Realtime

| Topic | Status | Module / type |
|---|---|---|
| Soft real-time block processing with deadline statistics and warm-up | ✅ | [Realtime](../modules/realtime.md): `RealtimeDriver<T>`, `RealtimeRunner<T>`; hardware devices are left to adapters |

## Visualization

| Topic | Status | Module / type |
|---|---|---|
| Plotting and expression rendering | ✅ | [Visualization](../modules/visualization.md): managed SVG/PNG, marching-squares contours, pole/jump splitting, parametric and polar plots, Core LaTeX |
