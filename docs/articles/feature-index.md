# Feature Index

Every algorithm, method family, solver, transform, decomposition, distribution, test and number type in
AxiomSharp, one row each, grouped by module. Each row links to the section of the module page that explains the
mathematics and shows a tested sample, and names the main C# type or method. Use the browser search (Ctrl+F) or
the site search to find a method by its usual name. Coverage by topic area is on [Mathematical Scope](scope.md).


## Core

| Feature / algorithm | What it does | Where |
|---|---|---|
| Factories of all modules on `Expression` | `Expression.FiniteSet(1, 2)`, `Expression.Matrix([[1, 2], [3, 4]])`, `Expression.ForAll(x, p)`, `Expression.Erf(x)` as C# 14 static extensions | [Core](../modules/core.md#expressions) · `ExpressionSets`, `ExpressionLogic`, `ExpressionMatrices`, `ExpressionSpecialFunctions` |
| Arbitrary-precision integer (adaptive 64-bit / BigInteger) | Unbounded integer that stays in 64 bits while it fits and never overflows | [Integer](../modules/core.md#integer-grows-on-demand) · `Integer` |
| Rational over any integer type (checked overflow) | Exact fractions over int, long, Integer etc. with overflow checks | [Rational family](../modules/core.md#rationalt-and-rationaltnum-tden) · `Rational<T>`, `Rational<TNum, TDen>` |
| Generic exact algorithms (gcd, lcm, power by squaring, dot product) | BCL generic-math kernels for any number type | [Generic exact algorithms](../modules/core.md#generic-exact-algorithms) · `IntegerMath` |
| Ring / field / Euclidean-domain witnesses (approximate field) | Static-abstract structure descriptors so algorithms specialise per number type | [Generic algebra](../modules/core.md#generic-algebra-witnesses-euclid-gfp) · `IFieldOps<T>`, `IRingOps<T>` |
| Extended Euclidean algorithm, Bezout coefficients | gcd with Bezout coefficients for any Euclidean domain | [Generic algebra](../modules/core.md#generic-algebra-witnesses-euclid-gfp) · `Euclid.ExtendedGcd` |
| Modular inverse and modular exponentiation | Inverse mod m and fast modular power | [Generic algebra](../modules/core.md#generic-algebra-witnesses-euclid-gfp) · `Euclid.ModInverse`, `Euclid.ModPow` |
| Prime field GF(p) (finite field, Galois field) | Compile-time prime modulus field with allocation-free arithmetic | [Generic algebra](../modules/core.md#generic-algebra-witnesses-euclid-gfp) · `GF<P>` |
| Exact rational arithmetic (BigInteger fractions) | Normal-form fractions with exact comparison and hashing | [Definition and normal form](../modules/core.md#definition-and-normal-form) · `Rational` |
| Continued-fraction approximation of doubles | Converts a double to a nearby fraction within a tolerance | [Definition and normal form](../modules/core.md#definition-and-normal-form) · `Rational.FromDouble` |
| Compiled floating-point functions | `double`, `float` and `Half` code from an expression, constants rounded once | [Compiled functions](compiled-functions.md) · `Expression.Compile<T>`, `CompiledFunction<T>`, `Prepare` |
| Compiled decimal functions | Arithmetic, integer powers, `abs` and `sign` in `decimal`, without allocation | [Compiled functions](compiled-functions.md#decimal) · `Expression.Compile<decimal>` |
| Compiled recursions (real time) | State form or difference equation with sample and block calls | [Recursions](compiled-functions.md#recursions) · `CompiledRecursion<T>`, `SampleSequence` |
| C# source from compiled functions | A self-contained file with the same bits as the compiled function or recursion | [C# source](compiled-functions.md#c-source) · `ToCSharp` |
| Parameter ramps | Parameters of a running recursion moved linearly over n samples, without clicks or locks | [Recursions](compiled-functions.md#recursions) · `RunningRecursion<T>.Ramp` |
| Filters and models in real time | Digital filter, filter sections, $G(z)$ and discrete state space as compiled recursions | [Signal processing](../modules/signal-processing.md#real-time-recursions), [Control](../modules/control.md#discrete-time) · `ToRecursion<T>()` |
| Fraction shorthand and parsing | Writing rationals as `1.Over(2)`, `Parse("-3/4")`, constructors | [Writing rationals](../modules/core.md#writing-rationals) · `Over`, `Rational.Parse` |
| Rational arithmetic with gcd cross-cancelling | Add, multiply, divide, power with negative exponents, reciprocal, remainder | [Arithmetic](../modules/core.md#arithmetic) · `Rational.Pow`, `Reciprocal` |
| Generic math over rationals (`INumber<T>`) | Generic algorithms run exactly on rationals | [Generic math](../modules/core.md#generic-math) · `INumber<Rational>` |
| Floor, ceiling, truncation, rounding modes | Integer rounding of fractions with banker's/half-away tie rules | [Floor, ceiling, rounding](../modules/core.md#floor-ceiling-rounding) · `Rational.Round` |
| Mixed-number and decimal-expansion formatting | Formats fractions as a/b, decimal, scientific, mixed number | [Floor, ceiling, rounding](../modules/core.md#floor-ceiling-rounding) · `ToString("M")` |
| Zero-initialised struct is a valid zero | `default(Rational)` equals 0/1 | [default(Rational) is zero](../modules/core.md#defaultrational-is-zero) · `Rational` |
| Arbitrary-precision elementary functions | Exact-or-digits-accurate ln, exp, sin, atan2, sqrt, pi on rationals | [Transcendental functions](../modules/core.md#transcendental-functions) · `RationalMath` |
| Computable real numbers (exact surds, lazy pi and e) | Real numbers stored exactly or refinable to any precision | [Real numbers](../modules/core.md#real-numbers) · `Real` |
| Exact surd arithmetic (nested radicals denesting) | Exact sums of square roots with exact equality | [Real numbers](../modules/core.md#real-numbers) · `Real` |
| Real comparison by interval refinement | Compares computable reals, reports undecided cases | [Digits and comparison](../modules/core.md#digits-and-comparison) · `Real.TryCompare` |
| Proven equality of algebraic numbers | Decides equality of nested radicals and of cosines of rational angles by a separation bound | [Digits and comparison](../modules/core.md#digits-and-comparison) · `Real.==, TryCompare, TryGetRational` |
| Numeric tower Z to Q to R (generic math) | Implicit lossless conversions and BCL math interfaces on `Real` | [Generic math and the tower](../modules/core.md#generic-math-and-the-tower) · `Real` |
| Evaluation with guaranteed accuracy | Keeps the promised digits through whole expressions, e.g. $e^{-100}e^{99}$, or says that it cannot; also compiled, step by step, with units and for complex numbers | [Guaranteed accuracy](../modules/core.md#guaranteed-accuracy) · `Expression.Evaluate`, `AccuracyException`, `Compile`, `ComplexOf<Rational>` |
| Exact decision of closed expressions | Evaluates variable-free expressions exactly (is sqrt2*sqrt2 = 2) | [From expressions](../modules/core.md#from-expressions) · `Expression.ToReal` |
| Exact complex numbers (Gaussian rationals) | Complex arithmetic with rational parts, conjugate, polar form, exp, log, trig to any number of digits | [Complex numbers](../modules/core.md#complex-numbers) · `ComplexOf<Rational>` |
| Generic complex numbers over any field | Exact complex type over Rational or Real with matrix support | [Generic complex numbers](../modules/core.md#complex-numbers) · `ComplexOf<T>` |
| Roots, roots of unity and functions of complex numbers | All n-th roots, exp, log, power, trigonometric and hyperbolic functions and their inverses, exact over `Real` | [Complex numbers](../modules/core.md#complex-numbers) · `ComplexOf<Real>.RootsOfUnity`, `z.Roots(n)` |
| Number fields Q[x]/(f) (algebraic extension fields) | Exact arithmetic in a field generated by an irreducible polynomial | [Number fields and cyclotomic numbers](../modules/core.md#number-fields-and-cyclotomic-numbers) · `NumberField`, `NumberFieldElement` |
| Cyclotomic numbers (exact roots of unity, Gauss sums) | Exact cos/sin of rational multiples of pi and DFT coefficients | [Number fields and cyclotomic numbers](../modules/core.md#number-fields-and-cyclotomic-numbers) · `CyclotomicNumber.CosPi` |
| Fixed-point decimals (money arithmetic) | Scaled-integer decimals of 32, 64 and 128 bits with truncating multiply | [Fixed-point numbers](../modules/core.md#fixed-point-numbers) · `FixedPoint32`, `FixedPoint64`, `FixedPoint128` |
| Immutable expression trees | Symbolic expression nodes with operators, evaluation, LaTeX | [Expressions](../modules/core.md#expressions) · `Expression`, `Fn` |
| Typed members for all known functions | `Fn.Tanh(x)`, `Fn.BesselJ(0, x)`, `Fn.Atan2(y, x)` instead of function names as strings; table with domains | [All functions of Fn](../modules/core.md#all-functions-of-fn) · `Fn`, `KnownFunctions` |
| Variables named by their declaration (source generator) | `var x = Var.New()` names the variable "x" at compile time (C# interceptor) | [Variables know their name](symbols.md#variables-know-their-name) · `Var.New`, `SymbolScope.Variable` |
| Ambient symbol scopes (declare, reuse, shadow) | `using var s = SymbolScope.Begin()`; `Var.Get("x")` is the scope's x, nested scopes shadow; `SymbolScope.Global` is the lazy root | [Scopes](symbols.md#scopes-declare-reuse-shadow) · `SymbolScope.Begin`, `GetOrAdd` |
| Equal names stay apart | Solvers, limits, transforms and integrals treat two symbols called `x` as two symbols; stand-ins keep domain and guards | [Equal names in algorithms](symbols.md#equal-names-in-algorithms) · `SymbolIsolation.Distinct` |
| Assumptions in algebra and calculus | Roots, logarithms, integrals, limits and scale factors use domains and guards: $\int dx/x = \ln x$ for $x > 0$ | [Integrals and limits](domains.md#consequences-for-integrals-and-limits) · `Assumptions.Refine`, `Limits` |
| Indexed families with symbolic indices | `a[i]` is $a_i$ and becomes the member `a[3]` when `i = 3` is substituted | [Symbols](symbols.md#structured-names-latex-typst-and-mathml) · `SymbolScope.Indexed`, `IndexedExpression` |
| Typst output | Every expression and every type with `ToLatex()` also as Typst math | [LaTeX, Typst and MathML](../modules/core.md#latex-typst-and-mathml) · `ToTypst`, `IMathFormattable` |
| MathML output | Presentation MathML (inline or block) for expressions, module types and worked solutions | [LaTeX, Typst and MathML](../modules/core.md#latex-typst-and-mathml) · `ToMathMl`, `Derivation.ToMathMl` |
| Reading typed text | `Expression.Parse("x^2 sin x")`: juxtaposition, function names without parentheses, exact decimals, error positions | [Reading typed text](../modules/core.md#reading-typed-text) · `Expression.Parse`, `TryParse` |
| Printing with minimal brackets | `ToString()` writes `x - (y + z)`, `-x^2`, `sqrt(8 * k * pi)`; the text reads back with `Expression.Parse` | [Printing](../modules/core.md#printing) · `Expression.ToString` |
| LaTeX reader | Parses the library's LaTeX into a format-neutral notation tree | [LaTeX, Typst and MathML](../modules/core.md#latex-typst-and-mathml) · `LatexReader`, `MathNode` |
| Typst reader | Parses Typst math (fractions, scripts, matrices, cases, symbol names) into the notation tree, e.g. Typst → LaTeX | [LaTeX, Typst and MathML](../modules/core.md#latex-typst-and-mathml) · `TypstReader`, `MathNode` |
| Collect like terms / combine like factors | Normal-form simplification of sums and products | [Simplification and expansion](../modules/core.md#simplification-and-expansion) · `Expression.Simplify` |
| Expansion (binomial theorem) | Distributes products over sums and expands small binomial powers | [Simplification and expansion](../modules/core.md#simplification-and-expansion) · `Expression.Expand` |
| Rational function cancellation (polynomial gcd) | Cancels common factors of polynomial quotients, univariate and multivariate | [Simplification and expansion](../modules/core.md#simplification-and-expansion) · `Expression.Simplify` |
| Multivariate polynomial gcd (pseudo-remainder sequence, Gauss lemma) | Recursive content/primitive-part gcd | [Simplification and expansion](../modules/core.md#simplification-and-expansion) · `Expression.Simplify` |
| Visitor and rewriter | Traverse or transform expression trees preserving shared subtrees | [Visitors and rewriters](../modules/core.md#visitors-and-rewriters) · `ExpressionVisitor<T>`, `ExpressionRewriter` |
| Rule-based simplification / pattern matching | Prioritised rewrite rules with a step trace | [Rule-based simplification](../modules/core.md#rule-based-simplification) · `SimplificationEngine`, `Pattern` |
| Linear and quadratic equation solving | Closed-form roots with discriminant analysis, complex roots | [Equation solving](../modules/core.md#equation-solving) · `EquationSolver.Solve` |
| Cardano's formula and trigonometric method (cubic) | Exact roots of cubics including casus irreducibilis | [Equation solving](../modules/core.md#equation-solving) · `EquationSolver.Solve` |
| Ferrari's method (quartic, biquadratic) | Exact roots of quartic equations via resolvent cubic | [Equation solving](../modules/core.md#equation-solving) · `EquationSolver.Solve` |
| Rational root theorem | Finds and removes rational roots of integer polynomials | [Equation solving](../modules/core.md#equation-solving) · `EquationSolver.Solve` |
| RootOf for quintics and higher (Abel-Ruffini) | Exact algebraic root objects with isolating disks and number-field arithmetic | [Equation solving](../modules/core.md#equation-solving) · `RootOfExpression` |
| Sums over the roots of a polynomial | Exact closed form of integrals and inverse transforms without simple roots, for example $\int dx/(x^4+x+1)$ | [Integration](../modules/calculus.md#integration) · `RootSumExpression` |
| Linear systems by Gauss-Jordan elimination | Exact solution of linear systems | [Equation solving](../modules/core.md#equation-solving) · `EquationSolver.SolveSystem` |
| Products, unreached values and roots of squares | $x\sin x = 0$, $\sin\frac{1}{x^2} = 0$, $e^{1/x} = 1$, $\operatorname{erf} x = 1$, $\sqrt{x^2} = x$ | [Equation solving](../modules/core.md#equation-solving) · `Condition.Solve` |
| Periodic inequalities | $\sin x > \tfrac12$, $\tan x \ge 1$ as a union of intervals repeated with a period, closed-form ends; equations with families joined with points: contains, complement, union, intersection, bounded window, LaTeX | [Periodic inequalities](../modules/core.md#periodic-inequalities) · `PeriodicIntervalSet`, `InequalityResult.Periodic` |
| Shifted periodic sets | $\sin(x-k) > 0$ with a letter as the shift; `At(k.Is(5))` gives the periodic set | [Periodic inequalities](../modules/core.md#periodic-inequalities) · `ShiftedPeriodicSet` |
| Periodic inequalities with parameters | $\sin(x-k) > 0$ with $x > 0$, two shifts, $\sin kx > 0$: cases over the letters and the integer $n$; `At` gives the set for values | [Periodic inequalities](../modules/core.md#periodic-inequalities) · `ParametricPeriodicSet`, `InequalityResult.Parametric` |
| Double paths for many values | Bessel, gamma, erf in `Compile<double>`, thin film spectra, ellipsoid distances, forked simulators | [Advanced functions](../modules/advanced-functions.md#exact-vs-approximate) · `ThinFilm.Reflectance`, `DistancesTo`, `Fork` |
| Substitution solving of trig, exponential, log equations | Solves F(g(x)) polynomials in F then inverts F, with periodic solution families | [Equation solving](../modules/core.md#equation-solving) · `TrigonometricSolutionMethod`, `ExponentialSolutionMethod` |
| Common solver with automatic choice of the method | Equations, systems and conditions in one call; tells whether all solutions were found | [Solving problems](solving.md) · `Solver.Solve`, `Problem` |
| Global optima of one-variable extremum problems | Eliminates side conditions, compares stationary points, end points and limits | [Largest and smallest values](solving.md#largest-and-smallest-values) · `Solver.Minimize`, `Solver.Maximize` |
| Systems of linear Diophantine equations | All integer solutions by unimodular elimination, finite lists under bounds | [Integer unknowns](solving.md#integer-unknowns) · `Solver.Solve` |
| Lambert W function (both real branches) and equations such as $x e^x = c$ | $W_0$ and $W_{-1}$ with any number of digits; exact solutions of exponential equations | [Lambert W](../modules/core.md#lambert-w) · `Fn.LambertW`, `Fn.LambertWm1` |
| Alternating series over conjugate poles | $\sum (-1)^n P(n)/Q(n)$ with factors $(n-c)^2+\omega^2$ in $\sinh$ and $\cosh$ form | [Calculus](../modules/calculus.md) · `SeriesAnalysis.Sum` |
| Polylogarithm | $\mathrm{Li}_s(x)$ of integer order for real $x \le 1$ (rational order in stated ranges) to a requested number of digits, derivative and the values at $0$, $\pm1$, $\frac12$ | [Polylogarithm](../modules/core.md#polylogarithm) · `Fn.PolyLog`, `RationalMath.PolyLog`, `Real.PolyLog` |
| Logarithmic equations | Bases, sums and rational factors become one logarithm; every root is checked against the original arguments | [Equation solving](../modules/core.md#equation-solving) · `Solve` |
| Domain of the equation as written | Cancelled logarithms, roots and quotients still restrict solutions, inequalities and systems | [Equation solving](../modules/core.md#equation-solving) · `Solve`, `InequalitySolver` |
| Logarithm next to a linear term | $\ln x + m x = c$ by the Lambert W function; roots without closed form are isolated, not denied | [Equation solving](../modules/core.md#equation-solving) · `Solve` |
| Polynomials in one logarithm with a base | $t = \log_b u$, then $u = b^{t_i}$ | [Equation solving](../modules/core.md#equation-solving) · `Solve` |
| Logarithms of quotients in inequalities and systems | Monotone comparison of arguments; substitution through either equation | [Equation solving](../modules/core.md#equation-solving) · `InequalitySolver`, `SolveSystem` |
| Exact zero test for sums of logarithms | $\sum r_i \ln q_i = 0$ decided by a coprime base, no factorisation | [Equation solving](../modules/core.md#equation-solving) · `Simplify` |
| Pluggable solution methods | Linear, quadratic, polynomial, exponential, logarithmic, trigonometric strategies | [Equation solving](../modules/core.md#equation-solving) · `LinearSolutionMethod`, `PolynomialSolutionMethod` |
| Mixed transcendental equations (monotonicity proof, secant method) | Inspection of small roots, uniqueness by interval-arithmetic derivative bounds, secant fallback | [Mixed transcendental equations](../modules/core.md#mixed-transcendental-equations) · `EquationSolver.Solve` |
| Square-free decomposition (Yun's algorithm) | Splits a polynomial into square-free coprime factors by multiplicity | [Polynomials of any degree](../modules/core.md#polynomials-of-any-degree) · `PolynomialRoots` |
| Polynomial factorisation over Q (irreducibility test) | Factors modulo primes, Hensel lifting, degree sets and lattice recombination; every factor divides exactly | [Polynomials of any degree](../modules/core.md#polynomials-of-any-degree) · `PolynomialRoots.Factor` |
| Weierstrass / Durand-Kerner root iteration with Gerschgorin bounds | All complex roots of a polynomial with guaranteed error bounds | [Polynomials of any degree](../modules/core.md#polynomials-of-any-degree) · `PolynomialRoots`, `PolynomialRoot.ErrorBound` |
| Sturm sequence real-root counting | Counts and isolates real roots | [Polynomials of any degree](../modules/core.md#polynomials-of-any-degree) · `PolynomialRoots` |
| Exact algebraic numbers in Q(sqrt d, i) | Exact field elements for roots of biquadratic-type quartics | [Polynomials of any degree](../modules/core.md#polynomials-of-any-degree) · `AlgebraicNumber` |
| Certified real roots | All real roots of a function with a proof that none is missing (interval Newton method), with multiplicities and closed forms | [Certified real roots](../modules/core.md#certified-real-roots) · `CertifiedRoots.Find` |
| Certified solutions of systems | All solutions of a square nonlinear system in a box with a proof (Krawczyk test); proved complete lists of critical points | [Certified real roots](../modules/core.md#certified-real-roots) · `CertifiedSystems.Find` |
| Inequality solving (<, <=, >, >=, !=) | Solves one-variable inequalities and systems to exact interval sets | [Inequalities](../modules/core.md#inequalities) · `InequalitySolver.Solve` |
| Interval sets and interval arithmetic of unions | Union, intersection, complement, difference on exact real intervals | [Interval sets](../modules/core.md#interval-sets) · `IntervalSet`, `RealInterval` |
| Sign chart (sign table) for polynomial and rational inequalities | Critical points, Sturm isolation, exact test-point signs | [Polynomial and rational inequalities](../modules/core.md#polynomial-and-rational-inequalities-the-sign-chart) · `InequalitySolver` |
| Equations with step functions and absolute values | Step intervals and case analysis; the empty set only with a proof | [Inequalities](../modules/core.md#inequalities) · `Condition.Solve` |
| Absolute-value inequalities | Case split on the sign of the argument | [Absolute values](../modules/core.md#absolute-values) · `InequalitySolver` |
| Square-root inequalities | Domain and squaring case analysis | [Square roots](../modules/core.md#square-roots) · `InequalitySolver` |
| Inequalities with sin, exp, ln and other functions | Sign chart between certified roots, poles and ends of the domain | [Other functions](../modules/core.md#other-functions) · `InequalitySolver` |
| Inequalities with area and reciprocal functions | arcosh, artanh, coth, arcsec and others, with the ends of their domains | [Other functions](../modules/core.md#other-functions) · `InequalitySolver` |
| Numerical values stay marked | A number written with ≈ stays marked through arithmetic and output; exact algorithms refuse it | [Limitations](../modules/core.md#limitations-and-known-issues) · `ConstantExpression.IsApproximate` |
| Arc and area functions solved exactly | All twelve are undone after a range check; numbers known only numerically are written with ≈ | [Other functions](../modules/core.md#other-functions) · `Condition.Solve` |
| Worked solution steps | Step list with rules and LaTeX sign chart | [Exactness and steps](../modules/core.md#exactness-and-steps) · `Steps.Capture` |
| Domains (intervals, unions, balls, boxes) | Admissible value sets with membership and intersection | [Domains](../modules/core.md#domains) · `Domain`, `SphericalDomain`, `RectangularDomain` |
| Domain-aware evaluation | Checks variable domains and partial-function arguments | [Domains](../modules/core.md#domains) · `DomainAwareEvaluator` |
| Exact versus approximate overview | Which operations are exact and which are approximate | [Exact vs. approximate](../modules/core.md#exact-vs-approximate) · `EvaluationContext.Digits` |
| Lazy power series (PowerSeries<T>) | Memoised formal power series with Cauchy product, reciprocal, exp, log, sqrt and recursive definitions | [Generic algebra](../modules/core.md#generic-algebra-witnesses-euclid-gfp) · `PowerSeries<T>`, `LazySequence<T>`, `PowerSeries.Fix` |
| Retraction down the number tower | One TryRetract/Retract pattern from expressions, algebraic numbers, polynomials and quantities to smaller types | [Coercion and retraction](../modules/core.md#coercion-and-retraction) · `TryRetract`, `Retract` |
## NumberSystems.Conversion

| Feature / algorithm | What it does | Where |
|---|---|---|
| Positional (polyadic) number systems, bases 2-36 | Digits in any base with optional fraction and sign | [Definition](../modules/number-systems-conversion.md#definition) · `PolyadicNumber` |
| Radix conversion by repeated division and multiplication | Integer part by division, fraction by multiplication, with rounding | [Converting from base 10](../modules/number-systems-conversion.md#converting-from-base-10) · `PolyadicNumber.FromDecimal` |
| Binary, octal, hexadecimal conversion | Shortcuts for bases 2, 8, 16 | [Converting from base 10](../modules/number-systems-conversion.md#converting-from-base-10) · `PolyadicNumber.Binary`, `Hexadecimal` |
| Parsing digit strings in any base | Parses text with 0-9 and A-Z digits | [Parsing and changing the base](../modules/number-systems-conversion.md#parsing-and-changing-the-base) · `PolyadicNumber.Parse` |
| Base change (terminating fractions) | Exact base change, rounding for non-terminating expansions | [Parsing and changing the base](../modules/number-systems-conversion.md#parsing-and-changing-the-base) · `ToBase`, `NumberSystemConverter.Convert` |
| Round-trip conversion check | Validates n to b1 to b2 to base 10 | [Parsing and changing the base](../modules/number-systems-conversion.md#parsing-and-changing-the-base) · `NumberSystemConverter.ValidateRoundtrip` |
| Binary coded decimal (BCD) | Decimal digits as 4-bit groups with sign and scale | [Binary coded decimal](../modules/number-systems-conversion.md#binary-coded-decimal) · `BCDNumber` |
| Packed decimal format | Digit nibbles followed by a sign nibble | [Binary coded decimal](../modules/number-systems-conversion.md#binary-coded-decimal) · `BCDNumber.ToPackedString` |
| Roman numerals (with vinculum bar) | Roman numeral writing and parsing up to 3,999,999 | [Roman numerals](../modules/number-systems-conversion.md#roman-numerals) · `RomanNumeral` |
| IEEE 754 binary floating-point formats (half, single, double, bfloat16) | Sign/exponent/fraction format description with epsilon and unit roundoff | [Floating-point machine numbers](../modules/number-systems-conversion.md#floating-point-machine-numbers) · `FloatFormat` |
| Correctly rounded floating-point arithmetic | Exact result rounded once; add, subtract, multiply, divide, sqrt | [Floating-point machine numbers](../modules/number-systems-conversion.md#floating-point-machine-numbers) · `MachineNumber` |
| IEEE rounding modes | Nearest-even, nearest-away, toward zero, positive, negative | [Floating-point machine numbers](../modules/number-systems-conversion.md#floating-point-machine-numbers) · `RoundingMode` |
| Fused multiply-add (FMA) | Single rounding of a*b+c | [Floating-point machine numbers](../modules/number-systems-conversion.md#floating-point-machine-numbers) · `MachineNumber.FusedMultiplyAdd` |
| Subnormal numbers, signed zeros, infinities, NaN | Special-value rules of IEEE 754 | [Floating-point machine numbers](../modules/number-systems-conversion.md#floating-point-machine-numbers) · `MachineNumber` |
| IEEE remainder, round to integral, convert to integer | Exact remainder and rounding to integers | [Floating-point machine numbers](../modules/number-systems-conversion.md#floating-point-machine-numbers) · `Remainder`, `RoundToIntegral`, `ConvertToInteger` |
| Decimal floating-point (decimal32/64/128) | Coefficient and quantum exponent formats with cohorts | [Values, precision and exponent range](../modules/number-systems-conversion.md#values-precision-and-exponent-range) · `DecimalFloatFormat`, `DecimalMachineNumber` |
| Preferred exponent rule, quantize | Exact results keep the preferred cohort member; round to a given exponent | [Rounding and the preferred exponent](../modules/number-systems-conversion.md#rounding-and-the-preferred-exponent) · `DecimalMachineNumber.Quantize` |
| Decimal rounding and arithmetic | Correct rounding of add, multiply, divide, sqrt, FMA in decimal | [Rounding and the preferred exponent](../modules/number-systems-conversion.md#rounding-and-the-preferred-exponent) · `DecimalMachineNumber.Round` |
| Binary-decimal conversion | Correctly rounded conversion between binary and decimal formats | [Conversions between binary and decimal](../modules/number-systems-conversion.md#conversions-between-binary-and-decimal) · `FromMachineNumber`, `ToMachineNumber` |
| BID encoding (binary integer decimal) | Bit-level encoding of decimal floats | [Encodings](../modules/number-systems-conversion.md#encodings) · `ToBid`, `FromBid` |
| DPD encoding (densely packed decimal, declets) | Bit-level encoding with 10-bit declets | [Encodings](../modules/number-systems-conversion.md#encodings) · `ToDpd`, `FromDpd` |
| Exact versus lossy conversions | Which conversions are exact | [Exact vs. approximate](../modules/number-systems-conversion.md#exact-vs-approximate) · `ToRational` |

## Logic

| Feature / algorithm | What it does | Where |
|---|---|---|
| Propositional formulas and connectives | Not, and, or, xor, implies, iff, nand, nor with operators and parsing | [Propositional expressions](../modules/logic.md#propositional-expressions) · `BooleanExpression` |
| Formula parser (text syntax) | Parses ASCII and Unicode logic notation | [Propositional expressions](../modules/logic.md#propositional-expressions) · `BooleanParser.TryParse` |
| Truth tables | Enumerates all assignments with subexpression values | [Propositional expressions](../modules/logic.md#propositional-expressions) · `BooleanAlgebra.GenerateTruthTable` |
| Tautology, contradiction, satisfiability, equivalence check | Decided by the SAT solver, without a truth table | [Laws, tautologies and equivalence](../modules/logic.md#laws-tautologies-and-equivalence) · `BooleanAlgebra.IsTautology`, `IsSatisfiable` |
| SAT solver (conflict-driven clause learning) | Satisfiability of large formulas and clause sets, models, assumptions | [Satisfiability of large formulas](../modules/logic.md#satisfiability-of-large-formulas) · `SatSolver` |
| De Morgan, distributive, absorption laws | Boolean algebra laws verified by truth table | [Laws, tautologies and equivalence](../modules/logic.md#laws-tautologies-and-equivalence) · `BooleanAlgebra` |
| Model enumeration (all satisfying assignments) | Lists every model of a small formula | [Laws, tautologies and equivalence](../modules/logic.md#laws-tautologies-and-equivalence) · `PropositionalLogic.FindSatisfyingAssignments` |
| Boolean simplification (absorption, idempotence, complement) | Bottom-up identities, also inside quantifier bodies | [Simplification and rewriting](../modules/logic.md#simplification-and-rewriting) · `BooleanExpression.Simplify` |
| Rewriting with algebraic laws | Local laws plus De Morgan | [Simplification and rewriting](../modules/logic.md#simplification-and-rewriting) · `BooleanAlgebra.ApplyAlgebraicLaws` |
| Canonical DNF / CNF (minterms, maxterms) | Normal forms read off the truth table | [Normal forms](../modules/logic.md#normal-forms) · `BooleanAlgebra.ToDNF`, `ToCNF` |
| Negation normal form, DNF/CNF by rewriting | Step-reporting normal-form derivation | [Normal forms by rewriting](../modules/logic.md#normal-forms-by-rewriting) · `BooleanNormalForms.ToNegationNormalForm` |
| Quine-McCluskey minimisation (Petrick's method, prime implicants) | Minimal sum of products or product of sums with don't-cares | [Minimal forms: Quine-McCluskey](../modules/logic.md#minimal-forms-quinemccluskey) · `QuineMcCluskey.MinimalDNF` |
| Karnaugh maps (K-map, Gray code) | 1 to 8 variable maps with groups, all minimal forms, LaTeX, Typst and SVG output | [Karnaugh maps](../modules/logic.md#karnaugh-maps) · `KarnaughMap` |
| Functional completeness (Sheffer stroke, Nicod function) | NAND/NOR as complete bases | [Functional completeness](../modules/logic.md#functional-completeness) · `Nand`, `Nor` |
| Predicate logic, quantifiers (forall, exists, bounded) | First-order formulas with predicates, function terms, equality | [Predicate logic](../modules/logic.md#predicate-logic) · `PredicateExpression`, `FunctionTerm` |
| Logic symbols as objects | Predicate, function and constant symbols with their number of arguments, identified by the object: `P[x]`, `With(P, h)` | [Symbols as objects](../modules/logic.md#symbols-as-objects) · `Predicate`, `FunctionSymbol`, `ConstantSymbol` |
| Finite-structure semantics (model checking) | Evaluates formulas over finite interpretations; lists satisfying assignments | [Semantics in a finite structure](../modules/logic.md#semantics-in-a-finite-structure) · `Interpretation<T>`, `QuantifierEvaluator` |
| Free variables and capture-avoiding substitution | Free-variable analysis and substitution with renaming | [Variables, substitution and normal forms](../modules/logic.md#variables-substitution-and-normal-forms) · `PredicateLogic.Substitute` |
| Prenex normal form | Pulls quantifiers to the front, optionally miniscoped | [Variables, substitution and normal forms](../modules/logic.md#variables-substitution-and-normal-forms) · `PredicateLogic.ToPrenexNormalForm` |
| Miniscoping | Pushes quantifiers inward | [Variables, substitution and normal forms](../modules/logic.md#variables-substitution-and-normal-forms) · `PredicateLogic.Miniscope` |
| Skolemisation | Replaces existentials by Skolem functions (equisatisfiable) | [Variables, substitution and normal forms](../modules/logic.md#variables-substitution-and-normal-forms) · `PredicateLogic.Skolemize` |
| Clause form conversion | Skolemised CNF as clauses | [Resolution: validity in all structures](../modules/logic.md#resolution-validity-in-all-structures) · `Resolution.ToClauses` |
| Robinson unification (most general unifier, occurs check) | Computes mgu of terms | [Resolution: validity in all structures](../modules/logic.md#resolution-validity-in-all-structures) · `Resolution.Unify` |
| Resolution theorem prover (given-clause loop, factoring, subsumption) | Refutation-complete first-order proof search | [Resolution: validity in all structures](../modules/logic.md#resolution-validity-in-all-structures) · `Resolution.Prove`, `IsValid`, `Refute` |
| Paramodulation, demodulation, Knuth-Bendix ordering (equational reasoning) | Built-in equality handling for the prover | [Resolution: validity in all structures](../modules/logic.md#resolution-validity-in-all-structures) · `EqualityHandling.Paramodulation` |
| Equality axiom encoding | Alternative equality handling by axioms | [Resolution: validity in all structures](../modules/logic.md#resolution-validity-in-all-structures) · `EqualityHandling.Axioms` |
| State machines (Moore, Mealy) | Simulation, minimisation, equivalence with a distinguishing word, encodings and equations, state diagram | [State machines](../modules/logic.md#state-machines) · `StateMachine.Moore` |
| Binary decision diagrams | Reduced ordered diagrams, exact model count, equivalence, reordering, drawing | [Binary decision diagrams](../modules/logic.md#binary-decision-diagrams) · `Bdd.Of` |

## Sets

| Feature / algorithm | What it does | Where |
|---|---|---|
| Symbolic set expressions | Finite, empty, universal, set-builder, union, intersection, difference, complement, power set, Cartesian product | [Set operations](../modules/sets.md#set-operations) · `SetExpression` |
| Symmetric difference | Elements in exactly one of two sets | [Set operations](../modules/sets.md#set-operations) · `SymmetricDifference` |
| Power set | All subsets of a set (with size limits) | [Set operations](../modules/sets.md#set-operations) · `PowerSet`, `SetAlgebra.EnumeratePowerSet` |
| Cartesian product | Ordered pairs of two sets | [Set operations](../modules/sets.md#set-operations) · `CartesianProduct` |
| Cardinality by inclusion-exclusion | Exact set sizes via counting rules | [Set operations](../modules/sets.md#set-operations) · `SetExpression.Evaluate` |
| Membership and subset decision | Structural decision of membership and inclusion | [Set operations](../modules/sets.md#set-operations) · `SetRewriter.TryContains`, `TrySubset` |
| Set simplification (identity, absorption, complement laws) | Bottom-up rewrite with step reporting | [Simplification and normalization](../modules/sets.md#simplification-and-normalization) · `SetRewriter`, `SetExpression.Simplify` |
| Set normalisation (distributive laws, De Morgan) | Canonical form to a fixed point with selectable aggressiveness | [Simplification and normalization](../modules/sets.md#simplification-and-normalization) · `SetNormalizationEngine.Normalize` |
| Normalised equivalence and analysis | Equality after normalisation, complexity reports | [Simplification and normalization](../modules/sets.md#simplification-and-normalization) · `SetNormalizationUtilities.AreNormalizedEquivalent`, `SetExpressionAnalyzer` |
| Set rewrite rule catalogue | 27 rules for the core simplification engine | [SetSimplificationRules status](../modules/sets.md#setsimplificationrules-status) · `SetSimplificationRules.GetAllRules` |
| Set algebra laws verification | Commutative, associative, distributive, De Morgan, absorption checks on concrete sets | [Laws on concrete sets](../modules/sets.md#laws-on-concrete-sets) · `SetAlgebra.Verify*Law` |
| Binary relation properties (equivalence, order relation) | Tests reflexive, symmetric, antisymmetric, transitive | [Relations](../modules/sets.md#relations) · `RelationAlgebra` |
| Interval arithmetic on sets (exact rational intervals) | Open, closed, half-open intervals with union, intersection, difference | [Intervals](../modules/sets.md#intervals) · `IntervalAlgebra.Interval` |
| Fuzzy sets (Zadeh operations) | Membership degrees, max/min union and intersection, complement, support, height, cardinality | [Fuzzy sets](../modules/sets.md#fuzzy-sets) · `FuzzySet<T>` |
| T-norms and t-conorms (Lukasiewicz, product, drastic) | Alternative fuzzy intersection and union | [Fuzzy sets](../modules/sets.md#fuzzy-sets) · `TNorms`, `TConorms` |
| Alpha-cut | Crisp set of elements with degree at least alpha | [Fuzzy sets](../modules/sets.md#fuzzy-sets) · `FuzzySet<T>.AlphaCut` |
## AlgebraicStructures

| Feature / algorithm | What it does | Where |
|---|---|---|
| Algebraic structure interfaces and axiom verification | Groups, rings, fields as interfaces with exact axiom checks | [Interfaces](../modules/algebraic-structures.md#interfaces) · `IAlgebraicStructure<T>`, `VerifyAxioms` |
| Cyclic group Z_n | Integers mod n under addition | [Groups](../modules/algebraic-structures.md#groups) · `CyclicGroup` |
| Dihedral group D_n | Symmetries of the regular n-gon | [Groups](../modules/algebraic-structures.md#groups) · `DihedralGroup` |
| Group elements with operators, order of an element | Group law as operators with inverse, powers, order | [Groups](../modules/algebraic-structures.md#groups) · `GroupElement<T>` |
| Permutations (cycle notation) | Composition, cycles, sign | [Permutation groups, subgroups and quotients](../modules/algebraic-structures.md#permutation-groups-subgroups-and-quotients) · `Permutation` |
| Symmetric, alternating, cyclic, dihedral permutation groups | Predefined permutation groups | [Permutation groups, subgroups and quotients](../modules/algebraic-structures.md#permutation-groups-subgroups-and-quotients) · `PermutationGroup.Symmetric`, `Alternating` |
| Schreier-Sims algorithm (base and strong generating set, stabiliser chain) | Exact group order, membership test, orbits of large permutation groups such as the Rubik's cube group | [Permutation groups, subgroups and quotients](../modules/algebraic-structures.md#permutation-groups-subgroups-and-quotients) · `PermutationGroup.Size`, `Contains` |
| Cayley table groups | Finite groups from an operation table with axiom check | [Permutation groups, subgroups and quotients](../modules/algebraic-structures.md#permutation-groups-subgroups-and-quotients) · `CayleyTableGroup<T>` |
| Subgroup generation and subgroup test | Closure under generators, one-step subgroup test | [Permutation groups, subgroups and quotients](../modules/algebraic-structures.md#permutation-groups-subgroups-and-quotients) · `GroupTheory` |
| Cosets and Lagrange's theorem | Left cosets, index, partition check | [Permutation groups, subgroups and quotients](../modules/algebraic-structures.md#permutation-groups-subgroups-and-quotients) · `GroupTheory.CheckLagrange` |
| Normal subgroups and quotient groups | Normality test and factor group G/N | [Permutation groups, subgroups and quotients](../modules/algebraic-structures.md#permutation-groups-subgroups-and-quotients) · `GroupTheory` |
| Centre and conjugacy classes | Centre of a group, conjugacy class decomposition | [Permutation groups, subgroups and quotients](../modules/algebraic-structures.md#permutation-groups-subgroups-and-quotients) · `GroupTheory` |
| Generating set computation | Greedy minimal-size generating sets | [Permutation groups, subgroups and quotients](../modules/algebraic-structures.md#permutation-groups-subgroups-and-quotients) · `GeneratingSet` |
| Light's associativity test | Associativity check using a generating set | [Permutation groups, subgroups and quotients](../modules/algebraic-structures.md#permutation-groups-subgroups-and-quotients) · `Group<T>.VerifyAxioms` |
| Group homomorphism, kernel, image, first isomorphism theorem | Homomorphism verification and kernel/image | [Permutation groups, subgroups and quotients](../modules/algebraic-structures.md#permutation-groups-subgroups-and-quotients) · `GroupHomomorphism<,>` |
| Rings and fields (integral domains, zero divisors) | Axioms, units and inverses | [Rings and fields](../modules/algebraic-structures.md#rings-and-fields) · `IRing<T>`, `IField<T>` |
| Integers modulo n (residue ring) | Units, zero divisors, nilpotents, unit group | [Rings and fields](../modules/algebraic-structures.md#rings-and-fields) · `IntegerModuloRing`, `UnitGroup` |
| Prime field F_p | Field of residues with Euclid-based inverses | [Rings and fields](../modules/algebraic-structures.md#rings-and-fields) · `FiniteField` |
| Ring elements with operators | Ring arithmetic via operators | [Rings and fields](../modules/algebraic-structures.md#rings-and-fields) · `RingElement<T>` |
| Polynomial rings R[x] | Sum, product, derivative, Horner evaluation over any commutative ring | [Polynomial rings](../modules/algebraic-structures.md#polynomial-rings) · `PolynomialRing<T>` |
| Karatsuba multiplication | Sub-quadratic polynomial multiplication | [Polynomial rings](../modules/algebraic-structures.md#polynomial-rings) · `PolynomialRing.KaratsubaThreshold` |
| Polynomial division with remainder | Quotient and remainder | [Polynomial rings](../modules/algebraic-structures.md#polynomial-rings) · `PolynomialRing<T>` |
| Euclid's algorithm for polynomials (extended gcd, Bezout) | Gcd and Bezout cofactors with steps | [Polynomial rings](../modules/algebraic-structures.md#polynomial-rings) · `PolynomialRing<T>` |
| Square-free decomposition (Yun's algorithm), p-th powers | Square-free factors in characteristic 0 and p | [Polynomial rings](../modules/algebraic-structures.md#polynomial-rings) · `PolynomialRing<T>` |
| Rabin irreducibility test over finite fields | Irreducibility over F_q | [Polynomial rings](../modules/algebraic-structures.md#polynomial-rings) · `PolynomialRing<T>.IsIrreducible` |
| Cantor-Zassenhaus factorisation (distinct-degree, equal-degree splitting) | Factorisation over finite fields | [Polynomial rings](../modules/algebraic-structures.md#polynomial-rings) · `PolynomialRing<T>.Factor` |
| Multivariate factorisation over finite fields | Evaluation and Hensel lifting, extension field and Frobenius orbits when the field is too small, Kronecker fallback | [Over finite fields](../modules/algebraic-structures.md#over-finite-fields) · `MultivariatePolynomials.Factor<T>` |
| Berlekamp-Zassenhaus factorisation with Hensel lifting | Factorisation over Q via modular factorisation and lifting | [Polynomial rings](../modules/algebraic-structures.md#polynomial-rings) · `RationalPolynomials` |
| Hensel lifting and Mignotte bound | Lifts modular factors to integer factors | [Polynomial rings](../modules/algebraic-structures.md#polynomial-rings) · `RationalPolynomials` |
| van Hoeij lattice recombination (knapsack factoring) | Lattice-based recombination for many modular factors | [Polynomial rings](../modules/algebraic-structures.md#polynomial-rings) · `RationalPolynomials` |
| Factorisation over algebraic number fields (Trager's norm method) | Factor polynomials over Q(theta) via the norm | [Polynomial rings](../modules/algebraic-structures.md#polynomial-rings) · `NumberFieldPolynomials.Factor`, `AlgebraicNumberField` |
| Resultant by Euclid's algorithm, polynomial and field norm | Resultants and norms in number fields | [Polynomial rings](../modules/algebraic-structures.md#polynomial-rings) · `PolynomialRing.Resultant` |
| Modular gcd over number fields (CRT, rational reconstruction) | Gcd in K[x] avoiding coefficient growth | [Polynomial rings](../modules/algebraic-structures.md#polynomial-rings) · `NumberFieldPolynomials.Gcd` |
| LLL lattice reduction (Lenstra-Lenstra-Lovasz) | Exact integer lattice basis reduction | [Polynomial rings](../modules/algebraic-structures.md#polynomial-rings) · `IntegerLattice` |
| Multivariate polynomial ring with monomial orders | Sparse polynomials in many variables (lex, grlex, grevlex) | [Multivariate polynomials and Gröbner bases](../modules/algebraic-structures.md#multivariate-polynomials-and-gröbner-bases) · `MultivariatePolynomialRing` |
| Multivariate polynomials over any ring | $R[x_1, \dots, x_n]$ over ℤ, GF(p) or any coefficient witness | [Generic algebra](../modules/core.md#generic-algebra-witnesses-euclid-gfp) · `MultivariatePolynomial<T>` |
| Expressions over a coefficient domain | `Expression<R>` with constants in GF(p), ℤ or any witness, folded by the domain | [Generic algebra](../modules/core.md#generic-algebra-witnesses-euclid-gfp) · `Expression<R>` |
| Gröbner bases over any field | Buchberger, F4 and ideal operations (`PolynomialIdeal<T>`) over GF(p) or any field witness | [Over finite fields](../modules/algebraic-structures.md#over-finite-fields) · `Groebner.Basis` |
| Multivariate gcd and lcm over any field | gcd/lcm in $K[x_1, \dots, x_n]$ via ideal intersection | [Over finite fields](../modules/algebraic-structures.md#over-finite-fields) · `MultivariatePolynomials.Gcd<T>` |
| Multivariate factorisation over finite fields | Kronecker substitution with Cantor–Zassenhaus over GF(p) | [Over finite fields](../modules/algebraic-structures.md#over-finite-fields) · `MultivariatePolynomials.Factor<T>` |
| Multivariate division algorithm | Division by a list of polynomials | [Multivariate polynomials and Gröbner bases](../modules/algebraic-structures.md#multivariate-polynomials-and-gröbner-bases) · `Groebner.Divide` |
| Buchberger / F4 Gröbner bases | Reduced Gröbner basis (S-polynomials, product and chain criteria, sugar strategy, Macaulay matrix) | [Multivariate polynomials and Gröbner bases](../modules/algebraic-structures.md#multivariate-polynomials-and-gröbner-bases) · `Groebner.Basis`, `GroebnerAlgorithm.F4` |
| Linear systems with letters (fraction-free Bareiss) | Solve $AX = B$ over rational functions with determinant and conditions | [Linear systems with letters](../modules/algebraic-structures.md#linear-systems-with-letters) · `MultivariatePolynomials.SolveRationalFunctions` |
| Multivariate polynomial gcd (Brown's modular algorithm) | Gcd, lcm, content of multivariate polynomials | [Multivariate polynomials and Gröbner bases](../modules/algebraic-structures.md#multivariate-polynomials-and-gröbner-bases) · `MultivariatePolynomials.Gcd` |
| Multivariate factorisation (evaluation and Hensel lifting) | Factors polynomials in Q[x1..xn] into irreducibles | [Multivariate polynomials and Gröbner bases](../modules/algebraic-structures.md#multivariate-polynomials-and-gröbner-bases) · `MultivariatePolynomials.Factor` |
| Ideal membership and normal form | Tests f in I via Gröbner remainder | [Multivariate polynomials and Gröbner bases](../modules/algebraic-structures.md#multivariate-polynomials-and-gröbner-bases) · `PolynomialIdeal`, `NormalForm` |
| Elimination ideals | Eliminates variables to get implicit equations | [Multivariate polynomials and Gröbner bases](../modules/algebraic-structures.md#multivariate-polynomials-and-gröbner-bases) · `PolynomialIdeal.Eliminate` |
| Elimination, content, weight enumerator in your own variables | `ideal.Eliminate(t)`, `Content(f, x)`, `WeightEnumerator(x, y)` take variables as objects | [Multivariate polynomials and Gröbner bases](../modules/algebraic-structures.md#multivariate-polynomials-and-gröbner-bases) · `Eliminate` / `WeightEnumerator` |
| Ideal sum, product, intersection | Ideal arithmetic | [Multivariate polynomials and Gröbner bases](../modules/algebraic-structures.md#multivariate-polynomials-and-gröbner-bases) · `PolynomialIdeal` |
| Radical membership (Rabinowitsch trick) and Nullstellensatz test | Radical membership and consistency of polynomial systems | [Multivariate polynomials and Gröbner bases](../modules/algebraic-structures.md#multivariate-polynomials-and-gröbner-bases) · `RadicalContains`, `IsWholeRing` |
| Zero-dimensional ideals and quotient algebra | Standard monomials, solution count, minimal polynomials | [Multivariate polynomials and Gröbner bases](../modules/algebraic-structures.md#multivariate-polynomials-and-gröbner-bases) · `QuotientDimension`, `MinimalPolynomial` |
| Solving polynomial systems (rational univariate representation) | Exact solutions of zero-dimensional systems via separating element | [Multivariate polynomials and Gröbner bases](../modules/algebraic-structures.md#multivariate-polynomials-and-gröbner-bases) · `PolynomialIdeal.Solve`, `AlgebraicSolution` |
| Parametric linear algebra (comprehensive case analysis) | Rank and solvability cases over several parameters via determinantal ideals | [Multivariate polynomials and Gröbner bases](../modules/algebraic-structures.md#multivariate-polynomials-and-gröbner-bases) · `ParametricLinearAlgebra` |
| Galois fields GF(p^n) | Extension fields with primitive elements, Frobenius map, minimal polynomials | [Finite fields GF(p^n)](../modules/algebraic-structures.md#finite-fields-gfpn) · `GaloisField` |
| Conway polynomials | Standard compatible primitive polynomials for finite fields | [Finite fields GF(p^n)](../modules/algebraic-structures.md#finite-fields-gfpn) · `GaloisField.Conway` |
| Vector spaces over fields | Linear combinations, coordinates, finite vector spaces | [Vector spaces and modules](../modules/algebraic-structures.md#vector-spaces-and-modules) · `VectorSpace<V,F>`, `FiniteVectorSpace` |
| Row reduction over any field, rank, null space, linear independence | Reduced row echelon form over arbitrary fields | [Vector spaces and modules](../modules/algebraic-structures.md#vector-spaces-and-modules) · `FieldLinearAlgebra` |
| Rank-nullity theorem check | Verifies rank + nullity = dim | [Vector spaces and modules](../modules/algebraic-structures.md#vector-spaces-and-modules) · `LinearMap.VerifyRankNullityTheorem` |
| Modules over rings | Module axioms, residue modules, annihilators | [Vector spaces and modules](../modules/algebraic-structures.md#vector-spaces-and-modules) · `Module<M,R>`, `FreeResidueModule` |
| Homomorphisms of groups, rings, fields, modules, linear maps | Structure-preserving maps with exact verification | [Morphisms](../modules/algebraic-structures.md#morphisms) · `GroupHomomorphism<,>`, `RingHomomorphism<,>`, `LinearMap<,>` |
| Tensor product and universal property | Tensors of any type with product and contraction | [Tensor algebra](../modules/algebraic-structures.md#tensor-algebra) · `Tensor<TScalar>`, `TensorProduct` |
| Exterior algebra (Grassmann algebra, wedge product) | Alternating algebra with blade basis | [Tensor algebra](../modules/algebraic-structures.md#tensor-algebra) · `ExteriorAlgebra` |
| Symmetric algebra | Commutative algebra with monomial basis | [Tensor algebra](../modules/algebraic-structures.md#tensor-algebra) · `SymmetricAlgebra` |
| Clifford algebra (geometric algebra) | Algebra generated by a quadratic form | [Tensor algebra](../modules/algebraic-structures.md#tensor-algebra) · `CliffordAlgebra` |
| Tensor algebra T(V) (free associative algebra) | Normal forms of tensor words | [Tensor algebra](../modules/algebraic-structures.md#tensor-algebra) · `TensorAlgebra<,>` |
| Einstein summation convention | Contraction by index labels | [Index notation](../modules/algebraic-structures.md#index-notation) · `Tensor.Einstein` |
| Kronecker delta, Levi-Civita symbol | Standard index tensors | [Index notation](../modules/algebraic-structures.md#index-notation) · `Tensor` |
| Metric tensor, raising and lowering indices, change of basis | Inverse metric, index raising/lowering, basis change | [Index notation](../modules/algebraic-structures.md#index-notation) · `LowerIndex`, `RaiseIndex`, `ChangeBasis` |
| Matrix Lie algebras gl, sl, so, sp | Brackets, bases, adjoint representation, Killing form | [Lie theory](../modules/algebraic-structures.md#lie-theory) · `AdjointMatrix`, `Basis` |
| Matrix Lie groups GL, SL, O, SO | Group membership and operations over Q | [Lie theory](../modules/algebraic-structures.md#lie-theory) · `MatrixSeries` |
| Matrix exponential and logarithm with error bounds | Series with proven bounds, exact for nilpotent matrices | [Lie theory](../modules/algebraic-structures.md#lie-theory) · `MatrixSeries.ExponentialWithBound`, `LogarithmWithBound` |
| Sine, cosine, square root and fractional powers of a matrix | Matrix functions to a chosen number of digits with proven error bounds | [Lie theory](../modules/algebraic-structures.md#lie-theory) · `MatrixSeries.Sin`, `Cosh`, `Sqrt`, `Pow` |
| Closed-form matrix exponential e^{At} | Exact symbolic exponential via Jordan decomposition | [Lie theory](../modules/algebraic-structures.md#lie-theory) · `ExponentialClosedForm` |
| Inverse scaling and squaring, Denman-Beavers iteration | Principal matrix logarithm far from identity and matrix square roots | [Lie theory](../modules/algebraic-structures.md#lie-theory) · `MatrixSeries.LogarithmWithBound` |
| Cayley transform | Rational parametrisation of rotations | [Lie theory](../modules/algebraic-structures.md#lie-theory) · `Cayley` |
| Killing form | Trace form of the adjoint representation | [Lie theory](../modules/algebraic-structures.md#lie-theory) · `AdjointMatrix` |
| Categories, functors, natural transformations | Category axioms, functor laws, naturality checks | [Category theory](../modules/algebraic-structures.md#category-theory) · `Category<,>`, `NaturalTransformation` |
| Products and coproducts (universal properties) | Product/coproduct constructions in Set | [Category theory](../modules/algebraic-structures.md#category-theory) · `SetConstructions.Product`, `Coproduct` |
| Monads and Kleisli composition | Monad laws and Kleisli composites | [Category theory](../modules/algebraic-structures.md#category-theory) · `Monad<,>` |
| Adjunctions (unit, counit, triangle identities) | Adjoint functors with transposes and induced monad | [Category theory](../modules/algebraic-structures.md#category-theory) · `Adjunction<,,,>` |
| Populated categories (Grp, vector spaces) | Finite example categories | [Category theory](../modules/algebraic-structures.md#category-theory) · `CategoryExamples.GroupCategory` |
| Typed arrows | Type-checked composition of functions | [Category theory](../modules/algebraic-structures.md#category-theory) · `Arrow<,>` |
| Sizes and conventions of exact checks | Limits of enumeration-based checks | [Sizes and conventions](../modules/algebraic-structures.md#sizes-and-conventions) · `Group<T>.VerifyAxioms` |
| Linear block codes over finite fields | Generator and parity-check matrix, dual code, exact minimum distance, weight enumerator | [Error-correcting codes](../modules/algebraic-structures.md#error-correcting-codes) · `LinearCode<T>` |
| MacWilliams identity and code bounds | Weight distribution of the dual; Singleton, Hamming, Gilbert-Varshamov | [Error-correcting codes](../modules/algebraic-structures.md#error-correcting-codes) · `CodeBounds` |
| Syndrome decoding and Hamming codes | Nearest codeword with a uniqueness flag; perfect codes | [Error-correcting codes](../modules/algebraic-structures.md#error-correcting-codes) · `LinearCode<T>.SyndromeDecode`, `Hamming` |
| Cyclic and BCH codes | Generator from cyclotomic cosets, designed distance, errors-and-erasures decoding | [Cyclic codes](../modules/algebraic-structures.md#cyclic-bch-and-reed-solomon-codes-crc) · `CyclicCode<T>`, `BchCode`, `CyclotomicCosets` |
| Reed-Solomon codes | Berlekamp-Massey and Forney decoding of errors and erasures, null beyond the radius | [Cyclic codes](../modules/algebraic-structures.md#cyclic-bch-and-reed-solomon-codes-crc) · `ReedSolomonCode<T>` |
| Cyclic redundancy checks | Parameterised CRC up to 64 bits | [Cyclic codes](../modules/algebraic-structures.md#cyclic-bch-and-reed-solomon-codes-crc) · `Crc` |

## Geometry

| Feature / algorithm | What it does | Where |
|---|---|---|
| Heron's formula (triangle area) | Exact area of a triangle from its three rational sides, root kept symbolic | [Triangles, circles and polygons](../modules/geometry.md#triangles-circles-and-polygons-with-exact-sides) · `Triangle` |
| Triangle inequality check | Rejects side lengths that cannot form a triangle | [Triangles, circles and polygons](../modules/geometry.md#triangles-circles-and-polygons-with-exact-sides) · `Triangle` |
| Inradius and circumradius | Incircle and circumcircle radii of a triangle | [Triangles, circles and polygons](../modules/geometry.md#triangles-circles-and-polygons-with-exact-sides) · `Triangle` |
| Right-triangle test (Pythagoras) | Exact test for right, equilateral and isosceles triangles | [Triangles, circles and polygons](../modules/geometry.md#triangles-circles-and-polygons-with-exact-sides) · `Triangle.IsRightAngled` |
| Pythagorean triple generator (Euclid's formula) | Generates triples from parameters k, r, s | [Triangles, circles and polygons](../modules/geometry.md#triangles-circles-and-polygons-with-exact-sides) · `Triangle.GeneratePythagoreanTriple` |
| Circle, arc, sector, segment, chord | Circumference, area, arc length, sector and segment area, chord length | [Triangles, circles and polygons](../modules/geometry.md#triangles-circles-and-polygons-with-exact-sides) · `Circle`, `PlaneGeometry` |
| Regular polygon measures | Interior angle, circumradius, inradius (apothem), area, perimeter of a regular n-gon | [Triangles, circles and polygons](../modules/geometry.md#triangles-circles-and-polygons-with-exact-sides) · `RegularPolygon` |
| Rectangle, square, trapezoid | Area, perimeter, diagonal, midline | [Triangles, circles and polygons](../modules/geometry.md#triangles-circles-and-polygons-with-exact-sides) · `Rectangle`, `PlaneGeometry` |
| Similarity and golden section | Scaling of perimeter, area, volume by a similarity factor; golden-ratio division | [Triangles, circles and polygons](../modules/geometry.md#triangles-circles-and-polygons-with-exact-sides) · `PlaneGeometry` |
| Symbolic shapes (variable coordinates) | Points, triangles, circles, rectangles, polygons whose area and containment stay symbolic | [Symbolic shapes](../modules/geometry.md#symbolic-shapes) · `Shapes.GeometricShape` |
| Shoelace formula (Gauss area formula) | Polygon area from vertex coordinates | [Symbolic shapes](../modules/geometry.md#symbolic-shapes) · `Shapes.Polygon` |
| Barycentric point-in-triangle test | Containment of a point in a 2D or 3D triangle | [Symbolic shapes](../modules/geometry.md#symbolic-shapes) · `Shapes.Triangle.Contains` |
| Ray-casting point-in-polygon | Containment test for polygons, also polygons in space | [Symbolic shapes](../modules/geometry.md#symbolic-shapes) · `Shapes.Polygon.Contains` |
| Newell's normal / planar polygon in space | Handles a 3D polygon in its plane; planarity and convexity checks | [Symbolic shapes](../modules/geometry.md#symbolic-shapes) · `Shapes.Polygon.IsPlanar`, `IsConvex` |
| Simple-polygon test (segment intersection) | Detects self-intersection via orientation tests | [Symbolic shapes](../modules/geometry.md#symbolic-shapes) · `Shapes.Polygon.IsSimple` |
| Centroid and bounding box | Centroid and axis-aligned box of a shape | [Symbolic shapes](../modules/geometry.md#symbolic-shapes) · `Shapes.BoundingBox` |
| Conic classification (ellipse, parabola, hyperbola, degenerate) | Classifies a general quadratic curve incl. degenerate cases via the discriminant | [Conic sections](../modules/geometry.md#conic-sections) · `ConicSection.Classify` |
| Circle, ellipse, parabola, hyperbola in standard form | Foci, eccentricity, directrices, asymptotes, area, points on the curve | [Conic sections](../modules/geometry.md#conic-sections) · `Circle2D`, `Ellipse2D`, `Parabola2D`, `Hyperbola2D` |
| Tangent line to a conic | Tangent at a point of an ellipse, hyperbola or parabola | [Conic sections](../modules/geometry.md#conic-sections) · `TangentAt` |
| Ramanujan ellipse perimeter approximation | Closed-form approximate ellipse circumference | [Conic sections](../modules/geometry.md#conic-sections) · `Ellipse2D.PerimeterApproximation` |
| Ellipse perimeter by AGM (arithmetic-geometric mean) | Complete elliptic integral to any accuracy | [General conics in any position](../modules/geometry.md#general-conics-in-any-position) · `Ellipse2D.PerimeterValue` |
| Principal-axis transformation of a conic | Rotated and shifted conic reduced to normal form with centre, axes, foci | [General conics in any position](../modules/geometry.md#general-conics-in-any-position) · `GeneralConic.Analyze` |
| Conic invariants | Trace, determinant and full determinant invariant under rigid motions | [General conics in any position](../modules/geometry.md#general-conics-in-any-position) · `GeneralConic.Invariants` |
| Descartes' rule of signs for eigenvalue signs | Exact count of positive and negative eigenvalues of a symmetric form | [General conics in any position](../modules/geometry.md#general-conics-in-any-position) · `GeneralConic.Classify` |
| Square-root denesting | Simplifies nested radicals in foci and axes with irrational eigenvalues | [General conics in any position](../modules/geometry.md#general-conics-in-any-position) · `GeneralConic` |
| Polar line / tangent of a general conic | Tangent as the polar of a point on the conic | [General conics in any position](../modules/geometry.md#general-conics-in-any-position) · `GeneralConic.TangentAt` |
| Plane trigonometry, law of cosines, law of sines | Solves triangle sides and angles | [Trigonometry](../modules/geometry.md#trigonometry) · `Trigonometry` |
| Right-triangle trigonometry | Sine, cosine, tangent ratios of the acute angles | [Trigonometry](../modules/geometry.md#trigonometry) · `RightTriangle` |
| Trigonometric identity residuals | Left-minus-right residual of Pythagorean, addition and double-angle identities | [Trigonometry](../modules/geometry.md#trigonometry) · `TrigonometricIdentities` |
| Vector algebra in space (dot, cross, triple product) | Scalar, vector and scalar triple product, Lagrange identity | [Vectors, lines and planes in space](../modules/geometry.md#vectors-lines-and-planes-in-space) · `Vector3D` |
| Vector projection and reflection | Exact projection without square roots; reflection | [Vectors, lines and planes in space](../modules/geometry.md#vectors-lines-and-planes-in-space) · `Vector3D` |
| Rodrigues' rotation formula | Rotates a vector about an axis | [Vectors, lines and planes in space](../modules/geometry.md#vectors-lines-and-planes-in-space) · `Vector3D` |
| Lines and planes in space | Distances, projections, reflections, plane-plane intersection, parallel and perpendicular tests | [Vectors, lines and planes in space](../modules/geometry.md#vectors-lines-and-planes-in-space) · `Line3D`, `Plane3D` |
| Solids: volume and surface | Cube, cuboid, prism, pyramid, frustum, cylinder, cone, sphere, cap, segment, sector, torus | [Solids](../modules/geometry.md#solids) · `Solids` |
| Spherical trigonometry | Cosine laws, law of sines, spherical excess and area of spherical triangles | [Spherical trigonometry](../modules/geometry.md#spherical-trigonometry) · `SphericalTrigonometry` |
| Great-circle distance | Shortest distance on a sphere from latitude and longitude | [Spherical trigonometry](../modules/geometry.md#spherical-trigonometry) · `SphericalTrigonometry` |
| Napier's analogies / ambiguous case | Selects valid solutions in the ambiguous spherical sine-law case | [Spherical trigonometry](../modules/geometry.md#spherical-trigonometry) · `SphericalTrigonometry.AnglesFromLawOfSines` |
| Quadric surface classification | Ellipsoid, hyperboloids, cone, cylinders, paraboloids in principal-axis form | [Quadric surfaces](../modules/geometry.md#quadric-surfaces) · `QuadricSurface` |
| Principal-axis transformation of a quadric | Reduces any rational quadric to normal form, axes, centre or vertex; irreducible cubic handled in a number field | [General quadrics in any position](../modules/geometry.md#general-quadrics-in-any-position) · `GeneralQuadric.Analyze` |
| Quadric invariants and tangent plane | Rotation/translation invariants; polar tangent plane at a surface point | [General quadrics in any position](../modules/geometry.md#general-quadrics-in-any-position) · `GeneralQuadric.TangentPlane` |
| Coordinate transformations | Translation, scaling, rotation, reflection, composition | [Coordinate transformations](../modules/geometry.md#coordinate-transformations) · `CoordinateTransform3D` |
| Polar, cylindrical, spherical coordinates | Conversions between Cartesian and curvilinear coordinates | [Coordinate transformations](../modules/geometry.md#coordinate-transformations) · `CoordinateTransform3D` |
| Tensors of any rank | Rational tensors with contraction, tensor product, raising and lowering indices | [Tensor analysis](../modules/geometry.md#tensor-analysis) · `Tensor` |
| Metric tensor (Euclidean, Minkowski) | Metric with exact determinant and inverse | [Tensor analysis](../modules/geometry.md#tensor-analysis) · `MetricTensor` |
| Christoffel symbols | Levi-Civita connection from a metric | [Tensor analysis](../modules/geometry.md#tensor-analysis) · `ChristoffelSymbols.ComputeFromMetric` |
| Riemann, Ricci tensor and scalar curvature | Curvature from the connection | [Tensor analysis](../modules/geometry.md#tensor-analysis) · `RiemannTensor.ComputeFromChristoffel` |
| Metrics in your own coordinates | `new RiemannianMetric([r, theta], g)`, chart transitions and geodesic equations with variable objects | [Topology](../modules/topology.md) · `RiemannianMetric` / `ChangeCoordinates` |
| Einstein tensor | Einstein field-equation tensor from curvature | [Tensor analysis](../modules/geometry.md#tensor-analysis) · `EinsteinEquations` |
| Covariant derivative | Derivative of a vector field with connection terms | [Tensor analysis](../modules/geometry.md#tensor-analysis) · `CovariantDerivative` |
| Exact geometric predicates | Parallel, containment and on-curve decisions without tolerances | [Exact vs. approximate](../modules/geometry.md#exact-vs-approximate) · `IsParallelTo`, `Contains` |
| Convex hull in the plane | Extreme points counter-clockwise, degenerate input defined | [Convex hulls](../modules/geometry.md#convex-hulls) · `ConvexHull` |
| Convex hull in space | Facets as index polygons, dimension of degenerate input | [Convex hulls](../modules/geometry.md#convex-hulls) · `SpatialHull` |
| Polygon moments | Signed area, orientation, centroid and second moments, exact | [Simple polygons](../modules/geometry.md#simple-polygons) · `PolygonGeometry` |
| Simplicity and point location | Simple-polygon test; inside, boundary or outside | [Simple polygons](../modules/geometry.md#simple-polygons) · `PolygonGeometry` |
| Lattice points and triangulation | Pick's theorem and ear clipping | [Simple polygons](../modules/geometry.md#simple-polygons) · `PolygonGeometry` |
| Polygon union, intersection, difference | Exact Boolean operations with holes, degenerate contacts included | [Boolean operations of polygons](../modules/geometry.md#boolean-operations-of-polygons) · `PolygonBoolean` |
| Inversion in a circle | Images of points, circles and lines | [Circle geometry](../modules/geometry.md#circle-geometry) · `CircleGeometry` |
| Radical axis and centre | Power of a point, radical axis and centre | [Circle geometry](../modules/geometry.md#circle-geometry) · `CircleGeometry` |
| Circle of Apollonius | Locus of a constant distance ratio | [Circle geometry](../modules/geometry.md#circle-geometry) · `CircleGeometry` |
| Delaunay triangulation | Exact in-circle test, cocircular and collinear input | [Delaunay triangulation and Voronoi diagram](../modules/geometry.md#delaunay-triangulation-and-voronoi-diagram) · `Delaunay` |
| Voronoi diagram | Vertices, segments, rays and cells | [Delaunay triangulation and Voronoi diagram](../modules/geometry.md#delaunay-triangulation-and-voronoi-diagram) · `VoronoiDiagram` |
| Smallest enclosing circle | Exact centre and squared radius | [Extremal and proximity queries](../modules/geometry.md#extremal-and-proximity-queries) · `Proximity` |
| Diameter and width | Rotating calipers, squared values | [Extremal and proximity queries](../modules/geometry.md#extremal-and-proximity-queries) · `Proximity` |
| Closest pair | Divide and conquer | [Extremal and proximity queries](../modules/geometry.md#extremal-and-proximity-queries) · `Proximity` |
| Minkowski sum | Convex polygons by edge merging | [Extremal and proximity queries](../modules/geometry.md#extremal-and-proximity-queries) · `Proximity` |
| Hausdorff distance | Squared, of finite point sets | [Extremal and proximity queries](../modules/geometry.md#extremal-and-proximity-queries) · `Proximity` |
| Bézier curves | Evaluation, splitting, elevation, derivative, implicit equation, line intersection | [Bézier and B-spline curves](../modules/geometry.md#bézier-and-b-spline-curves) · `BezierCurve` |
| B-spline curves | de Boor, knot insertion, Bézier pieces | [Bézier and B-spline curves](../modules/geometry.md#bézier-and-b-spline-curves) · `BSplineCurve` |

## LinearAlgebra

| Feature / algorithm | What it does | Where |
|---|---|---|
| Integer matrices over the rationals | Exact rank, inverse and linear systems for `int`, `long`, `BigInteger` entries | [LinearAlgebra](../modules/linear-algebra.md) · `Matrix<T>` |
| Matrix slicing with ranges | Rows, columns and blocks: `a[0, ..]`, `a[.., ^1]`, `a[..2, 1..]` | [LinearAlgebra](../modules/linear-algebra.md) · `Matrix`, `Matrix<T>` |
| Symbolic matrices and vectors | Exact matrices with expression entries: arithmetic, transpose, trace, Kronecker product, Vandermonde, Hilbert, Frobenius norm | [Matrices](../modules/linear-algebra.md#matrices) · `Matrix`, `MatrixOperations` |
| Matrix power by squaring | Integer powers, negative via the inverse | [Matrices](../modules/linear-algebra.md#matrices) · `Matrix.Pow` |
| Gaussian elimination / Gauss-Jordan (RREF) | Row reduction with step-by-step output, rank | [Gaussian elimination, rank and linear systems](../modules/linear-algebra.md#gaussian-elimination-rank-and-linear-systems) · `LinearSystems`, `Matrix.Rref` |
| Rouché-Capelli theorem (rank criterion) | Decides solvability and general solution with free parameters | [Gaussian elimination, rank and linear systems](../modules/linear-algebra.md#gaussian-elimination-rank-and-linear-systems) · `LinearSystems.Solve`, `GeneralSolution` |
| Null space (kernel) basis | Basis of the solutions of Ax = 0 | [Gaussian elimination, rank and linear systems](../modules/linear-algebra.md#gaussian-elimination-rank-and-linear-systems) · `LinearSystems.Solve` |
| Cramer's rule | Unique solution of square systems by determinants | [Gaussian elimination, rank and linear systems](../modules/linear-algebra.md#gaussian-elimination-rank-and-linear-systems) · `LinearSystems.Cramer` |
| Least squares (normal equations) | Best-fit solution of inconsistent systems via pseudo-inverse | [Gaussian elimination, rank and linear systems](../modules/linear-algebra.md#gaussian-elimination-rank-and-linear-systems) · `LinearSystems.LeastSquares` |
| Parametric linear systems (case analysis) | Rank and solution cases as a function of one parameter, fraction-free elimination over Q[t] | [Gaussian elimination, rank and linear systems](../modules/linear-algebra.md#gaussian-elimination-rank-and-linear-systems) · `ParametricLinearSystems.RankCases`, `SolveCases` |
| Laplace (cofactor) expansion | Determinant of symbolic matrices | [Determinant and inverse](../modules/linear-algebra.md#determinant-and-inverse) · `Matrix.Determinant` |
| Berkowitz algorithm | Division-free determinant and characteristic polynomial | [Determinant and inverse](../modules/linear-algebra.md#determinant-and-inverse) · `Berkowitz.CharacteristicCoefficients` |
| Matrix inverse (Gauss-Jordan, adjugate) | Inverse of rational matrices by elimination, symbolic by adjugate | [Determinant and inverse](../modules/linear-algebra.md#determinant-and-inverse) · `Matrix.Inverse` |
| Dot, cross and triple product | Scalar, vector, scalar triple product, magnitude, normalisation | [Vectors and products](../modules/linear-algebra.md#vectors-and-products) · `Vector` |
| Coplanarity test | Zero triple product test | [Vectors and products](../modules/linear-algebra.md#vectors-and-products) · `VectorGeometry.AreCoplanar` |
| Lines and planes: distances and angles | Point-line, point-plane, skew-line distance, line-plane angle, piercing point | [Lines and planes in space](../modules/linear-algebra.md#lines-and-planes-in-space) · `VectorGeometry` |
| Plane-plane intersection, projection, reflection | Intersection line, projection and reflection with rational operations | [Lines and planes in space](../modules/linear-algebra.md#lines-and-planes-in-space) · `VectorGeometry` |
| LU decomposition | PA = LU with row exchanges | [Decompositions](../modules/linear-algebra.md#decompositions) · `Decompositions.LU` |
| QR decomposition (Gram-Schmidt) | Exact orthogonalisation, normalisation only by roots | [Decompositions](../modules/linear-algebra.md#decompositions) · `Decompositions.QR` |
| Full orthogonal QR of rank-deficient matrices | Exact square Q with roots and row echelon R | [Decompositions](../modules/linear-algebra.md#decompositions) · `Decompositions.OrthogonalQR` |
| Polar decomposition | Exact A = UH of rational matrices and of 2x2 matrices with real letters | [Decompositions](../modules/linear-algebra.md#decompositions) · `Decompositions.Polar` |
| Eigenvalues of structured symbolic matrices | Circulant, skew-circulant, symmetric block circulant (2x2 blocks), arrowhead, tridiagonal Toeplitz, rank-one update, Kronecker sum and product | [Eigenvalues and eigenvectors](../modules/linear-algebra.md#eigenvalues-and-eigenvectors) · `Decompositions.SymbolicEigenvalues` |
| Cholesky decomposition | LL-transpose of symmetric positive definite matrices | [Decompositions](../modules/linear-algebra.md#decompositions) · `Decompositions.Cholesky` |
| Condition number | Ratio of extreme singular values | [Decompositions](../modules/linear-algebra.md#decompositions) · `Decompositions.ConditionNumber` |
| Power iteration | Dominant eigenvalue estimate | [Decompositions](../modules/linear-algebra.md#decompositions) · `Decompositions.PowerIteration` |
| Faddeev-LeVerrier algorithm | Exact characteristic polynomial of rational matrices | [Eigenvalues and eigenvectors](../modules/linear-algebra.md#eigenvalues-and-eigenvectors) · `Spectral` |
| Exact eigenvalues and eigenvectors | Eigen-systems in Q(sqrt d, i) incl. complex pairs, algebraic and geometric multiplicity | [Eigenvalues and eigenvectors](../modules/linear-algebra.md#eigenvalues-and-eigenvectors) · `Spectral`, `Matrix.Eigen` |
| Eigenvectors over a number field | Exact eigenvectors for roots of irreducible factors via Q[x]/(f) | [Eigenvalues and eigenvectors](../modules/linear-algebra.md#eigenvalues-and-eigenvectors) · `EigenvalueInfo.FieldEigenvectors` |
| Cardano / trigonometric eigenvalues of 3x3 matrices | Closed-form eigenvalues of symbolic 3x3 matrices | [Eigenvalues and eigenvectors](../modules/linear-algebra.md#eigenvalues-and-eigenvectors) · `SymbolicCubicEigenvalues` |
| Diagonalisation (eigendecomposition) | A = P D P-inverse, defective-matrix detection | [Diagonalisation](../modules/linear-algebra.md#diagonalisation) · `Spectral.Diagonalize` |
| Spectral theorem / orthogonal diagonalisation | Orthonormal eigenbasis of symmetric matrices | [Symmetric matrices and quadratic forms](../modules/linear-algebra.md#symmetric-matrices-and-quadratic-forms) · `Spectral.OrthogonalDiagonalize` |
| Sylvester's criterion / definiteness | Positive, negative definite, semidefinite, indefinite classification, inertia | [Symmetric matrices and quadratic forms](../modules/linear-algebra.md#symmetric-matrices-and-quadratic-forms) · `Spectral.ClassifyDefiniteness` |
| Principal axis transformation of quadratic forms | Removes mixed terms by an orthogonal substitution | [Symmetric matrices and quadratic forms](../modules/linear-algebra.md#symmetric-matrices-and-quadratic-forms) · `Spectral` |
| Characteristic polynomial, quadratic forms and solution sets in your own variables | Variables are passed as objects (`var t = Var.New();`), results contain them | [Eigenvalues and eigenvectors](../modules/linear-algebra.md#eigenvalues-and-eigenvectors) · `CharacteristicPolynomial(t)` / `PrincipalAxes` / `GeneralSolution(t)` |
| Jordan normal form (Jordan chains) | Jordan blocks and transformation matrix, exact | [Jordan normal form](../modules/linear-algebra.md#jordan-normal-form) · `Spectral.Jordan` |
| Matrix exponential | e to the At exactly via Jordan form | [Matrix exponential and linear systems of differential equations](../modules/linear-algebra.md#matrix-exponential-and-linear-systems-of-differential-equations) · `MatrixFunctions.Exp` |
| Linear ODE systems x' = Ax | Solution e to the At times x0 | [Matrix exponential and linear systems of differential equations](../modules/linear-algebra.md#matrix-exponential-and-linear-systems-of-differential-equations) · `MatrixFunctions.SolveLinearOde` |
| Matrix sine, cosine, power, square root, logarithm | Functions of matrices via Jordan form and Taylor coefficients | [Other matrix functions](../modules/linear-algebra.md#other-matrix-functions-sine-cosine-powers-square-root-logarithm) · `MatrixFunctions.Sin`, `Cos`, `Power`, `Sqrt`, `Log` |
| Arbitrary matrix function f(A) | Jordan-form evaluation for a user-supplied function | [Other matrix functions](../modules/linear-algebra.md#other-matrix-functions-sine-cosine-powers-square-root-logarithm) · `MatrixFunctions.Apply` |
| Singular value decomposition (SVD) | Exact U Sigma V-transpose of rational matrices with nested-root denesting | [Singular value decomposition and pseudo-inverse](../modules/linear-algebra.md#singular-value-decomposition-and-pseudo-inverse) · `Decompositions.SingularValueDecomposition` |
| Moore-Penrose pseudo-inverse | Generalised inverse via rank factorisation, also for full-rank matrices with letters | [Singular value decomposition and pseudo-inverse](../modules/linear-algebra.md#singular-value-decomposition-and-pseudo-inverse) · `Decompositions.PseudoInverse` |
| Generic matrices over any ring or field | Numeric `Matrix<T>` over int, Rational, double, Complex (also net11 `Complex<T>`), GF(p) ... | [Generic matrices over any ring or field](../modules/linear-algebra.md#generic-matrices-over-any-ring-or-field) · `Matrix<T>` |
| Bareiss fraction-free determinant | Integer determinant without rationals | [Generic matrices over any ring or field](../modules/linear-algebra.md#generic-matrices-over-any-ring-or-field) · `Matrix<T>.Det` |
| Approximate-field elimination with partial pivoting | Gauss for double/float with rank tolerance | [Generic matrices over any ring or field](../modules/linear-algebra.md#generic-matrices-over-any-ring-or-field) · `Matrix<double>` |
| Generic solve, inverse, rank, null space | Linear algebra over exact fields incl. GF(p) | [Generic matrices over any ring or field](../modules/linear-algebra.md#generic-matrices-over-any-ring-or-field) · `Matrix<T>.Solve`, `Inverse`, `NullSpace` |
| Generic LU with pivoting | PA = LU over a field | [Generic LU, QR, characteristic polynomial and eigenvalues](../modules/linear-algebra.md#generic-lu-qr-characteristic-polynomial-and-eigenvalues) · `Matrix<T>.LU` |
| Householder QR / unnormalised Gram-Schmidt QR | Orthogonal factorisation for double or exact QR | [Generic LU, QR, characteristic polynomial and eigenvalues](../modules/linear-algebra.md#generic-lu-qr-characteristic-polynomial-and-eigenvalues) · `Matrix<T>.QR` |
| Rational eigen-system | Rational eigenvalues via rational root theorem | [Generic LU, QR, characteristic polynomial and eigenvalues](../modules/linear-algebra.md#generic-lu-qr-characteristic-polynomial-and-eigenvalues) · `Matrix<Rational>.Eigen` |
| Irrational and complex eigenvalues of a rational matrix | Exact radicals for quadratic factors, error bounds and Q(theta) eigenvectors otherwise | [Generic LU, QR, characteristic polynomial and eigenvalues](../modules/linear-algebra.md#generic-lu-qr-characteristic-polynomial-and-eigenvalues) · `RationalEigenSystem.NonRationalEigenvalues` |
| Jacobi eigenvalue algorithm | Symmetric eigenproblem by cyclic Jacobi rotations | [Generic LU, QR, characteristic polynomial and eigenvalues](../modules/linear-algebra.md#generic-lu-qr-characteristic-polynomial-and-eigenvalues) · `Matrix<double>.SymmetricEigen` |
| QR algorithm, Schur form | Eigenvalues and eigenvectors of general real and complex matrices | [Generic LU, QR, characteristic polynomial and eigenvalues](../modules/linear-algebra.md#generic-lu-qr-characteristic-polynomial-and-eigenvalues) · `Matrix<double>.Eigen, Schur` |
| LDL-transpose decomposition | Square-root-free Cholesky variant with symmetric pivoting, definiteness test, inertia | [Generic LU, QR, characteristic polynomial and eigenvalues](../modules/linear-algebra.md#generic-lu-qr-characteristic-polynomial-and-eigenvalues) · `Matrix<T>.Ldlt` |
| One-sided Jacobi SVD | Numerical thin SVD, singular values, rank, condition number | [Generic LU, QR, characteristic polynomial and eigenvalues](../modules/linear-algebra.md#generic-lu-qr-characteristic-polynomial-and-eigenvalues) · `Matrix<double>.SVD` |
| Exact SVD of a rational matrix | Square-root singular values and vectors of `Matrix<Rational>`, `null` without closed forms | [Generic LU, QR, characteristic polynomial and eigenvalues](../modules/linear-algebra.md#generic-lu-qr-characteristic-polynomial-and-eigenvalues) · `Matrix<Rational>.SVD` |
| Squared singular values (exact) | Exact rational eigen-system of A-transpose A | [Generic LU, QR, characteristic polynomial and eigenvalues](../modules/linear-algebra.md#generic-lu-qr-characteristic-polynomial-and-eigenvalues) · `Matrix<Rational>.SquaredSingularValues` |
| Generic characteristic polynomial | Berkowitz over any ring | [Generic LU, QR, characteristic polynomial and eigenvalues](../modules/linear-algebra.md#generic-lu-qr-characteristic-polynomial-and-eigenvalues) · `Matrix<T>.CharacteristicPolynomial` |

## AdvancedFunctions

| Feature / algorithm | What it does | Where |
|---|---|---|
| Gamma function (Lanczos approximation) | Gamma for real and complex arguments, reflection formula for negative values | [Gamma and beta functions](../modules/advanced-functions.md#gamma-and-beta-functions) · `SpecialFunctions.Gamma` |
| Log-gamma, factorial | Logarithm of the gamma function; factorial extension | [Gamma and beta functions](../modules/advanced-functions.md#gamma-and-beta-functions) · `SpecialFunctions.LogGamma` |
| Beta function and regularised incomplete beta | Euler beta integral, incomplete beta ratio I_x(a,b) | [Gamma and beta functions](../modules/advanced-functions.md#gamma-and-beta-functions) · `SpecialFunctions.IncompleteBeta` |
| Legendre polynomials | Three-term recurrence evaluation | [Orthogonal polynomials](../modules/advanced-functions.md#orthogonal-polynomials) · `SpecialFunctions.LegendreP` |
| Associated Legendre functions | P_n^m(x) | [Orthogonal polynomials](../modules/advanced-functions.md#orthogonal-polynomials) · `SpecialFunctions.AssociatedLegendreP` |
| Hermite polynomials (physicists') | H_n(x) by recurrence | [Orthogonal polynomials](../modules/advanced-functions.md#orthogonal-polynomials) · `SpecialFunctions.HermiteH` |
| Laguerre polynomials | L_n(x) by recurrence | [Orthogonal polynomials](../modules/advanced-functions.md#orthogonal-polynomials) · `SpecialFunctions.LaguerreL` |
| Chebyshev polynomials of the first and second kind | T_n and U_n | [Orthogonal polynomials](../modules/advanced-functions.md#orthogonal-polynomials) · `SpecialFunctions.ChebyshevT`, `ChebyshevU` |
| Pochhammer symbol (rising factorial), binomial coefficient | Rising factorial and binomial as double | [Orthogonal polynomials](../modules/advanced-functions.md#orthogonal-polynomials) · `SpecialFunctions.Pochhammer`, `Binomial` |
| Confluent hypergeometric function 1F1 (Kummer) | Series with Kummer transformation for negative arguments | [Hypergeometric series](../modules/advanced-functions.md#hypergeometric-series) · `SpecialFunctions.ConfluentHypergeometric1F1` |
| Gauss hypergeometric function 2F1 | Series plus analytic continuation by the six argument maps | [Hypergeometric series](../modules/advanced-functions.md#hypergeometric-series) · `SpecialFunctions.GaussHypergeometric2F1` |
| Analytic continuation along the hypergeometric ODE | Taylor stepping to reach logarithmic cases and the cut | [Hypergeometric series](../modules/advanced-functions.md#hypergeometric-series) · `SpecialFunctions.GaussHypergeometric2F1` |
| Pfaff and Kummer transformations | Argument transformations to speed convergence | [Hypergeometric series](../modules/advanced-functions.md#hypergeometric-series) · `RationalSpecialFunctions` |
| Gauss's summation theorem | 2F1 at z = 1 | [Hypergeometric series](../modules/advanced-functions.md#hypergeometric-series) · `GaussHypergeometric2F1` |
| Arbitrary-precision hypergeometric functions | Rational-argument 1F1 and 2F1 to a chosen number of digits | [Hypergeometric series](../modules/advanced-functions.md#hypergeometric-series) · `RationalSpecialFunctions.GaussHypergeometric2F1` |
| Complete elliptic integral K (AGM) | First-kind complete elliptic integral via arithmetic-geometric mean | [Elliptic integrals and Bessel functions](../modules/advanced-functions.md#elliptic-integrals-and-bessel-functions) · `SpecialFunctions.EllipticK` |
| Bessel functions J, Y (integer and real order) | Series, plus Hankel asymptotics for large arguments | [Elliptic integrals and Bessel functions](../modules/advanced-functions.md#elliptic-integrals-and-bessel-functions) · `BesselJ`, `BesselY` |
| Modified Bessel functions I, K | Modified Bessel functions of the first and second kind | [Elliptic integrals and Bessel functions](../modules/advanced-functions.md#elliptic-integrals-and-bessel-functions) · `BesselI`, `BesselK` |
| Spherical Bessel (half-integer order) | Closed forms for half-integer orders | [Elliptic integrals and Bessel functions](../modules/advanced-functions.md#elliptic-integrals-and-bessel-functions) · `BesselJ` |
| Hankel asymptotic expansion | Large-argument expansion for Bessel functions | [Elliptic integrals and Bessel functions](../modules/advanced-functions.md#elliptic-integrals-and-bessel-functions) · `RationalSpecialFunctions.BesselJ` |
| Complex-order, complex-argument Bessel and Hankel functions | J, Y, I, K, H1, H2 on the complex plane with branch cut | [Elliptic integrals and Bessel functions](../modules/advanced-functions.md#elliptic-integrals-and-bessel-functions) · `SpecialFunctions.HankelH1`, `HankelH2` |
| Zeta, beta, erfi and elliptic integrals of complex arguments | Any precision, with documented branch cuts | [Zeta, beta, erfi and elliptic integrals of complex arguments](../modules/advanced-functions.md#zeta-beta-erfi-and-elliptic-integrals-of-complex-arguments) · `RationalSpecialFunctions` |
| Special functions of complex arguments in arbitrary precision | Bessel, ${}_1F_1$, $U$, ${}_2F_1$, gamma family, erf, Ei, incomplete gamma, polylogarithm to a requested number of decimals | [Gamma family of complex arguments](../modules/advanced-functions.md#gamma-family-exponential-integrals-and-polylogarithm-of-complex-arguments) · `RationalSpecialFunctions.GaussHypergeometric2F1`, `Polylogarithm` |
| Error function and complementary error function | erf, erfc and inverse error function | [Error function, zeta functions, digamma](../modules/advanced-functions.md#error-function-zeta-functions-digamma) · `SpecialFunctions.ErrorFunction`, `InverseErrorFunction` |
| Complete elliptic integral E | Second-kind complete elliptic integral | [Error function, zeta functions, digamma](../modules/advanced-functions.md#error-function-zeta-functions-digamma) · `SpecialFunctions.EllipticE` |
| Riemann zeta and Hurwitz zeta (Borwein acceleration) | Zeta functions with functional equation for negative s | [Error function, zeta functions, digamma](../modules/advanced-functions.md#error-function-zeta-functions-digamma) · `SpecialFunctions.RiemannZeta` |
| Digamma function | psi = Gamma'/Gamma by Stirling series | [Error function, zeta functions, digamma](../modules/advanced-functions.md#error-function-zeta-functions-digamma) · `SpecialFunctions.Digamma` |
| Jacobi elliptic functions sn, cn, dn | By descending Landen transformation | [Error function, zeta functions, digamma](../modules/advanced-functions.md#error-function-zeta-functions-digamma) · `SpecialFunctions` |
| Bernoulli numbers, harmonic numbers, Euler-Mascheroni constant | Exact special numbers | [Error function, zeta functions, digamma](../modules/advanced-functions.md#error-function-zeta-functions-digamma) · `RationalSpecialFunctions.Bernoulli`, `Harmonic`, `EulerGamma` |
| Arbitrary-precision special functions | Gamma, erf, zeta, Bessel, elliptic K/E with a digits argument | [Exact vs. approximate](../modules/advanced-functions.md#exact-vs-approximate) · `RationalSpecialFunctions` |
| Special-function registration | Makes gamma, erf, zeta, Bessel, elliptic names evaluable in expressions | [Installation / namespaces](../modules/advanced-functions.md#installation--namespaces) · `SpecialFunctionRegistration` |

## Formulas

| Feature / algorithm | What it does | Where |
|---|---|---|
| Symbolic differentiation (sum, product, quotient, chain, power rule) | Strict derivative of expression trees with tidy results | [Differentiation](../modules/formulas.md#differentiation) · `SymbolicDerivative`, `DifferentiateStrict` |
| Higher-order and partial derivatives | n-th derivative and mixed partial derivatives by variable orders | [Differentiation](../modules/formulas.md#differentiation) · `PartialDerivative` |
| Symbolic indefinite integration (rule engine) | Linearity, power rule, substitution, partial fractions, integration by parts, verified by differentiation | [Indefinite integrals](../modules/formulas.md#indefinite-integrals) · `SymbolicIntegral`, `IntegrateStrict` |
| Constant of integration | Fresh variable C1, C2, ... added to antiderivatives | [Indefinite integrals](../modules/formulas.md#indefinite-integrals) · `IntegrateStrict` |
| Definite integral (fundamental theorem of calculus) | Exact value F(b) - F(a) | [Definite and multiple integrals](../modules/formulas.md#definite-and-multiple-integrals) · `IntegrationBounds`, `CalculusExtensions.Bounds` |
| Removable singularity handling | Splits the interval at removable points using one-sided limits | [Definite and multiple integrals](../modules/formulas.md#definite-and-multiple-integrals) · `DefiniteIntegral` |
| Continuity of definite integrals with letters | Conditions under which F(b) - F(a) holds, such as a < 0 or a > 1 | [Indefinite integrals](../modules/calculus.md) · `DefiniteIntegral.Continuity` |
| Conditions of an integral formula with letters | k != 0 where the antiderivative divides by k | [Indefinite integrals](../modules/calculus.md) · `DefiniteIntegral.FormulaRequirements` |
| Improper-integral detection | Rejects poles and gaps in the integration interval | [Definite and multiple integrals](../modules/formulas.md#definite-and-multiple-integrals) · `DefiniteIntegral` |
| Multiple (iterated) integrals | Double and triple integrals with variable bounds, regions between curves | [Definite and multiple integrals](../modules/formulas.md#definite-and-multiple-integrals) · `MultipleIntegral`, `IntegrationBounds.Region` |
| Adaptive Gauss-Kronrod quadrature fallback | Numerical G7/K15 nested integration with error estimate | [Definite and multiple integrals](../modules/formulas.md#definite-and-multiple-integrals) · `MultipleIntegralWithError` |

## Calculus

| Feature / algorithm | What it does | Where |
|---|---|---|
| Calculus of variations | Euler-Lagrange equations with steps (several functions and derivatives), cyclic and Beltrami first integrals, natural and transversality conditions, isoperimetric multiplier, first and second variation, Legendre condition | [Calculus of variations](../modules/calculus.md#calculus-of-variations) · `Variational.Functional` |
| Unknown functions as objects (variational problems) | `Variational.Functional([r, phi], ...)`, `Derivative(phi, 1)`, `Momentum(phi)`, `Subject(G, mu)` | [Calculus of variations](../modules/calculus.md#calculus-of-variations) · `Variational`, `VariationalProblem` |
| Trigonometric identities | Expand angles of sums and multiples, reduce products and powers to multiple angles, simplify to the shortest form (identities give 0) | [Trigonometric identities](../modules/calculus.md#trigonometric-identities) · `TrigExpand`, `TrigReduce`, `TrigSimplify` |
| Symbolic differentiation | Sum, product, quotient, power, chain rule and table derivatives, gradient, Jacobian, Hessian | [Differentiation](../modules/calculus.md#differentiation) · `SymbolicDifferentiation, FluentCalculus` |
| Higher derivatives and Leibniz rule | n-th derivative, closed forms for exp, sin, cos, powers | [Differentiation](../modules/calculus.md#differentiation) · `HigherDerivatives.NthDerivative, LeibnizRule` |
| Taylor and Maclaurin series | Exact Taylor polynomials and coefficients, standard series | [Taylor and Maclaurin series](../modules/calculus.md#taylor-and-maclaurin-series) · `TaylorSeries.Expand, Coefficients, MaclaurinSeries` |
| Curve discussion (Kurvendiskussion) | Domain, symmetry, periodicity, zeros, poles, asymptotes, monotonicity, extrema, inflection points with steps | [Extrema and curve discussion](../modules/calculus.md#extrema-and-curve-discussion) · `CurveAnalysis.AnalyzeFunction` |
| Asymptotes (vertical, horizontal, oblique) | Poles from one-sided limits and slanted asymptotes from limits at infinity | [Extrema and curve discussion](../modules/calculus.md#extrema-and-curve-discussion) · `CurveAnalysis` |
| Higher-derivative test for extrema | Classifies stationary points by the first non-vanishing derivative | [Extrema and curve discussion](../modules/calculus.md#extrema-and-curve-discussion) · `CurveAnalysis, DifferentialCalculus.ClassifyExtremum` |
| Tangent, normal, curvature, osculating circle | Tangent and normal lines, signed curvature, osculating circle, arc length | [Extrema and curve discussion](../modules/calculus.md#extrema-and-curve-discussion) · `DifferentialCalculus.Curvature, ArcLength` |
| Newton's method and secant method | Numerical root finding on double | [Extrema and curve discussion](../modules/calculus.md#extrema-and-curve-discussion) · `NumericalMethods` |
| Antiderivative rule engine | Power rule, linearity, table entries, substitution, products of trig functions, verified by differentiation | [Integration](../modules/calculus.md#integration) · `Antiderivatives.TryIntegrate, Integration.Antiderivative` |
| Partial fraction integration | Integrates rational functions via exact partial fractions | [Integration](../modules/calculus.md#integration) · `Antiderivatives` |
| Integration by parts (LIATE) and u-substitution | Parts and substitution as explicit helpers | [Integration](../modules/calculus.md#integration) · `Integration.IntegrateByParts, IntegrateBySubstitution` |
| Definite integral (fundamental theorem) | Exact definite integral from an antiderivative | [Integration](../modules/calculus.md#integration) · `DefiniteIntegral.Compute` |
| Risch algorithm | Decides elementary integrability for transcendental elementary functions, or proves non-elementarity | [Risch algorithm (fallback)](../modules/calculus.md#risch-algorithm-fallback) · `RischIntegration.Integrate` |
| Trigonometric and root integrals | Half-angle, sine, cosine, tangent and root substitutions, exact reduction for roots of quadratics, parallel Risch method (Risch-Norman) for mixtures | [Trigonometric functions and roots](../modules/calculus.md#trigonometric-functions-and-roots) · `Antiderivatives.TryIntegrate` |
| Hermite reduction | Splits the rational part off an integrand in a differential field | [Risch algorithm (fallback)](../modules/calculus.md#risch-algorithm-fallback) · `RischIntegration` |
| Rothstein-Trager residue criterion and Rioboo arctangent form | Logarithmic part of the integral, real arctan form without jumps | [Risch algorithm (fallback)](../modules/calculus.md#risch-algorithm-fallback) · `RischIntegration` |
| Risch differential equation | Solves y' + f y = g for exponential and log extensions | [Risch algorithm (fallback)](../modules/calculus.md#risch-algorithm-fallback) · `RischIntegration` |
| Non-elementary integral proofs | Shows that e^(x^2), e^x/x, 1/ln x have no elementary antiderivative | [Risch algorithm (fallback)](../modules/calculus.md#risch-algorithm-fallback) · `RischOutcome.NotElementary` |
| Integral tables and pattern rules | Table-driven integrals, trigonometric, hyperbolic, Weierstrass and Euler substitutions, reduction formulas | [Risch algorithm (fallback)](../modules/calculus.md#risch-algorithm-fallback) · `IntegralTables, IntegralRules, TransformationRules` |
| Special-function integrals | Error function, Fresnel, elliptic, Gaussian and Bessel moment integrals, Dirichlet integral | [Risch algorithm (fallback)](../modules/calculus.md#risch-algorithm-fallback) · `SpecialFunctionIntegrals` |
| Trapezoidal and Simpson rule (adaptive) | Newton-Cotes quadrature with error estimates | [Numerical integration](../modules/calculus.md#numerical-integration) · `NumericalIntegration` |
| Gauss-Legendre quadrature | n-node Gaussian quadrature | [Numerical integration](../modules/calculus.md#numerical-integration) · `GaussianQuadrature` |
| Romberg integration and Monte Carlo | Extrapolated quadrature and seeded random sampling | [Numerical integration](../modules/calculus.md#numerical-integration) · `NumericalIntegration` |
| Integral applications | Areas, volumes of revolution, arc length, surface area, centroids, moments of inertia, work | [Numerical integration](../modules/calculus.md#numerical-integration) · `IntegralApplications` |
| Improper integrals with convergence decision | Infinite bounds and singularities via limits, p-integral comparison test | [Improper integrals](../modules/calculus.md#improper-integrals) · `ImproperIntegrals.Evaluate` |
| Improper integrals with letters as bounds | $\int_a^\infty$, $\int_0^a$ with symbolic bounds, order and continuity proven from domains | [Improper integrals](../modules/calculus.md#improper-integrals) · `ImproperIntegrals.EvaluateBetween` |
| Tanh-sinh (double-exponential) quadrature | Numerical value of convergent improper pieces | [Improper integrals](../modules/calculus.md#improper-integrals) · `ImproperIntegrals` |
| Dirichlet test for oscillating integrals | Convergence of oscillating integrals, Wynn epsilon extrapolation of the value | [Improper integrals](../modules/calculus.md#improper-integrals) · `ImproperIntegrals` |
| Sequences and limits | Arithmetic, geometric, harmonic, factorial and Fibonacci sequences, limit estimates | [Sequences and infinite series](../modules/calculus.md#sequences-and-infinite-series) · `Sequences` |
| Convergence tests for series | Ratio, root, Raabe/Gauss, integral, comparison, limit comparison, Leibniz and term tests | [Sequences and infinite series](../modules/calculus.md#sequences-and-infinite-series) · `InfiniteSeries, SeriesAnalysis.Test` |
| Series acceleration (Aitken, Shanks, Euler, Richardson) | Extrapolation of partial sums | [Sequences and infinite series](../modules/calculus.md#sequences-and-infinite-series) · `InfiniteSeries` |
| Geometric and telescoping sums | Exact sum of geometric and telescoping rational series | [Sequences and infinite series](../modules/calculus.md#sequences-and-infinite-series) · `SeriesAnalysis.Sum` |
| Rational series via digamma and zeta | Exact sums of rational and alternating rational terms using psi and Hurwitz zeta, elementary forms for conjugate and real irrational pole pairs | [Sequences and infinite series](../modules/calculus.md#sequences-and-infinite-series) · `SeriesAnalysis.Sum` |
| Power series with a parametric ratio | $\sum x^n P(n)/Q(n)$ in logarithms and polylogarithms with the conditions of convergence; irrational $x$ checked | [Sequences and infinite series](../modules/calculus.md#sequences-and-infinite-series) · `SeriesAnalysis.SumCases` |
| Power series radius of convergence | Radius and end-point tests, series with gaps | [Sequences and infinite series](../modules/calculus.md#sequences-and-infinite-series) · `PowerSeries` |
| Limits (L'Hopital, algebra of limits) | One-sided limits and limits at infinity, indeterminate forms, squeeze theorem | [Limits](../modules/calculus.md#limits) · `Limits` |
| Wave equation, unequal Robin ends | Enclosed eigenvalues, forcing near resonance | [PDEs](../modules/calculus.md) · `BoundaryValueProblems.WaveEquation` |
| Limits with letters | One value per case of the signs of the letters, with conditions; orders of growth compared symbolically (a^x/b^x, sin(ax)/sin(bx)) | [Limits](../modules/calculus.md#limits) · `Limits.LimitCases`, `LimitAtInfinityCases` |
| Laplace transform | Table plus theorems: shifting, scaling, differentiation, integration, convolution, Heaviside and Dirac delta | [Laplace transform](../modules/calculus.md#laplace-transform) · `Transforms.Laplace` |
| Laplace transform of periodic functions | Transform from one period | [Laplace transform](../modules/calculus.md#laplace-transform) · `Laplace.Periodic` |
| Laplace transform with division by t, ln, erf | Integration over s for f(t)/t, logarithm and error function entries | [Laplace transform](../modules/calculus.md#laplace-transform) · `Transforms.Laplace` |
| Inverse Laplace transform | Partial fractions with exact poles, residues, complex pairs, delays, cubic factors | [Inverse transform by partial fractions](../modules/calculus.md#inverse-transform-by-partial-fractions) · `Laplace.InverseTransform` |
| Integrals with letters | Antiderivatives of rational functions by cases, improper integrals with signs from domains and assumptions, Gaussian and Dirichlet integrals | [Limits](../modules/calculus.md#limits) · `Antiderivatives.IntegrateCases`, `ImproperIntegrals.Evaluate` |
| Special inverse Laplace pairs | $e^{-a\sqrt s}$, fractional powers, roots of quadratics, arctangent, logarithms | [Laplace transform](../modules/calculus.md#laplace-transform) · `Laplace.InverseTransform` |
| Fourier transform of damped functions | Letters as decay rates; Gaussian over a quadratic | [Calculus](../modules/calculus.md) · `Transforms.Fourier.Transform` |
| Elliptic integrals with a trigonometric pole | Third kind for $1/((a+b\sin x)\sqrt{1-m\sin^2x})$ and the cosine form | [Calculus](../modules/calculus.md) · `Expression.Integrate` |
| Region of convergence | Sufficient abscissa of a Laplace transform | [Laplace transform](../modules/calculus.md#laplace-transform) · `Laplace.ConvergenceAbscissa` |
| Parameters in transforms and residues | Inverse Laplace and Z-transforms, Fourier transforms, residues, real integrals (`RealIntegralCases`) and Möbius fixed points with letters as coefficients, one case per sign | [Parameters](../modules/calculus.md#parameters-in-transforms-and-residues) · `Transforms.Laplace.InverseCases` |
| Fourier transforms of sech, tanh, 1/\|t\| and ln\|t\| | Table pairs with linear arguments, as distributions where needed | [Fourier transform](../modules/calculus.md#fourier-transform) · `Transforms.Fourier.Transform` |
| Residues at essential singularities | Exact residue and principal part for exp, sin and cos of a + c/(z-z0)^k times Laurent polynomials, exp also over one linear factor; Bessel values for exp(az + b/z) | [Singularities](../modules/calculus.md) · `ComplexAnalysis.ResidueCalculus.ResidueAt` |
| Residues with letters in meromorphic quotients | Quotients of entire functions with letters; the condition on the pole order is named | [Singularities](../modules/calculus.md) · `ComplexAnalysis.ResidueCalculus.ResidueAt` |
| Laplace solution of initial value problems | Linear ODEs with constant coefficients by Laplace transform, self-verifying | [Initial value problems](../modules/calculus.md#initial-value-problems) · `Laplace.SolveInitialValueProblem` |
| Fourier series | Closed-form coefficients in n (also rational and logarithmic functions of cos and sin), complex form, Parseval identity, piecewise functions | [Fourier series](../modules/calculus.md#fourier-series) · `FourierSeries` |
| Fourier transform | Table and rules: shift, scaling, modulation, duality, derivative, convolution, absolute values, sinc type and improper rational functions | [Fourier transform](../modules/calculus.md#fourier-transform) · `Transforms.Fourier` |
| Fourier transform by residues (Jordan's lemma) | Rational functions, principal values at real poles, sums over roots without simple form, letters as coefficients | [Fourier transform](../modules/calculus.md#fourier-transform) · `Transforms.Fourier` (`TransformCases`) |
| Z-transform | Table and rules: damping, delay, advance, multiplication by n | [Z-transform](../modules/calculus.md#z-transform) · `Transforms.ZTransform` |
| Inverse Z-transform and difference equations | Partial fractions of F(z)/z; linear recurrences with initial values | [Z-transform](../modules/calculus.md#z-transform) · `ZTransform.SolveDifferenceEquation` |
| First-order ODEs | Separable, linear, Bernoulli, exact, Riccati, Clairaut | [Ordinary differential equations](../modules/calculus.md#ordinary-differential-equations) · `FirstOrderODE, OrdinaryDifferentialEquations` |
| Linear ODEs with constant coefficients | Characteristic polynomial roots, repeated and complex roots | [Ordinary differential equations](../modules/calculus.md#ordinary-differential-equations) · `LinearODESolver` |
| ODE solvers in your own variables | `SolveSeparable(f, g, x, y)`, `SolveExact(M, N, x, y)`, `FindParticularSolution(ode, x)` | [Ordinary differential equations](../modules/calculus.md#ordinary-differential-equations) · `OrdinaryDifferentialEquations` / `LinearODESolver` |
| Euler and Runge-Kutta numerical ODE methods | Euler, RK4, implicit Euler, Runge-Kutta-Fehlberg in rational arithmetic | [Ordinary differential equations](../modules/calculus.md#ordinary-differential-equations) · `OrdinaryDifferentialEquations` |
| PDE classification | Elliptic, parabolic, hyperbolic by discriminant, also at a point | [Partial differential equations](../modules/calculus.md#partial-differential-equations) · `PartialDifferentialEquations.ClassifyPDE` |
| Heat, wave and Laplace equations | Separation of variables with Fourier series | [Partial differential equations](../modules/calculus.md#partial-differential-equations) · `HeatEquation, WaveEquation, LaplaceEquation` |
| PDEs by finite differences | Crank-Nicolson, an energy-preserving step for waves, five-point stencil with conjugate gradients; variable coefficients | [Numerical Analysis](../modules/numerical-analysis.md#partial-differential-equations-by-finite-differences) · `ParabolicEquations.Solve`, `WaveEquations.Solve`, `EllipticEquations.Solve` |
| Nonlinear equations in integer unknowns | All solutions by residues, divisors or a search with proven bounds | [Nonlinear equations](solving.md#nonlinear-equations) · `Solver.Solve` |
| Constraint propagation (Sudoku, queens, timetables) | Integer unknowns with few values that must differ: all solutions or the best one | [Puzzles and plans](solving.md#puzzles-and-plans) · `Condition.AllDifferent`, `Domain.Between` |
| Global optima of polynomials and quotients in several unknowns | Proof that an optimum exists, then exact comparison of all critical points inside and on the boundary | [Largest and smallest values](solving.md#largest-and-smallest-values) · `Solver.Minimize, Solver.Maximize` |
| Optima on whole rays and lines | Problems that do not change under scaling or along a direction: one unknown less, proven value | [Largest and smallest values](solving.md#largest-and-smallest-values) · `Solver.Minimize` |
| Integer points on parabolas and pairs of lines | All solutions of equations such as $y = x^2$ or $x^2 = y^2$ as polynomials in a parameter | [Nonlinear equations](solving.md#nonlinear-equations) · `Solver.Solve, SolutionPoint.At` |
| Families of integer solutions (generalised Pell equation) | All solutions of $ax^2 + bxy + cy^2 + dx + ey + f = 0$ with a positive non-square $b^2 - 4ac$ as formulas with a parameter, single members exactly | [Nonlinear equations](solving.md#nonlinear-equations) · `Solver.Solve`, `SolutionPoint.At` |
| Linear conditions with "or", "not" and ≠ (satisfiability modulo linear arithmetic) | Example point, proof that there is none, or optimum, for real and integer unknowns | [Alternatives](solving.md#alternatives) · `Solver.Solve`, `Solver.Minimize` |
| Yes-or-no unknowns together with numbers | 0/1 unknowns as numbers and as conditions: fixed costs, selections, "if … then" | [Yes-or-no unknowns](solving.md#yes-or-no-unknowns) · `SymbolScope.Binary`, `Implies` |
| Linear differential equations with letters as coefficients | Damped, driven and coupled oscillators, beams on elastic foundations: one solution per sign with its conditions, resonance | [Parameters as coefficients](solving.md#parameters-as-coefficients) · `Solver.Differential, DifferentialSolution.Cases, DifferentialSolution.For` |
| Recognition of the type of a differential equation | Linear, Bernoulli, separable, exact, homogeneous, Cauchy-Euler; initial and boundary values, checked by substitution | [Differential equations](solving.md#differential-equations) · `Solver.Differential` |
| Systems of differential equations | Closed form for linear systems with constant coefficients, otherwise numerical values | [Systems](solving.md#systems) · `Solver.DifferentialSystem` |
| Linear systems of differential equations with letters as coefficients | Every function from the characteristic equation of the matrix, with conditions and cases | [Systems](solving.md#systems) · `Solver.DifferentialSystem, DifferentialSystemSolution.For` |
| Adaptive Dormand-Prince method | Numerical solution of initial value problems without closed form | [Differential equations](solving.md#differential-equations) · `DifferentialSolution.ValueAt` |
| Integration with dense output and events | Dormand-Prince in any floating point type, zero crossings with direction, touches, terminal events (numerical) | [Adaptive integration with dense output and events](../modules/calculus.md#adaptive-integration-with-dense-output-and-events) · `AdaptiveIntegrator` |
| Linear ODE systems with matrix exponential | Variation of constants for x' = Ax + b(t) | [Systems, series solutions and boundary value problems](../modules/calculus.md#systems-series-solutions-and-boundary-value-problems) · `BoundaryValueProblems` |
| Frobenius method | Series solutions at regular singular points, indicial equation, logarithmic second solution | [Systems, series solutions and boundary value problems](../modules/calculus.md#systems-series-solutions-and-boundary-value-problems) · `BoundaryValueProblems.Frobenius, FrobeniusSecondSolution` |
| Frobenius with irrational or complex indicial roots | Exact series in a quadratic field | [Systems, series solutions and boundary value problems](../modules/calculus.md#systems-series-solutions-and-boundary-value-problems) · `FrobeniusRadical` |
| Sturm-Liouville problems | Eigenvalues and eigenfunctions with Dirichlet, Neumann, periodic conditions | [Systems, series solutions and boundary value problems](../modules/calculus.md#systems-series-solutions-and-boundary-value-problems) · `BoundaryValueProblems.SturmLiouville` |
| Heat equation with different Robin ratios | Time-dependent data, enclosed eigenvalues, truncated series | [Boundary values](../modules/calculus.md#boundary-values-dalembert-and-the-laplace-equation) · `BoundaryValueProblems.HeatEquation` |
| Heat and wave equations with time-dependent Robin data | Sources and end values depending on t for Robin ends of equal ratio | [Boundary values](../modules/calculus.md#boundary-values-dalembert-and-the-laplace-equation) · `BoundaryValueProblems.HeatEquation, WaveEquation` |
| Cauchy-Euler eigenvalues with mixed ends | Transcendental eigenvalue equation and enclosed eigenvalues for alpha != 1 | [Boundary values](../modules/calculus.md#boundary-values-dalembert-and-the-laplace-equation) · `BoundaryValueProblems.SturmLiouvilleCauchyEuler` |
| Eigenfunction expansions | Orthonormal eigenfunctions of constant-coefficient and Cauchy-Euler problems, coefficients of a function | [Boundary values](../modules/calculus.md#boundary-values-dalembert-and-the-laplace-equation) · `BoundaryValueProblems.SturmLiouvilleBasis`, `SturmLiouvilleCauchyEuler` |
| Certified Sturm-Liouville eigenvalues | Proven bounds with variable coefficients, also at singular ends (Bessel, Legendre) with periodic conditions and on infinite intervals: Prüfer count, trace of the monodromy, Taylor integration in interval arithmetic, bisection | [Boundary values](../modules/calculus.md#boundary-values-dalembert-and-the-laplace-equation) · `BoundaryValueProblems.SturmLiouvilleCertified`, `SturmLiouvillePeriodicCertified` |
| Robin conditions and Prufer angle eigenvalue count | Certified eigenvalue enclosures for Robin ends | [Systems, series solutions and boundary value problems](../modules/calculus.md#systems-series-solutions-and-boundary-value-problems) · `RobinCondition, SturmLiouville` |
| Separation of variables | Sine-series solution of heat and wave equations on an interval | [Systems, series solutions and boundary value problems](../modules/calculus.md#systems-series-solutions-and-boundary-value-problems) · `BoundaryValueProblems` |
| Inhomogeneous and Neumann boundary values | Steady-state splitting for heat and wave equations | [Boundary values, d'Alembert and the Laplace equation](../modules/calculus.md#boundary-values-dalembert-and-the-laplace-equation) · `EndCondition, SeparatedSolution` |
| d'Alembert's formula | Travelling-wave solution of the wave equation on the line | [Boundary values, d'Alembert and the Laplace equation](../modules/calculus.md#boundary-values-dalembert-and-the-laplace-equation) · `BoundaryValueProblems` |
| Laplace equation on a rectangle and disk | Series solution, Poisson kernel solution in polar coordinates | [Boundary values, d'Alembert and the Laplace equation](../modules/calculus.md#boundary-values-dalembert-and-the-laplace-equation) · `BoundaryValueProblems` |
| Symbolic special functions | Gamma, beta, erf, Bessel, Legendre, Hermite, Laguerre, Chebyshev, hypergeometric, elliptic as expressions | [Special-function equations](../modules/calculus.md#special-function-equations) · `SpecialFunctions` |
| Partial derivatives, gradient, Hessian, Laplacian | Multivariable differential operators | [Multivariable functions](../modules/calculus.md#multivariable-functions) · `MultivariableFunction, f.Gradient, f.Hessian, f.Laplacian` |
| Critical points of multivariable functions | Exact solving of grad f = 0 by elimination and resultants; Newton fallback | [Multivariable functions](../modules/calculus.md#multivariable-functions) · `MultivariableExtrema.CriticalPoints` |
| Second-derivative test (Sylvester's criterion) | Classifies minimum, maximum, saddle via Hessian minors | [Multivariable functions](../modules/calculus.md#multivariable-functions) · `HessianMatrix.ClassifyCriticalPoint` |
| Numerical multiple integration | Midpoint, Monte Carlo, adaptive, polar, cylindrical, spherical | [Multivariable functions](../modules/calculus.md#multivariable-functions) · `MultipleIntegration` |
| Lagrange multipliers | Constrained extrema by Newton or exact elimination | [Lagrange multipliers](../modules/calculus.md#lagrange-multipliers) · `LagrangeOptimization, MultivariableExtrema.Lagrange` |
| Bordered Hessian test | Classifies constrained extrema | [Lagrange multipliers](../modules/calculus.md#lagrange-multipliers) · `LagrangeOptimization` |
| Iterated integrals (Fubini) and coordinate change | Double and triple integrals, Jacobians, mass, center of mass, moments of inertia | [Multiple integrals](../modules/calculus.md#multiple-integrals) · `IteratedIntegrals` |
| Adaptive Gauss-Kronrod quadrature | G7/K15 nested quadrature with error estimate | [Multiple integrals](../modules/calculus.md#multiple-integrals) · `MultipleIntegralResult` |
| Gradient, divergence, curl, Laplacian | Vector differential operators, scalar curl in the plane | [Vector calculus](../modules/calculus.md#vector-calculus) · `VectorField, VectorCalculus` |
| Curvilinear coordinate systems | Scale factors, metric, volume and surface elements, orthogonal differential operators | [Curvilinear coordinates](../modules/calculus.md#curvilinear-coordinates) · `CoordinateSystem` |
| Polar, cylindrical, spherical coordinates | Predefined systems with operators in those coordinates | [Curvilinear coordinates](../modules/calculus.md#curvilinear-coordinates) · `CoordinateSystem.Polar, Cylindrical, Spherical` |
| Non-orthogonal coordinates (covariant and contravariant) | Christoffel symbols, inverse metric, contravariant operators | [Curvilinear coordinates](../modules/calculus.md#curvilinear-coordinates) · `CoordinateSystem.Christoffel, ContravariantDivergence` |
| Line, surface and volume integrals | Scalar and vector integrals over parametrised curves, surfaces, solids, flux | [Line and surface integrals](../modules/calculus.md#line-and-surface-integrals) · `FieldIntegrals` |
| Green, Stokes, Gauss divergence theorems | Verifies both sides with boundary parametrisation | [Integral theorems](../modules/calculus.md#integral-theorems) · `IntegralTheorems, TheoremCheck` |
| Complex functions as real and imaginary parts | Splits f(z) into u and v symbolically | [Complex analysis](../modules/calculus.md#complex-analysis) · `ComplexFunction.FromExpression` |
| Variable objects in calculus applications | Substitutions, integral applications and complex functions with `Var.New()` variables, no names | [Variables as objects](../modules/calculus.md#variables-as-objects) · `ComplexAnalysis.ComplexFunction.FromExpression` |
| Cauchy-Riemann equations | Tests complex differentiability and holomorphy | [Cauchy–Riemann equations and holomorphy](../modules/calculus.md#cauchyriemann-equations-and-holomorphy) · `ComplexAnalysis.CauchyRiemann, IsHolomorphicAt` |
| Harmonic functions and harmonic conjugate | Finds harmonic conjugates; Poisson integral for the disk | [Cauchy–Riemann equations and holomorphy](../modules/calculus.md#cauchyriemann-equations-and-holomorphy) · `HarmonicFunctions.FindHarmonicConjugate, PoissonIntegral` |
| Mobius (linear fractional) transformations | Composition, inverse, fixed points, cross ratio, map through three points, classification | [Möbius transformations](../modules/calculus.md#möbius-transformations) · `ComplexAnalysis.MobiusTransformation, SymbolicMobiusTransformation` |
| Conformal mappings | Exponential, logarithmic, power, square root, Joukowsky, Cayley maps | [Möbius transformations](../modules/calculus.md#möbius-transformations) · `ConformalMappings` |
| Laurent series | Exact Laurent expansion of rational functions, also at infinity | [Laurent series and singularities](../modules/calculus.md#laurent-series-and-singularities) · `ComplexAnalysis.Laurent, LaurentAt` |
| Classification of singularities | Removable, pole (order), essential, point at infinity | [Laurent series and singularities](../modules/calculus.md#laurent-series-and-singularities) · `ClassifySingularity` |
| Radius of convergence of complex series | Distance to the nearest pole | [Laurent series and singularities](../modules/calculus.md#laurent-series-and-singularities) · `ComplexSeries.RadiusOfConvergence` |
| Complex logarithm and powers (branches) | Multivalued logarithm, roots, principal branch | [Logarithm and powers](../modules/calculus.md#logarithm-and-powers) · `ComplexAnalysis.Branches` |
| Complex special functions | Gamma, zeta, erf, Lambert W, Weierstrass p function with periods by AGM | [Special functions of a complex argument](../modules/calculus.md#special-functions-of-a-complex-argument) · `SpecialComplexFunctions` |
| Contour integration (numerical) | Simpson line integrals, trapezoidal circle integrals | [Special functions of a complex argument](../modules/calculus.md#special-functions-of-a-complex-argument) · `ComplexIntegration` |
| Residues | Exact residues at poles of rational times exponential functions (also complex exponents), cubic and binomial factors, poles given by radicals, also mixed with binomial factors in one field | [Residues](../modules/calculus.md#residues) · `ComplexAnalysis.ResidueCalculus` |
| Residue theorem for contour integrals | Closed integrals over circles | [Residues](../modules/calculus.md#residues) · `ContourIntegral` |
| Cauchy principal values | Rational functions, also times cos and sin, with simple real poles, over the real line and finite intervals | [Residues](../modules/calculus.md#cauchy-principal-values) · `ResidueCalculus.CauchyPrincipalValue` |
| Real integrals by residues | Integrals of rational functions and Fourier-type integrals over the real line | [Residues](../modules/calculus.md#residues) · `RealIntegral, FourierIntegral, PeriodicIntegral` |
| Worked solutions (steps) | Step recording for derivatives, integrals, limits, transforms, ODEs, residues | [Worked solutions (steps)](../modules/calculus.md#worked-solutions-steps) · `Steps.Capture` |
| Core compatibility layer | N-ary views and factories for Core expressions | [Core compatibility layer](../modules/calculus.md#core-compatibility-layer) · `CoreCompat` |
| Hyperelliptic integrals (genus 2) | Elementary or proved not elementary through the torsion criterion on the curve | [Hyperelliptic integrands of genus 2](../modules/calculus.md#hyperelliptic-integrands-of-genus-2) · `RischIntegration.Integrate` |
| Elliptic integrals in Legendre form | Antiderivatives with $F$, $E$ and $\Pi$, also for cubics and quartics at their roots | [Elliptic integrals in Legendre form](../modules/calculus.md#elliptic-integrals-in-legendre-form) · `Integrate`, `EllipticF`, `EllipticE`, `EllipticPi` |

## Statistics

| Feature / algorithm | What it does | Where |
|---|---|---|
| Arithmetic, weighted, harmonic, geometric mean | Exact measures of location | [Descriptive statistics](../modules/statistics.md#descriptive-statistics) · `DescriptiveStatistics.Mean` |
| Exact small-sample inference | Fisher's exact test for r x c tables, rank tests with ties and the Clopper-Pearson interval | [Statistics](../modules/statistics.md) · `ExactTests` |
| Exact Kendall test | Permutation distribution of Kendall's S, ties included | [Statistics](../modules/statistics.md) · `ExactTests` |
| Exact Kolmogorov-Smirnov | One- and two-sample distribution and tests with rational p-values | [Statistics](../modules/statistics.md) · `ExactTests` |
| Exact permutation and count tests | Permutation test for the difference of means, binomial and McNemar tests | [Statistics](../modules/statistics.md) · `ExactTests` |
| Exact group comparisons | Kruskal-Wallis and Friedman tests with exact rational p-values, ties included | [Statistics](../modules/statistics.md) · `ExactTests` |
| Median and mode | Middle value and most frequent values | [Descriptive statistics](../modules/statistics.md#descriptive-statistics) · `DescriptiveStatistics.Median` |
| Quantiles, quartiles, IQR (type 7 interpolation) | Linear-interpolated order statistics | [Descriptive statistics](../modules/statistics.md#descriptive-statistics) · `DescriptiveStatistics.Quantile` |
| Variance, standard deviation, range, mean absolute deviation | Sample and population spread | [Descriptive statistics](../modules/statistics.md#descriptive-statistics) · `DescriptiveStatistics.Variance` |
| Skewness and kurtosis (moment coefficients) | Shape of a distribution | [Descriptive statistics](../modules/statistics.md#descriptive-statistics) · `DescriptiveStatistics` |
| Covariance and Pearson correlation | Linear association of two variables | [Descriptive statistics](../modules/statistics.md#descriptive-statistics) · `DescriptiveStatistics.Correlation` |
| Spearman rank correlation, average ranks for ties | Rank-based association | [Descriptive statistics](../modules/statistics.md#descriptive-statistics) · `DescriptiveStatistics` |
| Bernoulli, binomial, geometric, Poisson, hypergeometric distributions | Discrete distributions with PMF, CDF, moments | [Probability distributions](../modules/statistics.md#probability-distributions) · `BinomialDistribution` |
| Uniform and exponential distributions | Basic continuous distributions | [Probability distributions](../modules/statistics.md#probability-distributions) · `UniformDistribution`, `ExponentialDistribution` |
| Normal (Gaussian) distribution | Density, CDF through erf, quantile | [Probability distributions](../modules/statistics.md#probability-distributions) · `NormalDistribution` |
| Chi-squared, Student t, F, Gamma, Beta distributions | Continuous distributions via incomplete Gamma and Beta functions | [Probability distributions](../modules/statistics.md#probability-distributions) · `StudentTDistribution` |
| Quantile function (inverse CDF), survival function | Safeguarded Newton with bisection bracket; tail probability for p-values | [Probability distributions](../modules/statistics.md#probability-distributions) · `ProbabilityDistribution.Quantile` |
| Gamma, Beta, erf, regularised incomplete Gamma and Beta functions | Special functions behind the distributions | [Namespaces](../modules/statistics.md#namespaces) · `SpecialFunctions` |
| Student's t-test (one-sample, paired, pooled two-sample) | Compare means with exact t statistic | [Hypothesis tests](../modules/statistics.md#hypothesis-tests) · `StatisticalTests.OneSampleTTest` |
| Welch's t-test (Welch-Satterthwaite) | Two-sample t-test with unequal variances | [Hypothesis tests](../modules/statistics.md#hypothesis-tests) · `StatisticalTests.TwoSampleTTest` |
| z-test, one- and two-proportion tests | Tests with known sigma or for proportions | [Hypothesis tests](../modules/statistics.md#hypothesis-tests) · `StatisticalTests.ZTest` |
| F-test for equality of variances | Compares two variances | [Hypothesis tests](../modules/statistics.md#hypothesis-tests) · `StatisticalTests.FTest` |
| One-way ANOVA | Compares means of several groups | [Hypothesis tests](../modules/statistics.md#hypothesis-tests) · `StatisticalTests.OneWayANOVA` |
| Chi-squared test (independence, goodness of fit) | Contingency tables and category fits | [Hypothesis tests](../modules/statistics.md#hypothesis-tests) · `ChiSquareIndependenceTest` |
| Kolmogorov-Smirnov test | Compare a sample with a fully specified distribution | [Hypothesis tests](../modules/statistics.md#hypothesis-tests) · `KolmogorovSmirnovTest` |
| Mann-Whitney U test (Wilcoxon rank-sum) | Rank test for two independent samples, exact permutation p-values for small n | [Hypothesis tests](../modules/statistics.md#hypothesis-tests) · `MannWhitneyUTest` |
| Wilcoxon signed-rank test | Rank test for paired samples | [Hypothesis tests](../modules/statistics.md#hypothesis-tests) · `WilcoxonSignedRankTest` |
| Sign test | Exact binomial test on signs of differences | [Hypothesis tests](../modules/statistics.md#hypothesis-tests) · `SignTest` |
| Kruskal-Wallis test | Rank-based one-way ANOVA with tie correction | [Hypothesis tests](../modules/statistics.md#hypothesis-tests) · `KruskalWallisTest` |
| Anderson-Darling normality test | Tail-sensitive normality test | [Hypothesis tests](../modules/statistics.md#hypothesis-tests) · `AndersonDarlingNormalityTest` |
| Test of correlation (Pearson, Spearman t-test) | Tests rho = 0 with an exact t-squared | [Correlation tests](../modules/statistics.md#correlation-tests) · `PearsonCorrelationTest`, `SpearmanCorrelationTest` |
| Exact Spearman permutation test | Exact p-value by dynamic programming over rank assignments (n up to 16) | [Correlation tests](../modules/statistics.md#correlation-tests) · `SpearmanExactTest` |
| Edgeworth expansion for Spearman | Moment-based approximation of the permutation distribution for larger n | [Correlation tests](../modules/statistics.md#correlation-tests) · `SpearmanEdgeworthTest` |
| Shapiro-Wilk normality test | W statistic with approximate (Royston-style) or original weights | [Shapiro-Wilk test of normality](../modules/statistics.md#shapiro-wilk-test-of-normality) · `ShapiroWilkTest` |
| Shapiro-Wilk original coefficients | Weights from order-statistic covariances by Gauss-Legendre quadrature and Cholesky | [Shapiro-Wilk test of normality](../modules/statistics.md#shapiro-wilk-test-of-normality) · `ShapiroWilkExactCoefficients` |
| Monte-Carlo null distribution of W | Simulated p-value with standard error, seeded xoshiro256** and Box-Muller | [Shapiro-Wilk test of normality](../modules/statistics.md#shapiro-wilk-test-of-normality) · `ShapiroWilkMonteCarloPValue` |
| Confidence intervals (mean, known sigma) | t- and z-based intervals | [Confidence intervals](../modules/statistics.md#confidence-intervals) · `ConfidenceIntervals.Mean` |
| Wilson score and Wald intervals | Confidence intervals for a proportion | [Confidence intervals](../modules/statistics.md#confidence-intervals) · `ConfidenceIntervals.ProportionWilson` |
| Confidence interval for the variance | Chi-squared based interval | [Confidence intervals](../modules/statistics.md#confidence-intervals) · `ConfidenceIntervals.Variance` |
| Measured values and propagation of uncertainty | Value, standard uncertainty and degrees of freedom with units; exact derivatives, correlations, budget, Monte Carlo | [Measured values](../modules/statistics.md#measured-values-and-uncertainty) · `Measured`, `Propagate` |
| Curve fitting with parameter uncertainties | Linear models exact, nonlinear by Levenberg-Marquardt; bounds, weights, prediction band | [Curve fitting](../modules/statistics.md#curve-fitting) · `CurveFit.Of`, `FitData` |
| Least-squares regression (simple, polynomial, multiple) | Exact normal equations, R-squared, standard errors, t statistics, p-values | [Regression](../modules/statistics.md#regression) · `Regression.Multiple` |
| Bayesian conjugate analysis (Beta-Binomial, Gamma-Poisson, Normal-Normal) | Exact posterior parameters, means, variances | [Bayesian inference](../modules/statistics.md#bayesian-inference) · `BayesianInference` |
| Bayes factors, posterior model probabilities, credible intervals | Compare models; equal-tailed posterior intervals | [Bayesian inference](../modules/statistics.md#bayesian-inference) · `BayesianInference` |
| Autocorrelation function (ACF) | Exact autocovariance and autocorrelation | [Time series](../modules/statistics.md#time-series) · `TimeSeriesAnalysis.CalculateAutocorrelation` |
| Differencing | Repeated first differences of a series | [Time series](../modules/statistics.md#time-series) · `TimeSeriesAnalysis.DifferenceSeries` |
| Additive and multiplicative decomposition | Trend (centered moving average), seasonal, residual | [Time series](../modules/statistics.md#time-series) · `AdditiveDecomposition`, `MultiplicativeDecomposition` |
| AR model, Yule-Walker equations | Exact autoregressive fit | [Time series](../modules/statistics.md#time-series) · `TimeSeriesAnalysis.FitARModel` |
| MA model (method of moments, innovations algorithm) | Moving-average fit | [Time series](../modules/statistics.md#time-series) · `TimeSeriesAnalysis.FitMAModel` |
| Augmented Dickey-Fuller test | Unit-root test with MacKinnon p-values | [Time series](../modules/statistics.md#time-series) · `AugmentedDickeyFullerTest` |
| ARIMA (conditional least squares, Hannan-Rissanen, Levenberg-Marquardt) | Fit ARIMA(p,d,q) models | [Time series](../modules/statistics.md#time-series) · `FitARIMAModel` |
| ARIMA exact maximum likelihood (innovations algorithm) | Exact Gaussian likelihood estimation with stationarity constraint | [Time series](../modules/statistics.md#time-series) · `ARIMAEstimationMethod.ExactMaximumLikelihood` |
| ARIMA forecasting and prediction intervals (psi weights) | Forecasts with plug-in normal intervals | [Time series](../modules/statistics.md#time-series) · `ForecastARIMAIntervals` |
| Schur-Cohn stationarity and invertibility test | Exact check of AR/MA roots | [Time series](../modules/statistics.md#time-series) · `IsStationaryAR`, `IsInvertibleMA` |
| Further distributions | Negative binomial, discrete uniform, multinomial, triangular, Weibull, Pareto, log-normal, Cauchy, Laplace, logistic; missing moments throw | [Distributions](../modules/statistics.md#more-distributions) · `WeibullDistribution` |
| Moments and generating functions | Raw and central moments, skewness, excess kurtosis, MGF and PGF as exact expressions with domain | [Moments](../modules/statistics.md#moments-and-generating-functions) · `ProbabilityDistribution.RawMoment` |
| Markov chains | Classes, periods, all stationary distributions, absorption, hitting and return times, exact | [Markov chains](../modules/statistics.md#markov-chains) · `MarkovChain` |
| Continuous-time chains and queues | Generator matrix, birth-death chains, M/M/1, M/M/c, M/M/1/K, exact | [Queues](../modules/statistics.md#continuous-time-chains-and-queues) · `Queues.MMc` |
| ANOVA and regression inference | One-way and balanced two-way tables, coefficient covariance, overall F test | [ANOVA](../modules/statistics.md#regression-inference-and-anova-tables) · `Anova.TwoWay` |
| Order statistics | $k$-th of $n$ for uniform, exponential and finite samples; finite distributions | [Order statistics](../modules/statistics.md#order-statistics) · `FiniteDistribution.OrderStatistic` |
| Information measures | Entropy, mutual information, Kullback-Leibler divergence as exact expressions; Huffman code | [Information](../modules/statistics.md#information-measures) · `InformationMeasures.Entropy` |
| Huffman, Shannon-Fano-Elias and arithmetic coding | Typed source with exact probabilities, r-ary code trees, canonical words, exact intervals | [Source coding](../modules/statistics.md#source-coding) · `DiscreteSource<T>` |
| Kraft inequality and unique decodability | Decided for any word list, with an ambiguous text as counterexample | [Source coding](../modules/statistics.md#source-coding) · `CodeWordLists.UniquelyDecodable` |
| LZ77, LZ78, LZW compression | Typed tokens with worked steps and inverses | [Dictionary compression](../modules/statistics.md#dictionary-compression) · `Lz77`, `Lz78`, `Lzw` |
| Constellations, BER and SER | PSK, QAM and own points; error rates named exact, bound or approximation | [Modulation](../modules/statistics.md#modulation-and-link-budget) · `Constellation` |
| Link budget, Shannon capacity, raised cosine, eye diagram | kTB noise, Gaussian channel capacity, pulse shaping | [Modulation](../modules/statistics.md#modulation-and-link-budget) · `LinkBudget`, `RaisedCosine` |
| Convolutional codes and Viterbi decoding | Free distance, exact transfer function, catastrophic test, hard and soft decisions | [Convolutional codes](../modules/algebraic-structures.md#convolutional-codes) · `ConvolutionalCode` |
| LDPC codes | Girth, exact rank, bit flipping and sum-product decoding | [LDPC codes](../modules/algebraic-structures.md#low-density-parity-check-codes) · `LdpcCode` |
| Maximum likelihood | Closed-form estimators with their conditions on the data | [Maximum likelihood](../modules/statistics.md#maximum-likelihood) · `MaximumLikelihood.Normal` |
| Channel capacity | Exact closed forms for binary symmetric, erasure, Z and symmetric channels; proven bounds for any channel | [Channel capacity](../modules/statistics.md#channel-capacity-and-arithmetic-coding) · `ChannelCapacity` |
| Arithmetic coding | Exact rational intervals, encoding and decoding | [Channel capacity](../modules/statistics.md#channel-capacity-and-arithmetic-coding) · `ArithmeticCoding` |
| Hidden Markov models | Forward, backward, smoothing, Viterbi with ties, Baum-Welch step, exact | [Hidden Markov models](../modules/statistics.md#hidden-markov-models) · `HiddenMarkovModel` |
| Bootstrap | Exact distribution of the resample mean and median, seeded simulation, percentile intervals | [Bootstrap and power analysis](../modules/statistics.md#bootstrap-and-power-analysis) · `Bootstrap` |
| Power and sample size | z, t, exact binomial and two-proportion tests | [Bootstrap and power analysis](../modules/statistics.md#bootstrap-and-power-analysis) · `PowerAnalysis` |
| Principal components | Exact covariance, eigenvalues exact or to `digits`, explained variance | [Principal components and logistic regression](../modules/statistics.md#principal-components-and-logistic-regression) · `PrincipalComponents` |
| Logistic regression | Newton's method to `digits` with exact separability test | [Principal components and logistic regression](../modules/statistics.md#principal-components-and-logistic-regression) · `LogisticRegression` |

## Combinatorics

| Feature / algorithm | What it does | Where |
|---|---|---|
| Fundamental counting principle | Product rule for ordered tuples | [Counting arrangements](../modules/combinatorics.md#counting-arrangements) · `Combinatorics` |
| Permutations (with and without repetition) | Counts n! and multiset arrangements | [Counting arrangements](../modules/combinatorics.md#counting-arrangements) · `Permutations.WithoutRepetition` |
| Variations (k-permutations, falling factorial) | Ordered selections | [Counting arrangements](../modules/combinatorics.md#counting-arrangements) · `Variations.WithoutRepetition` |
| Combinations (with and without repetition) | Unordered selections, stars and bars | [Counting arrangements](../modules/combinatorics.md#counting-arrangements) · `Combinations.WithoutRepetition` |
| Binomial coefficient in expressions | $\binom nk$ as a polynomial or a factorial quotient, accepted by the closed-form methods | [Binomial coefficients in expressions](../modules/combinatorics.md#binomial-coefficients-in-expressions) · `Expression.Binomial` |
| Binomial coefficient | Multiplicative formula with symmetry | [Binomial coefficients and Pascal's triangle](../modules/combinatorics.md#binomial-coefficients-and-pascals-triangle) · `BinomialCoefficient` |
| Multinomial coefficient | Counts partitions into labelled groups | [Binomial coefficients and Pascal's triangle](../modules/combinatorics.md#binomial-coefficients-and-pascals-triangle) · `MultinomialCoefficient` |
| Pascal's triangle | Rows of binomial coefficients | [Binomial coefficients and Pascal's triangle](../modules/combinatorics.md#binomial-coefficients-and-pascals-triangle) · `PascalsTriangle` |
| Lazy enumeration of permutations, variations, combinations | Lexicographic generators | [Enumeration](../modules/combinatorics.md#enumeration) · `Permutations.Generate` |
| Distinct multiset permutations | Enumerate each arrangement of a multiset once | [Enumeration](../modules/combinatorics.md#enumeration) · `Permutations.GenerateDistinct` |
| Power set and Cartesian product | Eager list-based enumeration | [Enumeration](../modules/combinatorics.md#enumeration) · `DiscreteStructures.PowerSet` |
| Stirling numbers of the second kind | Partitions of a set into k blocks | [Special number sequences](../modules/combinatorics.md#special-number-sequences) · `StirlingSecondKind` |
| Bell numbers | Number of set partitions | [Special number sequences](../modules/combinatorics.md#special-number-sequences) · `Combinatorics.BellNumber` |
| Catalan numbers (Dyck paths, binary trees) | Classic counting sequence | [Special number sequences](../modules/combinatorics.md#special-number-sequences) · `CatalanNumber` |
| Fibonacci and Lucas numbers | Linear recurrence sequences | [Special number sequences](../modules/combinatorics.md#special-number-sequences) · `FibonacciNumber` |
| Double factorial | n!! | [Special number sequences](../modules/combinatorics.md#special-number-sequences) · `Combinatorics` |
| Integer partitions p(n), compositions | Dynamic programming count and listing | [Partitions, derangements and inclusion–exclusion](../modules/combinatorics.md#partitions-derangements-and-inclusionexclusion) · `GeneratePartitions` |
| Restricted partitions and compositions | Counts, generating functions, quasi-polynomial for finite part sets | [Partitions, derangements and inclusion–exclusion](../modules/combinatorics.md#partitions-derangements-and-inclusionexclusion) · `RestrictedPartitions` |
| Derangements (subfactorial) | Permutations without fixed points | [Partitions, derangements and inclusion–exclusion](../modules/combinatorics.md#partitions-derangements-and-inclusionexclusion) · `DiscreteStructures` |
| Inclusion-exclusion principle | Size of a union of sets | [Partitions, derangements and inclusion–exclusion](../modules/combinatorics.md#partitions-derangements-and-inclusionexclusion) · `InclusionExclusionUnion` |
| Linear recurrences with constant coefficients | Evaluate a_n from initial values | [Recurrences, lattice paths and generating functions](../modules/combinatorics.md#recurrences-lattice-paths-and-generating-functions) · `SolveLinearRecurrence` |
| Lattice paths | Monotone paths counted by binomials | [Recurrences, lattice paths and generating functions](../modules/combinatorics.md#recurrences-lattice-paths-and-generating-functions) · `DiscreteStructures` |
| Generating functions (power series of rational functions) | Coefficient extraction, negative binomial series | [Recurrences, lattice paths and generating functions](../modules/combinatorics.md#recurrences-lattice-paths-and-generating-functions) · `SeriesCoefficients`, `NegativeBinomialCoefficient` |
| Arithmetic and geometric series | Closed-form finite and infinite sums | [Finite sums, means and inequalities](../modules/combinatorics.md#finite-sums-means-and-inequalities) · `FiniteSums` |
| Finite and infinite products | Closed forms, convergence test, gamma quotients, cos(x/2^k) and x^(2^k) families, log-gamma root sums for complex and algebraic zeros | [Finite and infinite products](../modules/combinatorics.md#finite-and-infinite-products) · `FiniteProducts`, `InfiniteProducts` |
| Faulhaber's formula, Bernoulli numbers | Power sums of integers | [Finite sums, means and inequalities](../modules/combinatorics.md#finite-sums-means-and-inequalities) · `FiniteSums.PowerSumPolynomial` |
| Symbolic sums and products | Sum and product over an expression index | [Finite sums, means and inequalities](../modules/combinatorics.md#finite-sums-means-and-inequalities) · `FiniteSums.Sum` |
| Pythagorean means and power means (AM-GM-HM-QM) | Mean chain with exact ordering | [Finite sums, means and inequalities](../modules/combinatorics.md#finite-sums-means-and-inequalities) · `Means.Chain` |
| Cauchy-Schwarz, Bernoulli, triangle inequalities | Checked inequalities | [Finite sums, means and inequalities](../modules/combinatorics.md#finite-sums-means-and-inequalities) · `Inequalities` |
| Laplace probability | Favourable over possible outcomes | [Combinatorial probability](../modules/combinatorics.md#combinatorial-probability) · `Probability.Laplace` |
| Complement, addition and multiplication rules | Basic probability rules | [Combinatorial probability](../modules/combinatorics.md#combinatorial-probability) · `Probability.Union` |
| Conditional probability and independence | Exact decision of independence | [Combinatorial probability](../modules/combinatorics.md#combinatorial-probability) · `Probability.Conditional` |
| Law of total probability and Bayes' theorem | Posterior probabilities from priors | [Combinatorial probability](../modules/combinatorics.md#combinatorial-probability) · `Probability.Bayes` |
| Urn models (with and without replacement, multivariate hypergeometric, multinomial) | Draw probabilities | [Combinatorial probability](../modules/combinatorics.md#combinatorial-probability) · `UrnWithoutReplacement` |
| Birthday problem | Probability of a shared birthday | [Combinatorial probability](../modules/combinatorics.md#combinatorial-probability) · `Probability.SharedBirthday` |
| Finite probability spaces | Events, expectation, variance, product spaces, mutual independence | [Combinatorial probability](../modules/combinatorics.md#combinatorial-probability) · `FiniteProbabilitySpace<T>` |
| Closed forms of finite sums (symbolic upper bound) | Closed form of $\sum_{k=a}^{n} f(k)$ with the range where it holds | [Closed forms with a symbolic upper bound](../modules/combinatorics.md#closed-forms-with-a-symbolic-upper-bound) · `FiniteSums.ClosedForm` |
| Trigonometric sums | $\sum p(k)\sin(fk+c)$, several frequencies and products, with the excluded angles as cases | [Closed forms with a symbolic upper bound](../modules/combinatorics.md#closed-forms-with-a-symbolic-upper-bound) · `FiniteSums.ClosedForm` |
| Expanded denominators in sums | Factors with roots affine in the parameters are split before summing | [Closed forms with a symbolic upper bound](../modules/combinatorics.md#closed-forms-with-a-symbolic-upper-bound) · `FiniteSums.ClosedForm` |
| Creative telescoping (Zeilberger) | Recurrence in $n$ for a definite hypergeometric sum | [Recurrences for definite sums (creative telescoping)](../modules/combinatorics.md#recurrences-for-definite-sums-creative-telescoping) · `FiniteSums.Telescope` |
| Hypergeometric solutions of recurrences (Petkovšek) | Closed form of a definite sum whose recurrence has order two to four, such as $\sum_k \binom{n}{2k}4^k$ | [Recurrences for definite sums (creative telescoping)](../modules/combinatorics.md#recurrences-for-definite-sums-creative-telescoping) · `FiniteSums.ClosedForm` |

## NumericalAnalysis

| Feature / algorithm | What it does | Where |
|---|---|---|
| Bisection method | Halves a sign-change bracket | [Root finding](../modules/numerical-analysis.md#root-finding) · `RootFinding.Bisection` |
| Newton-Raphson method | Root finding with symbolic derivative, exact convergents | [Root finding](../modules/numerical-analysis.md#root-finding) · `RootFinding.NewtonRaphson` |
| Secant method | Derivative-free superlinear root finding | [Root finding](../modules/numerical-analysis.md#root-finding) · `RootFinding.SecantMethod` |
| Regula falsi (false position) | Bracketing with secant line | [Root finding](../modules/numerical-analysis.md#root-finding) · `RootFinding.RegulaFalsi` |
| Fixed-point iteration (Banach) | Iterates x = g(x) with a-priori error bound | [Root finding](../modules/numerical-analysis.md#root-finding) · `RootFinding.FixedPointIteration` |
| Muller's method (real and complex) | Parabola through three iterates, can reach complex roots | [Root finding](../modules/numerical-analysis.md#root-finding) · `MullerMethod`, `MullerComplex` |
| Brent's method | Bisection, secant and inverse quadratic interpolation combined | [Root finding](../modules/numerical-analysis.md#root-finding) · `RootFinding.BrentMethod` |
| Ridders' method | Exponentially corrected secant step | [Root finding](../modules/numerical-analysis.md#root-finding) · `RootFinding.Ridders` |
| Scan for all roots in an interval | Finds sign changes and refines each with Brent | [Root finding](../modules/numerical-analysis.md#root-finding) · `FindAllRootsInInterval` |
| Lagrange interpolation | Interpolation polynomial through nodes | [Interpolation](../modules/numerical-analysis.md#interpolation) · `Interpolation` |
| Newton divided differences | Newton-form interpolation polynomial | [Interpolation](../modules/numerical-analysis.md#interpolation) · `Interpolation` |
| Hermite interpolation | Matches values and derivatives | [Interpolation](../modules/numerical-analysis.md#interpolation) · `Interpolation` |
| Barycentric interpolation | O(n) evaluation of the interpolation polynomial | [Interpolation](../modules/numerical-analysis.md#interpolation) · `BarycentricInterpolation` |
| Cubic splines (natural, clamped) | C2 piecewise cubics via tridiagonal (Thomas algorithm) system | [Interpolation](../modules/numerical-analysis.md#interpolation) · `NaturalSpline`, `ClampedSpline` |
| Linear (piecewise) interpolation | Piecewise linear interpolant | [Interpolation](../modules/numerical-analysis.md#interpolation) · `LinearSplineInterpolation` |
| Chebyshev nodes interpolation | Avoids the Runge phenomenon | [Interpolation](../modules/numerical-analysis.md#interpolation) · `ChebyshevInterpolation` |
| Best polynomial approximation (minimax, Remez) | Smallest maximal error, exact for given points | [Interpolation](../modules/numerical-analysis.md#interpolation) · `MinimaxPolynomial` |
| Proved enclosure of the best approximation error | Lower bound at the alternation points, upper bound over the whole interval | [Interpolation](../modules/numerical-analysis.md#interpolation) · `MinimaxResult.ProveLowerBound`, `MinimaxRationalResult.ProveLowerBound` |
| Best rational approximation (minimax) | $p/q$ with a proved bracket for the smallest maximal error | [Interpolation](../modules/numerical-analysis.md#interpolation) · `MinimaxRational` |
| Pade approximation | Rational approximant of a power series | [Interpolation](../modules/numerical-analysis.md#interpolation) · `Interpolation` |
| Rational interpolation | Rational function through given points, poles allowed | [Interpolation](../modules/numerical-analysis.md#interpolation) · `RationalInterpolation` |
| Trapezoid, midpoint rules | Newton-Cotes rules of order 2 | [Numerical integration](../modules/numerical-analysis.md#numerical-integration) · `NumericalIntegration` |
| Simpson's rule and Simpson 3/8 rule | Higher-order Newton-Cotes rules | [Numerical integration](../modules/numerical-analysis.md#numerical-integration) · `NumericalIntegration` |
| Romberg integration | Richardson extrapolation of trapezoid sums | [Numerical integration](../modules/numerical-analysis.md#numerical-integration) · `NumericalIntegration` |
| Gauss-Legendre quadrature | Nodes from Legendre roots, exact to degree 2n-1 | [Numerical integration](../modules/numerical-analysis.md#numerical-integration) · `NumericalIntegration` |
| Gauss-Kronrod quadrature (G7/K15) | Nested Gauss-Kronrod pair with error estimate | [Numerical integration](../modules/numerical-analysis.md#numerical-integration) · `NumericalIntegration` |
| Clenshaw-Curtis quadrature | Integrates the Chebyshev-point interpolant | [Numerical integration](../modules/numerical-analysis.md#numerical-integration) · `NumericalIntegration` |
| Double-exponential quadrature (tanh-sinh, exp-sinh, sinh-sinh) | Handles endpoint singularities and infinite ranges | [Numerical integration](../modules/numerical-analysis.md#numerical-integration) · `NumericalIntegration` |
| Adaptive Simpson | Interval splitting with Richardson correction | [Numerical integration](../modules/numerical-analysis.md#numerical-integration) · `NumericalIntegration` |
| Monte Carlo integration | Stochastic integration with standard error | [Numerical integration](../modules/numerical-analysis.md#numerical-integration) · `MonteCarloIntegration` |
| Quasi-Monte Carlo integration (Halton) | Shifted low-discrepancy points over boxes with standard error | [Numerical integration](../modules/numerical-analysis.md#numerical-integration) · `QuasiMonteCarloIntegration` |
| Finite-difference derivatives | Forward, central, five-point first derivative, second derivative | [Finite differences](../modules/numerical-analysis.md#finite-differences) · `NumericalDifferentiation` |
| Richardson extrapolation | Improves a difference quotient's order | [Finite differences](../modules/numerical-analysis.md#finite-differences) · `RichardsonExtrapolation` |
| Newton's method for nonlinear systems | Multivariate Newton with symbolic Jacobian | [Nonlinear systems and minimisation](../modules/numerical-analysis.md#nonlinear-systems-and-minimisation) · `NonlinearSystems.NewtonRaphsonSystem` |
| Broyden's method | Quasi-Newton rank-one secant updates | [Nonlinear systems and minimisation](../modules/numerical-analysis.md#nonlinear-systems-and-minimisation) · `BroydenMethod` |
| Golden-section search | 1D minimisation of unimodal functions | [Nonlinear systems and minimisation](../modules/numerical-analysis.md#nonlinear-systems-and-minimisation) · `GoldenSectionSearch` |
| Nelder-Mead simplex | Derivative-free minimisation | [Nonlinear systems and minimisation](../modules/numerical-analysis.md#nonlinear-systems-and-minimisation) · `NelderMead` |

## Optimization

| Feature / algorithm | What it does | Where |
|---|---|---|
| Gradient descent | Fixed-step descent with symbolic gradient | [Unconstrained optimization](../modules/optimization.md#unconstrained-optimization) · `GradientDescent` |
| Steepest descent (exact line search, Armijo backtracking) | Descent with step-length selection | [Unconstrained optimization](../modules/optimization.md#unconstrained-optimization) · `SteepestDescent` |
| Newton's method for minimisation | Exact Hessian solve, one step on quadratics | [Unconstrained optimization](../modules/optimization.md#unconstrained-optimization) · `NewtonsMethod` |
| Trust-region method (dogleg) | Newton-type with radius control, handles indefinite Hessians | [Unconstrained optimization](../modules/optimization.md#unconstrained-optimization) · `TrustRegion` |
| BFGS quasi-Newton | Inverse-Hessian update | [Unconstrained optimization](../modules/optimization.md#unconstrained-optimization) · `BFGS` |
| L-BFGS (two-loop recursion) | Limited-memory BFGS | [Unconstrained optimization](../modules/optimization.md#unconstrained-optimization) · `LBFGS` |
| Conjugate gradient (Fletcher-Reeves, Polak-Ribiere) | Terminates in n steps on quadratics | [Unconstrained optimization](../modules/optimization.md#unconstrained-optimization) · `ConjugateGradient` |
| Nelder-Mead simplex | Derivative-free search for non-smooth objectives | [Unconstrained optimization](../modules/optimization.md#unconstrained-optimization) · `NelderMead` |
| Powell's method | Derivative-free conjugate direction search | [Unconstrained optimization](../modules/optimization.md#unconstrained-optimization) · `Powell` |
| Simulated annealing | Seeded global stochastic heuristic | [Unconstrained optimization](../modules/optimization.md#unconstrained-optimization) · `SimulatedAnnealing` |
| Lagrange multipliers | Equality-constrained stationary points via Newton | [Constrained optimization](../modules/optimization.md#constrained-optimization) · `LagrangeMultipliers` |
| Curves and surfaces of critical points | Exact, also irrational, critical values with the equations of their sets, inequalities by active sets | [Constrained optimization](../modules/optimization.md#constrained-optimization) · `ConstrainedOptimization.CriticalSet` |
| All KKT points | Complete list of KKT points of a polynomial problem with multipliers and second-order verdict | [Constrained optimization](../modules/optimization.md#constrained-optimization) · `KktPoints` |
| KKT conditions | Optimality conditions with inequalities and multipliers | [Constrained optimization](../modules/optimization.md#constrained-optimization) · `ConstrainedOptimization` |
| Penalty method | Quadratic penalty with growing weight | [Constrained optimization](../modules/optimization.md#constrained-optimization) · `PenaltyMethod` |
| Barrier (interior-point) method | Logarithmic barrier (phase I finds the interior) | [Constrained optimization](../modules/optimization.md#constrained-optimization) · `BarrierMethod` |
| Augmented Lagrangian (method of multipliers) | Penalty with multiplier updates | [Constrained optimization](../modules/optimization.md#constrained-optimization) · `AugmentedLagrangian` |
| Sequential quadratic programming (SQP) | Active-set QP subproblems with l1 merit function | [Constrained optimization](../modules/optimization.md#constrained-optimization) · `SQP` |
| Primal simplex method (two-phase, Dantzig, Bland's rule) | Exact tableau linear programming | [Linear programming](../modules/optimization.md#linear-programming) · `SimplexMethod` |
| Integer linear programming (branch and bound) | Exact optimum with integer unknowns and strict inequalities | [Linear programming](../modules/optimization.md#linear-programming) · `Solver.Maximize`, `LinearProblemOptimizer` |
| Revised simplex method | Simplex keeping only the basis matrix | [Linear programming](../modules/optimization.md#linear-programming) · `RevisedSimplex` |
| Dual simplex method | Repairs primal infeasibility from a dual-feasible basis | [Linear programming](../modules/optimization.md#linear-programming) · `DualSimplex` |
| Interior-point method (primal-dual path following) | Approximate LP solver with simplex fallback | [Linear programming](../modules/optimization.md#linear-programming) · `InteriorPointMethod` |
| LP duality and shadow prices | Dual variables from inequality-form LPs | [Linear programming](../modules/optimization.md#linear-programming) · `SolveInequalityForm` |
| Convex quadratic programs | Exact minimum with multipliers by complementary pivoting (Lemke) | [Quadratic programming](../modules/optimization.md#quadratic-programming) · `QuadraticProgramming` |
| Quadratic programs that are not convex | Global minimum with proof by branch and bound | [Quadratic programming](../modules/optimization.md#quadratic-programming) · `QuadraticProgramming.MinimizeGlobally` |
| Matrix games | Value and optimal mixed strategies | [Game theory](../modules/optimization.md#game-theory) · `GameTheory` |
| Nash equilibria and dominance | Bimatrix games by support enumeration, strictly dominated strategies | [Game theory](../modules/optimization.md#game-theory) · `GameTheory` |
| Shapley value | Cooperative games | [Game theory](../modules/optimization.md#game-theory) · `GameTheory` |
| Real-time scheduling | Rate and deadline monotonic, earliest deadline first, response times, Gantt chart | [Scheduling](../modules/optimization.md#scheduling) · `TaskSet.Analyze` |
| Critical path method | Earliest and latest times, slack, critical path | [Scheduling](../modules/optimization.md#scheduling) · `ProjectPlan.Of` |
| Johnson's rule | Smallest makespan on two machines | [Scheduling](../modules/optimization.md#scheduling) · `TwoMachineFlowShop.Johnson` |

## NumberTheory

| Feature / algorithm | What it does | Where |
|---|---|---|
| Miller-Rabin primality test (deterministic for 64-bit) | Strong-pseudoprime test with fixed bases | [Primality and factorization](../modules/number-theory.md#primality-and-factorization) · `PrimeNumbers.IsPrime`, `MillerRabin` |
| Pollard's rho (Brent variant) | Finds factors via cycle detection and gcd | [Primality and factorization](../modules/number-theory.md#primality-and-factorization) · `PollardRho` |
| Prime factorization | Dictionary of primes and exponents | [Primality and factorization](../modules/number-theory.md#primality-and-factorization) · `PrimeNumbers.PrimeFactorization` |
| Montgomery reduction and 128-bit modular products | Overflow-free fast modular arithmetic | [Number theory](../modules/number-theory.md#number-theory) · `ModularArithmetic.ModMul` |
| Sieve of Eratosthenes (odd-only) | Lists all primes up to n | [Generating and counting primes](../modules/number-theory.md#generating-and-counting-primes) · `SieveOfEratosthenes` |
| Prime counting function pi(n) (segmented sieve) | Counts primes with sqrt(n) memory | [Generating and counting primes](../modules/number-theory.md#generating-and-counting-primes) · `PrimePi` |
| n-th prime, next and previous prime | Prime navigation using Rosser's bound | [Generating and counting primes](../modules/number-theory.md#generating-and-counting-primes) · `NthPrime`, `NextPrime` |
| Twin primes and Goldbach decomposition | Prime pairs and sums of two primes | [Generating and counting primes](../modules/number-theory.md#generating-and-counting-primes) · `TwinPrimes`, `GoldbachDecomposition` |
| Lucas-Lehmer test (Mersenne primes) | Decides primality of 2^p - 1 | [Generating and counting primes](../modules/number-theory.md#generating-and-counting-primes) · `LucasLehmerTest` |
| Fermat numbers | Tests numbers of the form 2^(2^k)+1 | [Generating and counting primes](../modules/number-theory.md#generating-and-counting-primes) · `IsFermatNumber` |
| Euclidean algorithm (gcd, lcm) | Greatest common divisor and least common multiple | [Divisibility and congruences](../modules/number-theory.md#divisibility-and-congruences) · `GCD`, `LCM` |
| Extended Euclidean algorithm (Bezout) | Coefficients with ax+by=gcd | [Divisibility and congruences](../modules/number-theory.md#divisibility-and-congruences) · `ExtendedGCD` |
| Modular inverse | Solves ax = 1 mod m | [Divisibility and congruences](../modules/number-theory.md#divisibility-and-congruences) · `ModInverse` |
| Linear congruence | Solves ax = b mod m with all solutions | [Divisibility and congruences](../modules/number-theory.md#divisibility-and-congruences) · `SolveLinearCongruence` |
| Chinese remainder theorem | Combines congruences, including non-coprime moduli | [Divisibility and congruences](../modules/number-theory.md#divisibility-and-congruences) · `ChineseRemainderTheorem` |
| Modular exponentiation (square-and-multiply) | b^e mod m | [Powers, orders and the theorems of Fermat and Euler](../modules/number-theory.md#powers-orders-and-the-theorems-of-fermat-and-euler) · `ModPow` |
| Fermat's little theorem and Euler's theorem | Basis of modular power identities | [Powers, orders and the theorems of Fermat and Euler](../modules/number-theory.md#powers-orders-and-the-theorems-of-fermat-and-euler) · `ModPow` |
| Multiplicative order | Least k with a^k = 1 mod n | [Powers, orders and the theorems of Fermat and Euler](../modules/number-theory.md#powers-orders-and-the-theorems-of-fermat-and-euler) · `MultiplicativeOrder` |
| Primitive roots | Smallest generator of the unit group | [Powers, orders and the theorems of Fermat and Euler](../modules/number-theory.md#powers-orders-and-the-theorems-of-fermat-and-euler) · `PrimitiveRoot` |
| Discrete logarithm, baby-step giant-step | Solves g^x = h mod p | [Powers, orders and the theorems of Fermat and Euler](../modules/number-theory.md#powers-orders-and-the-theorems-of-fermat-and-euler) · `DiscreteLog` |
| Legendre symbol (Euler's criterion) | Quadratic residuosity modulo a prime | [Quadratic residues](../modules/number-theory.md#quadratic-residues) · `LegendreSymbol` |
| Jacobi and Kronecker symbols | Quadratic symbols for composite and all integers, no factoring | [Quadratic residues](../modules/number-theory.md#quadratic-residues) · `JacobiSymbol`, `KroneckerSymbol` |
| Tonelli-Shanks modular square root | Solves x^2 = a mod p | [Quadratic residues](../modules/number-theory.md#quadratic-residues) · `ModSqrt` |
| Euler's totient function | Counts units modulo n | [Arithmetic functions](../modules/number-theory.md#arithmetic-functions) · `NumberTheoreticFunctions.EulerTotient` |
| Moebius function | Squarefree sign function | [Arithmetic functions](../modules/number-theory.md#arithmetic-functions) · `NumberTheoreticFunctions` |
| Divisor count and divisor sums (tau, sigma_k) | Multiplicative divisor functions | [Arithmetic functions](../modules/number-theory.md#arithmetic-functions) · `NumberTheoreticFunctions` |
| Jordan totient | Generalised totient J_k | [Arithmetic functions](../modules/number-theory.md#arithmetic-functions) · `NumberTheoreticFunctions` |
| Carmichael function, Liouville function, von Mangoldt function | Further arithmetic functions | [Arithmetic functions](../modules/number-theory.md#arithmetic-functions) · `LiouvilleFunction`, `VonMangoldtFunction` |
| Perfect, abundant, deficient and amicable numbers | Classifies by divisor sum | [Arithmetic functions](../modules/number-theory.md#arithmetic-functions) · `FindAmicablePairs` |
| Partition function p(n) (Euler's pentagonal number theorem) | Counts integer partitions | [Arithmetic functions](../modules/number-theory.md#arithmetic-functions) · `PartitionFunction` |
| Ramanujan tau function | Coefficients of the discriminant form | [Arithmetic functions](../modules/number-theory.md#arithmetic-functions) · `RamanujanTau`, `RamanujanTauBig` |
| BigInteger number theory | Unbounded-size overloads of the core routines | [Integers of any size](../modules/number-theory.md#integers-of-any-size) · `PrimeNumbers.IsPrime(BigInteger)` |
| Baillie-PSW primality test | Strong base-2 test plus strong Lucas test | [Integers of any size](../modules/number-theory.md#integers-of-any-size) · `BailliePSW`, `IsStrongLucasProbablePrime` |
| Primality proof (Pocklington, Brillhart-Lehmer-Selfridge, n-1 method) | Certified primality with checkable certificate | [Integers of any size](../modules/number-theory.md#integers-of-any-size) · `ProvePrime`, `PrimalityCertificate` |
| Lenstra elliptic-curve factorization (ECM) | Finds medium-size factors with Suyama curves, two stages | [Integers of any size](../modules/number-theory.md#integers-of-any-size) · `EllipticCurveFactor` |
| Self-initialising quadratic sieve (SIQS) | Factors up to about 70-digit semiprimes | [Integers of any size](../modules/number-theory.md#integers-of-any-size) · `QuadraticSieveFactor` |
| Generalised CRT for non-coprime moduli | Merges congruences into one class | [Integers of any size](../modules/number-theory.md#integers-of-any-size) · `SolveCongruences` |
| Pohlig-Hellman discrete logarithm | Digit-wise logarithm over prime-power subgroups | [Integers of any size](../modules/number-theory.md#integers-of-any-size) · `DiscreteLog` |
| Index calculus for discrete logarithms | Subexponential logarithm for large prime factors of the order | [Integers of any size](../modules/number-theory.md#integers-of-any-size) · `DiscreteLog` |
| Continued fractions of rationals and convergents | Euclid-based expansion and best approximations | [Continued fractions](../modules/number-theory.md#continued-fractions) · `ContinuedFractions.Expand`, `Convergents` |
| Periodic continued fraction of sqrt(D) | Integer-only expansion with period | [Continued fractions](../modules/number-theory.md#continued-fractions) · `ExpandSquareRoot` |
| Linear Diophantine equation | General integer solution of ax+by=c | [Diophantine equations](../modules/number-theory.md#diophantine-equations) · `DiophantineEquations.SolveLinear` |
| Pell's equation (positive and negative) | Fundamental solution and all solutions | [Diophantine equations](../modules/number-theory.md#diophantine-equations) · `SolvePell`, `SolveNegativePell`, `PellSolutions` |
| Elliptic-curve primality proof (ECPP) | Certificate chain over elliptic curves when $n \mp 1$ cannot be factored | [Integers of any size](../modules/number-theory.md#integers-of-any-size) · `ProvePrime` |
| k-th roots modulo n | All solutions of $x^k\equiv a$, prime or composite modulus | [Roots modulo n](../modules/number-theory.md#roots-modulo-n) · `ModularArithmetic.ModularRoots` |
| Sums of squares | Counts $r_2, r_4, r_8$ and explicit representations | [Sums of squares](../modules/number-theory.md#sums-of-squares) · `SumsOfSquares` |
| Binary quadratic forms | Reduction, equivalence, composition, representation | [Binary quadratic forms](../modules/number-theory.md#binary-quadratic-forms) · `BinaryQuadraticForm` |
| Class group of a negative discriminant | Reduced forms and cyclic decomposition | [Binary quadratic forms](../modules/number-theory.md#binary-quadratic-forms) · `BinaryQuadraticForm` |
| LLL lattice reduction | Exact, with the unimodular transformation | [Lattice reduction](../modules/number-theory.md#lattice-reduction) · `LatticeReduction` |
| Integer relations | Candidates from rational approximations, flagged when exact | [Lattice reduction](../modules/number-theory.md#lattice-reduction) · `LatticeReduction` |
| Dirichlet characters and Gauss sums | Exact roots of unity, conductor, primitivity | [Dirichlet characters](../modules/number-theory.md#dirichlet-characters) · `DirichletGroup` |
| p-adic numbers | Finite precision arithmetic, square roots, Hensel lifting | [p-adic numbers and Hilbert symbols](../modules/number-theory.md#p-adic-numbers-and-hilbert-symbols) · `PAdicNumber`, `TernaryForms` |
| Hilbert symbol and ternary equations | Local solvability and a rational solution | [p-adic numbers and Hilbert symbols](../modules/number-theory.md#p-adic-numbers-and-hilbert-symbols) · `PAdicNumber`, `TernaryForms` |
| Farey, Stern-Brocot, Egyptian, Zeckendorf, Frobenius | Classical representations of fractions and integers | [Fraction and number representations](../modules/number-theory.md#fraction-and-number-representations) · `Representations` |

## GraphTheory

| Feature / algorithm | What it does | Where |
|---|---|---|
| Graph and multigraph data structures | Directed/undirected graphs with exact weights, adjacency and incidence matrices | [Graphs](../modules/graph-theory.md#graphs) · `Graph<T>` |
| Degree, handshake lemma, connectivity, cycle, tree tests | Basic structural queries | [Graphs](../modules/graph-theory.md#graphs) · `IsConnected`, `IsTree`, `HasCycle` |
| Bipartiteness test (2-colouring by BFS) | Detects odd cycles | [Graphs](../modules/graph-theory.md#graphs) · `IsBipartite` |
| Dijkstra's algorithm | Single-source shortest paths, non-negative weights | [Shortest paths](../modules/graph-theory.md#shortest-paths) · `GraphAlgorithms.Dijkstra` |
| Bellman-Ford algorithm | Shortest paths with negative weights, negative-cycle detection | [Shortest paths](../modules/graph-theory.md#shortest-paths) · `GraphAlgorithms.BellmanFord` |
| Floyd-Warshall algorithm | All-pairs shortest paths | [Shortest paths](../modules/graph-theory.md#shortest-paths) · `GraphAlgorithms.FloydWarshall`, `AllPairsShortestPaths` |
| Transitive closure | Boolean reachability matrix | [Shortest paths](../modules/graph-theory.md#shortest-paths) · `TransitiveClosure` |
| Kruskal's minimum spanning tree | Sorted edges with union-find | [Minimum spanning trees](../modules/graph-theory.md#minimum-spanning-trees) · `KruskalMST` |
| Prim's minimum spanning tree | Grows a tree with a priority queue | [Minimum spanning trees](../modules/graph-theory.md#minimum-spanning-trees) · `PrimMST` |
| Breadth-first and depth-first search | Graph traversal | [Traversal and ordering](../modules/graph-theory.md#traversal-and-ordering) · `BreadthFirstSearch`, `DepthFirstSearch` |
| Topological sort (Kahn's algorithm) | Orders a DAG | [Traversal and ordering](../modules/graph-theory.md#traversal-and-ordering) · `TopologicalSort` |
| Strongly connected components (Kosaraju) | Maximal mutually reachable sets | [Connectivity](../modules/graph-theory.md#connectivity) · `StronglyConnectedComponents` |
| Articulation points (cut vertices) and bridges (lowpoint, Tarjan) | Single points of failure | [Connectivity](../modules/graph-theory.md#connectivity) · `FindArticulationPoints`, `FindBridges` |
| Eulerian circuit and path (Hierholzer, Euler's theorem) | Existence test and construction | [Connectivity](../modules/graph-theory.md#connectivity) · `FindEulerianCircuit` |
| Hamiltonian path and cycle (backtracking) | Exact search for Hamilton tours | [Connectivity](../modules/graph-theory.md#connectivity) · `FindHamiltonianCycle` |
| Greedy vertex colouring | Colouring in a given order | [Colouring](../modules/graph-theory.md#colouring) · `GreedyColoring` |
| Welsh-Powell colouring | Greedy colouring by decreasing degree | [Colouring](../modules/graph-theory.md#colouring) · `WelshPowellColoring` |
| Chromatic number (optimal colouring) | Exact backtracking colouring | [Colouring](../modules/graph-theory.md#colouring) · `OptimalColoring`, `GetChromaticNumber` |
| Maximum bipartite matching (augmenting paths, Hall, Berge) | Maximum matching in bipartite graphs | [Bipartite matching](../modules/graph-theory.md#bipartite-matching) · `MaximumBipartiteMatching` |
| Konig's theorem, minimum vertex cover | Cover from alternating paths | [Bipartite matching](../modules/graph-theory.md#bipartite-matching) · `MaximumBipartiteMatching` |
| Hungarian method (assignment problem) | Minimum-cost or maximum-profit assignment with potentials | [Assignment problem and weighted matching](../modules/graph-theory.md#assignment-problem-and-weighted-matching) · `GraphAlgorithms.Assignment` |
| Weighted bipartite matching | Minimum perfect and maximum weight matchings | [Assignment problem and weighted matching](../modules/graph-theory.md#assignment-problem-and-weighted-matching) · `MinimumWeightPerfectMatching`, `MaximumWeightBipartiteMatching` |
| Edmonds' blossom algorithm | Maximum weight and cardinality matching in general graphs | [Matchings in general graphs (blossoms)](../modules/graph-theory.md#matchings-in-general-graphs-blossoms) · `MaximumWeightMatching`, `MaximumCardinalityMatching` |
| Planarity test (path addition, Kuratowski, Euler bounds) | Exact planarity decision via blocks and fragments | [Planarity](../modules/graph-theory.md#planarity) · `IsPlanar` |
| Maximum flow (Edmonds-Karp, max-flow min-cut) | Maximum flow and minimum cut | [Maximum flow](../modules/graph-theory.md#maximum-flow) · `GraphAlgorithms.MaxFlow` |
| Route inspection (Chinese postman), also in mixed graphs with one-way streets | Shortest closed walk over every edge and arc, exact | [Minimum-cost flow, tours and cuts](../modules/graph-theory.md#minimum-cost-flow-tours-and-cuts) · `GraphAlgorithms.RouteInspection` |
| Multigraphs (parallel edges, loops) | Edge ids, multiplicity, adapters to simple graphs | [Multigraphs](../modules/graph-theory.md#multigraphs) · `Multigraph<TVertex>` |
| Walk counting by adjacency matrix powers | Number of walks of length k | [Multigraphs](../modules/graph-theory.md#multigraphs) · `CountWalks` |
| Euler tours in multigraphs (Konigsberg bridges) | Edge-sequence tours over edge ids | [Multigraphs](../modules/graph-theory.md#multigraphs) · `Multigraph<TVertex>.FindEulerianCircuit` |
| Tutte polynomial | Deletion and contraction over the frontier; forests, orientations, chromatic and flow polynomial | [Counting trees and colourings, cliques, isomorphism](../modules/graph-theory.md#counting-trees-and-colourings-cliques-isomorphism) · `GraphAlgorithms.TuttePolynomial` |
| Counting spanning trees, chromatic polynomial | Matrix-tree theorem and exact colouring counts | [Counting trees and colourings, cliques, isomorphism](../modules/graph-theory.md#counting-trees-and-colourings-cliques-isomorphism) · `SpanningTreeCount`, `ChromaticPolynomial` |
| Maximum clique, independent set, vertex cover | Exact search | [Counting trees and colourings, cliques, isomorphism](../modules/graph-theory.md#counting-trees-and-colourings-cliques-isomorphism) · `MaximumClique`, `MaximumIndependentSet`, `MinimumVertexCover` |
| Graph isomorphism and automorphisms | A mapping between two graphs, number of automorphisms | [Counting trees and colourings, cliques, isomorphism](../modules/graph-theory.md#counting-trees-and-colourings-cliques-isomorphism) · `FindIsomorphism`, `AutomorphismCount` |
| Centrality and PageRank | Betweenness, closeness and PageRank | [Centrality](../modules/graph-theory.md#centrality) · `BetweennessCentrality`, `ClosenessCentrality`, `PageRank` |
| Gomory-Hu tree | Minimum cuts between all pairs from n - 1 maximum flows | [Cut trees](../modules/graph-theory.md#cut-trees) · `GomoryHuTree` |
| Dominator tree and dominance frontiers | Immediate dominators of a flow graph | [Dominators](../modules/graph-theory.md#dominators) · `Dominators` |
| Transitive reduction | Fewest arcs with the same reachability | [Transitive reduction](../modules/graph-theory.md#transitive-reduction) · `TransitiveReduction` |
| Tree decomposition and treewidth | Exact for small graphs, bounds beyond | [Tree decompositions](../modules/graph-theory.md#tree-decompositions) · `TreeDecomposition`, `Treewidth` |
| Chordal graphs | Perfect elimination ordering or chordless cycle, cliques, colouring, clique tree | [Chordal graphs](../modules/graph-theory.md#chordal-graphs) · `Chordality` |
| Girth and minimum weight cycle basis | Shortest cycle; cheapest generators of the cycle space | [Cycles and ears](../modules/graph-theory.md#cycles-and-ears) · `Girth`, `MinimumCycleBasis` |
| Ear decomposition | Chains of a 2-edge-connected graph, or the bridges | [Cycles and ears](../modules/graph-theory.md#cycles-and-ears) · `EarDecomposition` |
| Stable matching (Gale-Shapley) | Incomplete lists, capacities, stability check | [Stable matching](../modules/graph-theory.md#stable-matching) · `StableMatching`, `BlockingPairs` |
| Degree sequences (Erdos-Gallai, Havel-Hakimi) | Test and construction | [Degree sequences, tree codes and line graphs](../modules/graph-theory.md#degree-sequences-tree-codes-and-line-graphs) · `IsGraphicalDegreeSequence`, `HavelHakimi` |
| Prufer code | Labelled trees and words, both directions | [Degree sequences, tree codes and line graphs](../modules/graph-theory.md#degree-sequences-tree-codes-and-line-graphs) · `PruferCode`, `TreeFromPruferCode` |
| Line graph | Edges as vertices | [Degree sequences, tree codes and line graphs](../modules/graph-theory.md#degree-sequences-tree-codes-and-line-graphs) · `LineGraph` |
| Steiner tree (Dreyfus-Wagner) | Cheapest tree through terminals | [Steiner trees, domination and feedback vertex sets](../modules/graph-theory.md#steiner-trees-domination-and-feedback-vertex-sets) · `SteinerTree` |
| Minimum dominating set and feedback vertex set | Exact search with size limits | [Steiner trees, domination and feedback vertex sets](../modules/graph-theory.md#steiner-trees-domination-and-feedback-vertex-sets) · `MinimumDominatingSet`, `MinimumFeedbackVertexSet` |
| Planar embedding and Kuratowski subgraph | Certificates for both answers of the planarity test | [Planarity certificates](../modules/graph-theory.md#planarity-certificates) · `Planarity` |

## FunctionalAnalysis

| Feature / algorithm | What it does | Where |
|---|---|---|
| Vector norms (1-norm, max norm, Euclidean norm, p-norm) | Exact norms on R^n with rational coordinates; roots only when needed | [Norms](../modules/functional-analysis.md#norms) · `PNorm / MaximumNorm / EuclideanNorm` |
| Norm axiom check | Verifies positivity, homogeneity and triangle inequality exactly for given elements | [Norms](../modules/functional-analysis.md#norms) · `Norm<T>.VerifyNormAxioms` |
| Banach space distance | Distance d(x,y) = norm of x - y in a normed space | [Banach spaces](../modules/functional-analysis.md#banach-spaces) · `FiniteRealBanachSpace` |
| Cauchy sequence test (Cauchy index) | Tests a finite list pairwise against epsilon and finds the first index from which terms are close | [Banach spaces](../modules/functional-analysis.md#banach-spaces) · `BanachSpace<T>.IsCauchySequence / CauchyIndex` |
| Euclidean inner product (dot product) | Exact scalar product on R^n | [Hilbert spaces and inner products](../modules/functional-analysis.md#hilbert-spaces-and-inner-products) · `EuclideanInnerProduct` |
| Orthogonal projection | Projects a vector onto another vector or subspace exactly | [Hilbert spaces and inner products](../modules/functional-analysis.md#hilbert-spaces-and-inner-products) · `FiniteRealHilbertSpace / HilbertSpace<T>` |
| Gram–Schmidt orthogonalisation (orthonormalisation) | Exact orthogonal vectors, optionally normalised | [Hilbert spaces and inner products](../modules/functional-analysis.md#hilbert-spaces-and-inner-products) · `GramSchmidtOrthogonal / GramSchmidt` |
| Cauchy–Schwarz inequality and parallelogram law check | Exact verification of both identities for given vectors | [Hilbert spaces and inner products](../modules/functional-analysis.md#hilbert-spaces-and-inner-products) · `VerifyCauchySchwarz / VerifyParallelogramLaw` |
| Complex Hilbert space C^n (Hermitian inner product) | Exact inner product, projections and Gram–Schmidt over Gaussian rationals | [Complex inner product spaces](../modules/functional-analysis.md#complex-inner-product-spaces) · `ComplexHilbertSpace` |
| Adjoint, Hermitian, skew-Hermitian, unitary and normal matrices | Exact conjugate transpose and tests for these matrix classes | [Complex inner product spaces](../modules/functional-analysis.md#complex-inner-product-spaces) · `ComplexMatrixOperator` |
| Spectral theorem for Hermitian matrices (spectral decomposition) | Exact eigenprojections, orthogonal eigenbasis and reconstruction A^k via number-field arithmetic | [Complex inner product spaces](../modules/functional-analysis.md#complex-inner-product-spaces) · `SpectralDecomposition` |
| Faddeev–LeVerrier characteristic polynomial | Characteristic polynomial by recursion over Q(i), used in spectral decomposition | [Complex inner product spaces](../modules/functional-analysis.md#complex-inner-product-spaces) · `SpectralDecomposition` |
| Spectral theorem for normal matrices (unitary diagonalisation) | Exact A = U D U* for normal matrices with complex eigenvalues | [Complex inner product spaces](../modules/functional-analysis.md#complex-inner-product-spaces) · `NormalSpectralDecomposition` |
| Complex function spaces L2 (Fourier series with e^{ikx}) | Complex inner product, projection and Fourier coefficients for complex-valued functions | [Complex inner product spaces](../modules/functional-analysis.md#complex-inner-product-spaces) · `ComplexFunctionHilbertSpace / ComplexFunction` |
| Best approximation (least squares, normal equations) | Projection onto a span by exact Gauss elimination with residual and error | [Best approximation and Fourier coefficients](../modules/functional-analysis.md#best-approximation-and-fourier-coefficients) · `ProjectOntoSpan` |
| Gram matrix | Matrix of pairwise inner products of a vector family | [Best approximation and Fourier coefficients](../modules/functional-analysis.md#best-approximation-and-fourier-coefficients) · `GramMatrix` |
| Fourier coefficients for orthogonal systems | Coefficients <u,e_k>/<e_k,e_k> of an expansion | [Best approximation and Fourier coefficients](../modules/functional-analysis.md#best-approximation-and-fourier-coefficients) · `FourierCoefficients` |
| Bessel inequality and Parseval identity | Gap between the squared norm and the sum of squared Fourier terms | [Best approximation and Fourier coefficients](../modules/functional-analysis.md#best-approximation-and-fourier-coefficients) · `BesselGap` |
| Weighted L2 spaces on polynomials (moment method) | Exact inner product of polynomials from moments of a weight | [Function spaces of polynomials and orthogonal polynomials](../modules/functional-analysis.md#function-spaces-of-polynomials-and-orthogonal-polynomials) · `PolynomialInnerProduct` |
| Legendre, Chebyshev, Hermite and Laguerre weights | Built-in weight factories with exact moments | [Function spaces of polynomials and orthogonal polynomials](../modules/functional-analysis.md#function-spaces-of-polynomials-and-orthogonal-polynomials) · `PolynomialInnerProduct.Legendre / ChebyshevFirstKind / Hermite / Laguerre` |
| Custom and discrete weights (discrete orthogonal polynomials) | Weights from an arbitrary function or a finite point set | [Function spaces of polynomials and orthogonal polynomials](../modules/functional-analysis.md#function-spaces-of-polynomials-and-orthogonal-polynomials) · `PolynomialInnerProduct.Weighted / Discrete` |
| Monic orthogonal polynomials by Gram–Schmidt | Orthogonal polynomial sequence for any weight | [Function spaces of polynomials and orthogonal polynomials](../modules/functional-analysis.md#function-spaces-of-polynomials-and-orthogonal-polynomials) · `PolynomialHilbertSpace.OrthogonalPolynomials` |
| Polynomial best approximation (least-squares polynomial fit) | Projection of a function onto polynomials of degree <= n | [Function spaces of polynomials and orthogonal polynomials](../modules/functional-analysis.md#function-spaces-of-polynomials-and-orthogonal-polynomials) · `PolynomialHilbertSpace.BestApproximation` |
| Orthogonal polynomial expansion | Expands a function in the orthogonal polynomial basis | [Function spaces of polynomials and orthogonal polynomials](../modules/functional-analysis.md#function-spaces-of-polynomials-and-orthogonal-polynomials) · `PolynomialHilbertSpace.Expand` |
| Classical orthogonal polynomials by three-term recurrence (Legendre, Chebyshev T/U, Hermite, Laguerre) | Standard-normalised families built from recurrences | [Function spaces of polynomials and orthogonal polynomials](../modules/functional-analysis.md#function-spaces-of-polynomials-and-orthogonal-polynomials) · `OrthogonalPolynomials` |
| L2 spaces of expressions (symbolic inner product) | Inner product of arbitrary expressions by symbolic integration, exact where possible | [Function spaces of expressions](../modules/functional-analysis.md#function-spaces-of-expressions) · `FunctionHilbertSpace / ExpressionInnerProduct` |
| Improper-integral inner products (infinite bounds) | Limits at plus or minus infinity for weights like e^-x | [Function spaces of expressions](../modules/functional-analysis.md#function-spaces-of-expressions) · `ExpressionInnerProduct.PositiveInfinity` |
| Linear functionals and operator norm of a functional | Bounded functionals on normed spaces | [Linear functionals](../modules/functional-analysis.md#linear-functionals) · `CoordinateFunctional` |
| Riesz representation theorem | Functional f(x)=<x,a> built from its representer | [Linear functionals](../modules/functional-analysis.md#linear-functionals) · `RieszFunctional` |
| Linear operators, operator norm and composition | Abstract operator T: X to Y with norm and composition | [Linear operators](../modules/functional-analysis.md#linear-operators) · `LinearOperator<TX,TY> / CompositeOperator` |
| Matrix operator norms (1-norm, infinity-norm, spectral norm, Frobenius norm) | Exact operator norms of rational matrices | [Linear operators](../modules/functional-analysis.md#linear-operators) · `MatrixOperator.OneNorm / InfinityNorm / OperatorNorm / FrobeniusNorm` |
| Adjoint, self-adjoint and normal operator tests | Exact transpose-based checks for real matrices | [Linear operators](../modules/functional-analysis.md#linear-operators) · `MatrixOperator.Adjoint / IsSelfAdjoint / IsNormal` |
| Rayleigh quotient | Quotient <Tx,x>/<x,x> of a self-adjoint operator | [Linear operators](../modules/functional-analysis.md#linear-operators) · `SelfAdjointOperator<T>` |
| Differential operator D^n (bounded on polynomials) | Symbolic derivative operator and its matrix on polynomial spaces | [Linear operators](../modules/functional-analysis.md#linear-operators) · `DifferentialOperator` |
| Integral operator, Hilbert–Schmidt norm | Fredholm-type operator with symbolic kernel and its HS norm | [Linear operators](../modules/functional-analysis.md#linear-operators) · `IntegralOperator` |
| Degenerate (finite-rank) kernel eigenvalues | Exact spectrum and norm of an integral operator with polynomial kernel | [Linear operators](../modules/functional-analysis.md#linear-operators) · `IntegralOperator.Eigenvalues / IsDegenerate` |
| Nyström method (Gauss–Legendre discretisation) | Approximates the spectrum and norm of an integral operator by quadrature | [Linear operators](../modules/functional-analysis.md#linear-operators) · `IntegralOperator.Nystrom` |
| Cyclic Jacobi eigenvalue method | Symmetric eigenvalue iteration used in Nyström | [Linear operators](../modules/functional-analysis.md#linear-operators) · `IntegralOperator.Nystrom` |
| Affine arithmetic (rigorous enclosures over boxes) | Shared noise symbols, so $x - x = 0$; products and exp, ln, sqrt, sin, cos with proven linearisation error; intersected with interval arithmetic | [Affine arithmetic](../modules/functional-analysis.md#affine-arithmetic) · `AffineForm`, `NoiseSymbol`, `AffineArithmetic.Bound` |
| Certified spectrum of integral operators (rigorous eigenvalue intervals) | Interval enclosures of eigenvalues and singular values with Weyl perturbation bounds | [Certified spectra of integral operators](../modules/functional-analysis.md#certified-spectra-of-integral-operators) · `IntegralOperator.CertifiedSpectrum / SpectralEnclosure` |
| Green's function kernels (kernels piecewise polynomial across the diagonal) | L2 projection of such kernels with exact error bound | [Certified spectra of integral operators](../modules/functional-analysis.md#certified-spectra-of-integral-operators) · `CertifiedSpectrum` |
| Taylor enclosure of smooth kernels with interval arithmetic | Polynomial approximation with rigorous remainder bound | [Certified spectra of integral operators](../modules/functional-analysis.md#certified-spectra-of-integral-operators) · `CertifiedSpectrum` |
| Descartes rule of signs bisection | Counts and isolates real eigenvalues exactly | [Certified spectra of integral operators](../modules/functional-analysis.md#certified-spectra-of-integral-operators) · `CertifiedSpectrum` |
| Spectrum and spectral radius of matrices | All eigenvalues, complex ones included, with algebraic multiplicity | [Spectra in finite dimension](../modules/functional-analysis.md#spectra-in-finite-dimension) · `MatrixOperator.Spectrum / SpectralRadius / FiniteSpectrum` |
| Rational root theorem and squarefree decomposition | Exact rational eigenvalues and multiplicities from the characteristic polynomial | [Spectra in finite dimension](../modules/functional-analysis.md#spectra-in-finite-dimension) · `FiniteSpectrum` |
| Weierstrass (Durand–Kerner) root iteration | Simultaneous approximation of all polynomial roots in complex rational arithmetic | [Spectra in finite dimension](../modules/functional-analysis.md#spectra-in-finite-dimension) · `FiniteSpectrum` |
| Continued-fraction recognition of rational roots (Legendre theorem) | Detects roots that are exactly rational after numerical iteration | [Spectra in finite dimension](../modules/functional-analysis.md#spectra-in-finite-dimension) · `FiniteSpectrum` |
| Eigenvectors and geometric multiplicity (eigensystem) | Eigenvector bases exact in quadratic or number fields | [Spectra in finite dimension](../modules/functional-analysis.md#spectra-in-finite-dimension) · `MatrixOperator.EigenSystem` |

## Units

| Feature / algorithm | What it does | Where |
|---|---|---|
| SI base dimensions and dimension exponents | Seven exact rational exponents describing any physical dimension | [The SI system and dimensional analysis](../modules/units.md#the-si-system-and-dimensional-analysis) · `Dimensions` |
| Dimensional analysis (dimensional consistency check) | Checks addition compatibility and equation consistency of quantities | [The SI system and dimensional analysis](../modules/units.md#the-si-system-and-dimensional-analysis) · `DimensionalAnalysis.ValidateEquation / AreAdditionCompatible` |
| Derived dimensions catalogue (force, energy, pressure, power, ...) | Ready-made dimension constants for common derived quantities | [The SI system and dimensional analysis](../modules/units.md#the-si-system-and-dimensional-analysis) · `Dimensions.ForceDimension` |
| Unit expression parser (kg*m/s^2, km/h) | Parses compound units with SI prefixes and rational exponents | [Unit expressions](../modules/units.md#unit-expressions) · `PhysicalUnit.Parse` |
| SI prefixes yocto to yotta | Exact prefix scaling in parsed units | [Unit expressions](../modules/units.md#unit-expressions) · `PhysicalUnit.Parse` |
| Rational exponents of units and quantities (roots) | Fractional powers with exact dimension exponents | [Rational exponents](../modules/units.md#rational-exponents) · `Quantity.Pow / Quantity.Root` |
| Angle units (degree, radian, gradian, arc minute, turn) with exact pi factors | Exact angle conversions through powers of pi | [Angles and affine temperature scales](../modules/units.md#angles-and-affine-temperature-scales) · `PhysicalUnit.PiPower` |
| Affine temperature units (Celsius, Fahrenheit) in unit expressions | Offset-aware conversion, offset dropped inside products | [Angles and affine temperature scales](../modules/units.md#angles-and-affine-temperature-scales) · `PhysicalUnit.Offset` |
| Dynamic quantities (run-time dimension, exact value) | Quantity with parsed unit, checked arithmetic and conversion | [Dynamic quantities and consistent arithmetic](../modules/units.md#dynamic-quantities-and-consistent-arithmetic) · `Quantity` |
| Typed to dynamic quantity conversion | Exact conversion between Length<T> etc. and Quantity | [Dynamic quantities and consistent arithmetic](../modules/units.md#dynamic-quantities-and-consistent-arithmetic) · `IQuantityConvertible.ToQuantity / FromQuantity` |
| Approximate results printed as decimals | Rounded values show `≈` and the digits asked for; exact values keep their fraction | [Rounded results](../modules/earth.md#rounded-results) · `Quantity.IsApproximate / ApproximateDigits` |
| Buckingham π theorem (dimensionless groups) | Computes independent dimensionless products as the null space of the dimension matrix | [Buckingham π theorem](../modules/units.md#buckingham-π-theorem) · `DimensionalAnalysis.BuckinghamPi` |
| Unit conversion with typed quantities | Typed generic quantities converting through the SI base unit | [Quantities and conversion](../modules/units.md#quantities-and-conversion) · `Length<T>.ToUnit / As` |
| Amounts, concentrations and molar quantities (2.Moles(), 18.GramsPerMole()) | Typed quantities for chemistry | [Quantities and conversion](../modules/units.md#quantities-and-conversion) · `ChemistryShortForms` |
| Number-literal short forms (5.Feet(), 2.5.Hours()) | Shortest syntax to create typed quantities | [Quantities and conversion](../modules/units.md#quantities-and-conversion) · `QuantityShortForms` |
| Conversion steps (worked conversion) | Reports factor chain of a conversion through Steps | [Conversion steps](../modules/units.md#conversion-steps) · `ToUnit with Steps.Capture` |
| Temperature scale conversion (Celsius, Fahrenheit, Kelvin, Rankine, Delisle, Newton, Réaumur, Rømer) | Affine conversions through kelvin | [Temperature: affine conversions](../modules/units.md#temperature-affine-conversions) · `Temperature<T>` |
| Temperature intervals (differences) | Offset-free temperature differences | [Temperature: affine conversions](../modules/units.md#temperature-affine-conversions) · `TemperatureInterval<T>` |
| Cross-type quantity arithmetic (v = s/t, F = m a, P = U I, Ohm's law) | Operators returning the physically correct quantity type | [Arithmetic between quantities](../modules/units.md#arithmetic-between-quantities) · `Length<T> / Duration<T> operators` |
| Bulk conversion of quantity sequences | Convert, normalise, tabulate and pick best units for collections | [Converting collections: `QuantityConverter`](../modules/units.md#converting-collections-quantityconverter) · `QuantityConverter` |
| Imperial / SI system conversion | Converts lengths, masses, temperatures and pressures between systems | [Unit systems: `UnitSystemConverter`](../modules/units.md#unit-systems-unitsystemconverter) · `UnitSystemConverter.ImperialToSI / SIToImperial` |
| Best display unit selection | Chooses a readable unit from magnitude | [Unit systems: `UnitSystemConverter`](../modules/units.md#unit-systems-unitsystemconverter) · `UnitSystemConverter.ToBestDisplayUnit` |
| SIMD batch unit conversion | Vectorised conversion of double arrays | [Batch conversion and performance helpers](../modules/units.md#batch-conversion-and-performance-helpers) · `PerformanceOptimization.ConvertBatch` |
| Exact fraction quantities (Rational) | Exact fraction number type for quantities | [Exact arithmetic with `Rational`](../modules/units.md#exact-arithmetic-with-rational) · `Rational` |
| Solving with units | Units and kinds of numbers (whole minutes) on variables, units on values, in equations, systems, conditions and optima: the unit of the unknown is inferred, equations that do not fit are refused | [Solving with units](solving.md#solving-with-units) · `UnitSolver`, `VariableUnits` |
| Calculus with units | Values, derivatives, definite integrals and initial value problems with quantities | [Solving with units](solving.md#solving-with-units) · `UnitCalculus`, `QuantityDifferentialSolution` |
| Generic quantities (Quantity<T>) | Quantity over any number type or Expression with run-time unit check and BCL operator interfaces | [Generic quantities](../modules/units.md#generic-quantities-quantityt) · `Quantity<T>` |
| Length units | Metre, foot, inch, mile, nautical mile and more | [Length (`Length<TNumber>`, `LengthUnit`)](../modules/units.md#length-lengthtnumber-lengthunit) · `Length<T>` |
| Mass units | Kilogram, gram, pound, ounce, tonne and more | [Mass (`Mass<TNumber>`, `MassUnit`)](../modules/units.md#mass-masstnumber-massunit) · `Mass<T>` |
| Duration units | Second to day and smaller units | [Duration (`Duration<TNumber>`, `DurationUnit`)](../modules/units.md#duration-durationtnumber-durationunit) · `Duration<T>` |
| Electric current units | Ampere and multiples | [Electric Current (`ElectricCurrent<TNumber>`, `ElectricCurrentUnit`)](../modules/units.md#electric-current-electriccurrenttnumber-electriccurrentunit) · `ElectricCurrent<T>` |
| Temperature units table | Scale list with offset formulas | [Temperature (`Temperature<TNumber>`, `TemperatureUnit`)](../modules/units.md#temperature-temperaturetnumber-temperatureunit) · `Temperature<T>` |
| Area units | Square metre, hectare, acre and others | [Area (`Area<TNumber>`, `AreaUnit`)](../modules/units.md#area-areatnumber-areaunit) · `Area<T>` |
| Volume units | Litre, gallon, cubic units | [Volume (`Volume<TNumber>`, `VolumeUnit`)](../modules/units.md#volume-volumetnumber-volumeunit) · `Volume<T>` |
| Speed units | m/s, km/h, mph, knots | [Speed (`Speed<TNumber>`, `SpeedUnit`)](../modules/units.md#speed-speedtnumber-speedunit) · `Speed<T>` |
| Acceleration units | m/s^2, standard gravity | [Acceleration (`Acceleration<TNumber>`, `AccelerationUnit`)](../modules/units.md#acceleration-accelerationtnumber-accelerationunit) · `Acceleration<T>` |
| Force units | Newton, pound-force and others | [Force (`Force<TNumber>`, `ForceUnit`)](../modules/units.md#force-forcetnumber-forceunit) · `Force<T>` |
| Pressure units | Pascal, bar, atmosphere, psi, torr | [Pressure (`Pressure<TNumber>`, `PressureUnit`)](../modules/units.md#pressure-pressuretnumber-pressureunit) · `Pressure<T>` |
| Energy units | Joule, kWh, calorie, eV | [Energy (`Energy<TNumber>`, `EnergyUnit`)](../modules/units.md#energy-energytnumber-energyunit) · `Energy<T>` |
| Power units | Watt, horsepower | [Power (`Power<TNumber>`, `PowerUnit`)](../modules/units.md#power-powertnumber-powerunit) · `Power<T>` |
| Electric charge units | Coulomb, ampere-hour | [Electric Charge (`ElectricCharge<TNumber>`, `ElectricChargeUnit`)](../modules/units.md#electric-charge-electricchargetnumber-electricchargeunit) · `ElectricCharge<T>` |
| Electric potential units | Volt and multiples | [Electric Potential (`ElectricPotential<TNumber>`, `ElectricPotentialUnit`)](../modules/units.md#electric-potential-electricpotentialtnumber-electricpotentialunit) · `ElectricPotential<T>` |
| Electric resistance units | Ohm and multiples | [Electric Resistance (`ElectricResistance<TNumber>`, `ElectricResistanceUnit`)](../modules/units.md#electric-resistance-electricresistancetnumber-electricresistanceunit) · `ElectricResistance<T>` |
| Volumetric flow rate units | m^3/s, L/min, gal/min | [Volumetric Flow Rate (`VolumetricFlowRate<TNumber>`, `VolumetricFlowRateUnit`)](../modules/units.md#volumetric-flow-rate-volumetricflowratetnumber-volumetricflowrateunit) · `VolumetricFlowRate<T>` |
| Exact conversion factors | Which factors are exactly defined and how number types treat them | [Exact vs. approximate](../modules/units.md#exact-vs-approximate) · `Exact.Of` |
| Typed units on the shared kernel | Each unit enum member as a catalog `PhysicalUnit` with the same exact factor | [Supported quantities](../modules/units.md#supported-quantities-and-units) · `ToPhysicalUnit` |
| Astronomical units | `au`, `yr` (Julian year), `ly`, `pc`, exact factors, `1.AstronomicalUnits()`, `10.Parsecs()` | [Units](../modules/units.md#astronomical-units) · `AstronomicalShortForms` |
| Units as objects | `100 * PhysicalUnit.Millimeter`, `q.In(PhysicalUnit.Inch)`, `VectorQuantity.Of(PhysicalUnit.KilometerPerHour, ...)` | [Units](../modules/units.md#units-as-objects) · `PhysicalUnit`, `Quantity`, `VectorQuantity` |
| Units of a dimension and exact quantities | Known units with exactness; `.Exact` on whole numbers | [Units of a dimension](../modules/units.md#exact-quantities-from-whole-numbers-and-the-units-of-a-dimension) · `PhysicalUnit.Known` |

## Physics

| Feature / algorithm | What it does | Where |
|---|---|---|
| Decay chains | Bateman solution, equilibrium, dating | [Physics](../modules/physics.md#decay-chains) · `Nuclide`, `DecayChain` |
| Special relativity | Four-momentum, boosts, Wigner rotation, decays, proper time | [Physics](../modules/physics.md#special-relativity) · `LorentzTransformation`, `Relativity`, `Worldline` |
| Stress and strain | Principal stresses, Mohr circle, yield criteria, rosette, Hooke | [Physics](../modules/physics.md#stress-and-strain) · `StressTensor`, `IsotropicMaterial` |
| Lagrangian mechanics | Equations of motion from $T - V$ or point masses with variables as coordinates, mass matrix, generalised forces, Rayleigh damping, holonomic constraints with multipliers | [Analytical mechanics](../modules/physics.md#analytical-mechanics) · `Mechanics.Lagrangian, Mechanics.Particles` |
| Hamiltonian mechanics | Legendre transform, canonical equations, Poisson bracket, conserved quantities | [Analytical mechanics](../modules/physics.md#analytical-mechanics) · `HamiltonianSystem` |
| Equilibria and normal modes | Equilibrium search, linearisation, exact squared frequencies and shapes | [Analytical mechanics](../modules/physics.md#analytical-mechanics) · `MechanicalSystem.NormalModes` |
| Symplectic simulation | Störmer-Verlet or implicit midpoint without allocation, step as a duration, states read by coordinate, energy drift report | [Analytical mechanics](../modules/physics.md#analytical-mechanics) · `MechanicalSimulator<T>` |
| Solving formulas with variables and quantities | `law.Solve(variable, variable.Is(quantity))` with exact, typed results; wrong kinds do not compile | [Solving with variables and quantities](../modules/physics.md#solving-with-variables-and-quantities) · `PhysicsVariables, PhysicalVariable<TKind>` |
| Physical formula objects (law as expression pair with units) | Symbolic laws with variables, SI units and dimensions | [Formulas, variables and units](../modules/physics.md#formulas-variables-and-units) · `PhysicalFormula / PhysicalVariable` |
| Solving a law for an unknown (rearrangement) | Exact rearrangement and evaluation with bindings | [Solving for an unknown](../modules/physics.md#solving-for-an-unknown) · `PhysicalFormula.Solve / SolveFor` |
| All real solutions of a law (SolveAll) | Polynomial, quotient and radical laws solved for every real root | [Solving for an unknown](../modules/physics.md#solving-for-an-unknown) · `PhysicalFormula.SolveAll` |
| Symbolic isolation of a single unknown (inverse functions) | Undoes operations around the unknown, principal branch | [Unknowns under roots and inside functions](../modules/physics.md#unknowns-under-roots-and-inside-functions) · `PhysicalFormula.SolveFor` |
| Radical elimination (squaring with extraneous-root check) | Frees equations of nested roots and filters spurious solutions | [Unknowns under roots and inside functions](../modules/physics.md#unknowns-under-roots-and-inside-functions) · `PhysicalFormula.SolveAll` |
| Worked solution steps | Records law, rearrangement, substitution and result | [Steps](../modules/physics.md#steps) · `Steps.Capture` |
| Solving with quantities in any unit | Dimension-checked unit-aware solving returning a Quantity | [Solving with quantities in any unit](../modules/physics.md#solving-with-quantities-in-any-unit) · `SolveQuantity` |
| Exact SI defining constants (c, h, e, k_B, N_A, R, g_n, atm) | Exact rational physical constants | [Physical constants](../modules/physics.md#physical-constants) · `PhysicalConstants` |
| Kinematics laws (uniform motion, v = v0 + a t, displacement, centripetal acceleration) | Catalogue of motion formulas | [Catalogue](../modules/physics.md#catalogue) · `PhysicsFormulas.Kinematics` |
| Newtonian dynamics (Newton's laws, momentum, weight, friction) | Force and momentum laws | [Catalogue](../modules/physics.md#catalogue) · `PhysicsFormulas.Dynamics` |
| Collisions | Elastic, partly elastic and inelastic on a line, discs and spheres with friction and spin, solve for any letter | [Collisions](../modules/physics.md#collisions-and-impulse) · `Collision`, `MovingBody`, `ContactBody` |
| Impulse | Force over time, change of momentum, average force, angular impulse | [Collisions](../modules/physics.md#collisions-and-impulse) · `Impulse` |
| Lever and statics | Balance, unknown force or position, bearing reaction, centre of percussion | [Lever](../modules/physics.md#lever-and-statics) · `Lever` |
| Impacts in simulations | Contacts located inside the step, restitution, rest speed, energy accounting | [Contacts](../modules/physics.md#contacts-in-the-simulator) · `Contact`, `ContactImpact` |
| Work, energy and power | Work, kinetic and potential energy, power | [Catalogue](../modules/physics.md#catalogue) · `PhysicsFormulas.WorkEnergy` |
| Oscillations (Hooke's law, spring and pendulum period) | Harmonic oscillation laws | [Catalogue](../modules/physics.md#catalogue) · `PhysicsFormulas.Oscillations` |
| Ideal gas law | pV = nRT with exact R | [Catalogue](../modules/physics.md#catalogue) · `PhysicsFormulas.Thermodynamics.IdealGas` |
| Electric circuits (Ohm, Kirchhoff, series and parallel resistance) | DC circuit laws | [Catalogue](../modules/physics.md#catalogue) · `PhysicsFormulas.Electricity` |
| Geometrical optics (thin lens, mirror, Snell's law, grating, photon energy, de Broglie wavelength) | Optics and quantum-optics laws | [Catalogue](../modules/physics.md#catalogue) · `PhysicsFormulas.Optics` |
| Rotational mechanics (moment of inertia, parallel-axis theorem, angular momentum, torque) | Rigid-body rotation laws | [Catalogue](../modules/physics.md#catalogue) · `PhysicsFormulas.Rotation` |
| Waves and Doppler effect | Phase velocity, string wave speed, Doppler shifts, spherical intensity | [Catalogue](../modules/physics.md#catalogue) · `PhysicsFormulas.Waves` |
| Electrostatics (Coulomb's law, capacitors, field strength) | Field and capacitor laws | [Catalogue](../modules/physics.md#catalogue) · `PhysicsFormulas.Electrostatics` |
| Magnetism (Lorentz force, induction, solenoid, inductor energy) | Magnetic field and induction laws | [Catalogue](../modules/physics.md#catalogue) · `PhysicsFormulas.Magnetism` |
| Heat and thermodynamics (sensible heat, thermal expansion, first law, Carnot efficiency, heat conduction, isothermal process) | Thermal laws | [Catalogue](../modules/physics.md#catalogue) · `PhysicsFormulas.Thermodynamics` |
| Vector quantities with units | Exact vector with SI dimension, dot and cross product | [Vector quantities](../modules/physics.md#vector-quantities) · `VectorQuantity` |
| Vector laws of mechanics and electromagnetism (torque, Lorentz force, Coulomb field, collisions) | Dimension-checked vector formulas | [Vector quantities](../modules/physics.md#vector-quantities) · `VectorLaws` |
| Dimensional consistency check of a law | Checks both sides and every rearrangement for equal dimension | [Dimensional analysis](../modules/physics.md#dimensional-analysis) · `PhysicalFormula.IsDimensionallyConsistent / DimensionOf` |
| Potential flow | Uniform flow, source, vortex, doublet, corner, cylinder: velocity, pressure, stagnation points, lift, SVG | [Physics](../modules/physics.md#potential-flow-in-the-plane) · `PotentialFlow` |
| Joukowsky aerofoil | Conformal map, circulation from the trailing edge, lift per length | [Physics](../modules/physics.md#potential-flow-in-the-plane) · `JoukowskiAerofoil` |
| Partition function, Ising model | Thermal ensembles; exact counting of lattice states, Metropolis estimate | [Physics](../modules/physics.md#statistical-mechanics) · `ThermalEnsemble`, `IsingLattice` |
| Bose and Fermi gas | Occupation numbers, condensation temperature, Fermi energy | [Physics](../modules/physics.md#statistical-mechanics) · `QuantumGas` |

## Quantum

| Feature / algorithm | What it does | Where |
|---|---|---|
| Exact qubit states and basis encoding | Normalised state vectors with exactly checked normalisation | [States](../modules/quantum.md#states) · `QuantumState` |
| Bell, GHZ and W states | Ready-made entangled states | [States](../modules/quantum.md#states) · `QuantumState.Bell / Ghz / W` |
| Exact cyclotomic amplitudes (roots of unity and surds, Gauss sums) | Amplitude field with unique representation and exact equality | [Exact amplitudes](../modules/quantum.md#exact-amplitudes) · `CyclotomicNumber` |
| Exact measurement probabilities | Probabilities as exact field elements | [Exact amplitudes](../modules/quantum.md#exact-amplitudes) · `QuantumState.ExactProbability` |
| Quantum gates (H, X, Y, Z, S, T) | Exact unitary single-qubit gates | [Gates](../modules/quantum.md#gates) · `QuantumGate` |
| Rotation and phase gates (Rx, Ry, Rz) | Rotations by rational multiples of pi | [Gates](../modules/quantum.md#gates) · `QuantumGate.Rx / Ry / Rz / Phase` |
| Controlled gates (CNOT, CZ, SWAP, Toffoli, Fredkin) | Multi-qubit gates and controlled-U construction | [Gates](../modules/quantum.md#gates) · `QuantumGate.CNOT / Toffoli / Controlled` |
| Quantum Fourier transform (QFT) | Exact QFT on up to 10 qubits | [Gates](../modules/quantum.md#gates) · `QuantumGate.Qft` |
| Quantum circuit builder | Records gate sequences with operator shorthands | [Gates](../modules/quantum.md#gates) · `QuantumCircuit` |
| Schmidt rank and product-state test | Entanglement test across a bipartition by exact rank | [Entanglement and density matrices](../modules/quantum.md#entanglement-and-density-matrices) · `QuantumState.SchmidtRank` |
| Density matrix and partial trace (reduced state) | Mixed-state calculus with exact entries | [Entanglement and density matrices](../modules/quantum.md#entanglement-and-density-matrices) · `DensityMatrix` |
| Quantum channels (Kraus operators) | Applies completely positive maps with completeness check | [Entanglement and density matrices](../modules/quantum.md#entanglement-and-density-matrices) · `DensityMatrix.ApplyChannel` |
| Purity, fidelity and expectation value | Exact state diagnostics | [Entanglement and density matrices](../modules/quantum.md#entanglement-and-density-matrices) · `DensityMatrix.ExactPurity / Fidelity / Expectation` |
| Von Neumann entropy, trace distance, quantum relative entropy | Spectral quantities via cyclic Jacobi on a real symmetric embedding | [Entanglement and density matrices](../modules/quantum.md#entanglement-and-density-matrices) · `DensityMatrix.VonNeumannEntropy / TraceDistance / RelativeEntropy` |
| Deutsch–Jozsa algorithm | Decides constant versus balanced function exactly | [Algorithms](../modules/quantum.md#algorithms) · `QuantumAlgorithms.DeutschJozsa` |
| Bernstein–Vazirani algorithm | Recovers a hidden bit string in one query | [Algorithms](../modules/quantum.md#algorithms) · `QuantumAlgorithms` |
| Grover search | Amplitude amplification with exact success probability | [Algorithms](../modules/quantum.md#algorithms) · `QuantumAlgorithms.Grover / GroverIterations` |
| Quantum phase estimation | Exact counting register and outcome probabilities | [Algorithms](../modules/quantum.md#algorithms) · `QuantumAlgorithms.PhaseEstimation` |
| Shor's algorithm (integer factorisation) | Simulated factoring with exact order-finding distribution and continued-fraction post-processing | [Shor's algorithm](../modules/quantum.md#shors-algorithm) · `QuantumAlgorithms.Shor` |
| Quantum order finding | Exact distribution of the counting register | [Shor's algorithm](../modules/quantum.md#shors-algorithm) · `QuantumAlgorithms.OrderFinding` |
| Continued-fraction post-processing of measurement outcomes | Recovers the order from a measured phase | [Shor's algorithm](../modules/quantum.md#shors-algorithm) · `QuantumAlgorithms.Shor` |
| Scope of exact quantum simulation | Size limits and excluded algorithms (QAOA, thermal states) | [Scope of the exact simulation](../modules/quantum.md#scope-of-the-exact-simulation) · `QuantumState` |
| Clebsch-Gordan and Wigner symbols | Exact signed square roots | [Angular momentum](../modules/quantum.md#angular-momentum) · `AngularMomentum` |
| Spin matrices and coupling | Any spin $j$ | [Angular momentum](../modules/quantum.md#angular-momentum) · `AngularMomentum` |
| Stabilizer (Clifford) simulation | Tableau with exact probabilities | [Stabilizer circuits and codes](../modules/quantum.md#stabilizer-circuits-and-codes) · `StabilizerState`, `StabilizerCode` |
| 3-, 5- and 7-qubit codes | Syndrome measurement and correction | [Stabilizer circuits and codes](../modules/quantum.md#stabilizer-circuits-and-codes) · `StabilizerState`, `StabilizerCode` |
| PPT test and concurrence | Exact entanglement tests on density matrices | [Entanglement measures](../modules/quantum.md#entanglement-measures) · `Entanglement` |
| Hydrogen-like states | Exact orbitals, expectation values, radial nodes, transitions, orbital pictures | [Quantum](../modules/quantum.md#hydrogen-like-and-oscillator-states) · `HydrogenState` |
| Harmonic oscillator states | Hermite wave functions, moments, nodes, energy | [Quantum](../modules/quantum.md#hydrogen-like-and-oscillator-states) · `OscillatorState` |

## Control

| Feature / algorithm | What it does | Where |
|---|---|---|
| Transfer functions | Exact rational $N(s)/D(s)$ with cancellation, poles, zeros, DC gain | [Transfer functions](../modules/control.md#transfer-functions) · `TransferFunction` |
| Series, parallel and feedback connection | `*`, `+`, `-`, `/` and the closed loop $G/(1+GH)$ | [Transfer functions](../modules/control.md#transfer-functions) · `TransferFunction.Feedback` |
| Transfer functions with parameters | Connections, DC gain and stability conditions with letters as coefficients | [Transfer functions with letters](../modules/control.md#transfer-functions-with-letters) · `ParametricTransferFunction` |
| Routh–Hurwitz test | Routh array, right-half-plane root count, zero-pivot ($\varepsilon$) and zero-row (auxiliary polynomial) rules | [Routh–Hurwitz stability](../modules/control.md#routhhurwitz-stability) · `Routh.Analyze` |
| Stability range of a gain | Set of $K$ with a stable polynomial, exact endpoints | [A symbolic gain](../modules/control.md#a-symbolic-gain) · `Routh.StabilityRange`, `TransferFunction.StableGainRange` |
| Balanced truncation | Balanced realization and model reduction of stable state-space models with Hankel singular values and an $H_\infty$ error bound, also MIMO and discrete time | [Balanced truncation](../modules/control.md#balanced-truncation) · `StateSpace.BalancedTruncation`, `Balance` |
| State-space models | Controllability and observability matrices and ranks, poles, stability | [State-space models](../modules/control.md#state-space-models) · `StateSpace` |
| State space and transfer function | $C(sI-A)^{-1}B+D$ exactly, controllable canonical form | [State-space models](../modules/control.md#state-space-models) · `StateSpace.ToTransferFunction`, `FromTransferFunction` |
| Step and impulse response | Exact time-domain expressions by inverse Laplace transform | [Step and impulse response](../modules/control.md#step-and-impulse-response) · `TransferFunction.StepResponse` |
| Frequency response | Exact real and imaginary part, magnitude and phase expressions, Bode and Nyquist samples, corner frequencies | [Frequency response](../modules/control.md#frequency-response) · `TransferFunction.Magnitude / PhaseRadians / Bode` |
| Gain and phase margins | Crossover frequencies from polynomials in the squared frequency, exact margins, Nyquist criterion count through Routh | [Margins and the Nyquist criterion](../modules/control.md#margins-and-the-nyquist-criterion) · `TransferFunction.GainMargin / PhaseMargin` |
| Root locus basics | Asymptotes, centroid, breakaway points, imaginary-axis crossing gain | [Root locus](../modules/control.md#root-locus) · `TransferFunction.RootLocus` |
| Discrete-time transfer function | $H(z)$ over $\mathbb{Q}$, Jury stability, DC gain, step response by recursion | [Discrete time](../modules/control.md#discrete-time) · `DiscreteTransferFunction` |
| Tustin and zero-order-hold discretisation | Exact bilinear transform; ZOH through the matrix exponential (exact for nilpotent $A$) | [Discrete time](../modules/control.md#discrete-time) · `TransferFunction.Tustin`, `StateSpace.ZeroOrderHold` |
| Pole placement and observers | Ackermann's formula over $\mathbb{Q}$, verified closed-loop poles, observer by duality, gains of small norm with several inputs | [State feedback and observers](../modules/control.md#state-feedback-and-observers) · `StateSpace.Ackermann`, `PlaceObserver` |
| LQR | Exact single-input solutions in radicals (continuous up to 8 states, discrete up to 4), rational MIMO solutions, Riccati to any number of digits or in `double` | [LQR and Kalman filter](../modules/control.md#lqr-and-kalman-filter) · `Lqr` |
| Lyapunov with letters | Continuous and discrete Lyapunov equations and squared H2 norms for matrices with symbols, with uniqueness and Hurwitz/Jury conditions | [Lyapunov equations and H2 norms with letters](../modules/control.md#lyapunov-equations-and-h2-norms-with-letters) · `Lyapunov`, `StateSpace` |
| Parametric H2 norm and ISE | Squared H2 norm of a transfer function with letters, exact global minimiser over the stabilising values of one parameter | [Lyapunov equations and H2 norms with letters](../modules/control.md#lyapunov-equations-and-h2-norms-with-letters) · `ParametricTransferFunction` |
| Stability region | Boundary curves of the stability region in two parameters and an exact membership test | [Stability region for two parameters](../modules/control.md#stability-region-for-two-parameters) · `Routh.StabilityRegion` |
| Kalman filter | Predict/update steps, steady-state gain through the dual Riccati equation; exact steady-state filters (one output) and rational multi-output continuous filters | [LQR and Kalman filter](../modules/control.md#lqr-and-kalman-filter) · `KalmanFilter` |
| MIMO transfer matrix | $C(sI-A)^{-1}B+D$ as a matrix of rational functions | [Multi-input multi-output models](../modules/control.md#multi-input-multi-output-models) · `StateSpace.ToTransferMatrix` |
| Stability conditions in several parameters | Inequalities for a stable polynomial with letters | [Several parameters](../modules/control.md#several-parameters) · `Routh.StabilityConditions` |
| Dead time and Padé approximation | Loops with $e^{-sT}$: margins, closed-loop poles, step response | [Dead time](../modules/control.md#dead-time) · `TransferFunction.PadeDelay`, `DelayMargin` |
| Symbolic zero-order hold with input delay | Exact discrete model for any rational delay, with symbolic exponentials | [Dead time](../modules/control.md#dead-time) · `StateSpace.ZeroOrderHoldSymbolic` |
| Gramians, Lyapunov equations, $H_\infty$ norm | Exact Gramians, peak gain to any number of digits | [Connections, Gramians and norms](../modules/control.md#connections-gramians-and-norms) · `Lyapunov.Continuous`, `HInfinityNorm` |
| Moment matching | Reduced transfer functions, transfer matrices and state-space models with the same leading moments | [Model reduction](../modules/control.md#model-reduction) · `MatchMoments`, `ReduceOrder` |
| Additive decomposition | Exact split into a stable part and the integrators and unstable poles, used by the reductions | [Model reduction](../modules/control.md#model-reduction) · `AdditiveDecomposition` |
| Multi-rate networks | Exact lifted model of series, parallel and feedback networks of blocks with rational sample times | [Discrete time](../modules/control.md#discrete-time) · `DiscreteStateSpace.LiftedNetwork` |
| Quantities with units | Sample and dead times, frequencies in Hz or rad/s | [Control](../modules/control.md) |

## Circuits

| Feature / algorithm | What it does | Where |
|---|---|---|
| Per unit | Bases as objects, exact conversion between bases, transformers between two bases | [Circuits](../modules/circuits.md#per-unit-and-load-flow) · `PerUnitBase`, `PerUnitTransformer` |
| Load flow | Newton's method for slack, PV and PQ buses; exact two-bus solutions and largest transferable power | [Circuits](../modules/circuits.md#per-unit-and-load-flow) · `LoadFlow.Solve`, `TwoBus`, `MaximumLoad` |
| DC motor | Exact steady state, speed over torque, efficiency, exact start-up | [Circuits](../modules/circuits.md#machines) · `DcMotor` |
| Induction machine | Torque over slip, breakdown point, slips for a torque, operating points with stability | [Circuits](../modules/circuits.md#machines) · `InductionMachine`, `LoadLine` |
| Switched converters | Buck, boost, buck-boost in CCM and DCM, designs, periodic steady state | [Circuits](../modules/circuits.md#switched-converters) · `SwitchedConverter` |
| Pulse width modulation | Mean, RMS and exact Fourier coefficients | [Circuits](../modules/circuits.md#switched-converters) · `PulseWidthModulation` |
| Circuit description | Resistors, capacitors, inductors, independent and controlled sources and ideal op-amps as an immutable collection | [Circuits](../modules/circuits.md#circuits-and-elements) · `Circuit` |
| Wiring by objects | Nodes, parts and pins chained with `&` (series), `\|` (parallel) or `Plug`, names taken from variables, queries by part and pin | [Circuits](../modules/circuits.md#wiring-rules) · `Circuit.Nodes`, `Part` |
| Blocks | A circuit as a part of another one, nested; parts and pins of the definition reached by object | [Circuits](../modules/circuits.md#wiring-rules) · `Part.Block`, `block[r1]` |
| Name capture | A method takes the name of the variable its result is assigned to | [Circuits](../modules/circuits.md#wiring-rules) · `CapturesNameAttribute` |
| DC operating point | Exact voltages, currents and powers with numbers or letters | [Circuits](../modules/circuits.md#dc-operating-point) · `Circuit.SolveDc` |
| s-domain analysis and transfer functions | Voltages and currents, $H(s)$ to a node or element and input impedance | [Circuits](../modules/circuits.md#the-s-domain) · `Circuit.SolveLaplace`, `Circuit.TransferFunction` |
| Natural modes and internal stability | The uncancelled determinant with Hurwitz conditions | [Circuits](../modules/circuits.md#natural-modes-and-stability) · `Circuit.ModePolynomial`, `Circuit.StabilityConditions` |
| AC analysis and power | Exact phasors, impedances, complex, active, reactive and apparent power at a frequency in Hz (exactly $2\pi f$), a rational or letter angular frequency; superposition | [Circuits](../modules/circuits.md#ac-analysis) · `Circuit.SolveAc` |
| Coupled inductors and ideal transformer | Dot convention, coupling factor up to 1 | [Circuits](../modules/circuits.md#coupled-inductors-and-transformers) · `MutualInductance`, `IdealTransformer` |
| Time responses with initial values | Exact step and source responses, charge and flux conservation, impulses | [Circuits](../modules/circuits.md#time-responses-and-initial-values) · `Circuit.SolveTransient` |
| State space from a circuit | Built from the circuit equations, hidden modes stay | [Circuits](../modules/circuits.md#state-space) · `Circuit.ToStateSpace` |
| Thevenin and Norton equivalents | Equivalent sources at DC and in the s-domain | [Circuits](../modules/circuits.md#thevenin-norton-and-two-ports) · `Circuit.Thevenin`, `Circuit.Norton` |
| Two-ports | Z, Y, H and ABCD parameters, conversion, cascade, series, parallel, reciprocity, symmetry | [Circuits](../modules/circuits.md#thevenin-norton-and-two-ports) · `Circuit.TwoPort`, `TwoPort` |
| Gate networks with delays | Exact event simulation, inertial and transport delay, feedback, periods, timing diagrams; nets as objects, delays as durations | [Circuits](../modules/circuits.md#gate-networks-with-time) · `GateNetwork.Nets`, `GateNetwork.Simulate` |
| Logic hazards | Static and dynamic hazards with the input change and the consensus term | [Circuits](../modules/circuits.md#gate-networks-with-time) · `FindHazards`, `RemoveStaticHazards` |
| Static timing analysis and false paths | Longest and shortest paths, slack, critical path; the delay that an input vector can really cause | [Circuits](../modules/circuits.md#timing-analysis) · `AnalyzeTiming`, `TrueDelay` |
| Verilog and VHDL export | Synthesizable and timed models of expressions, gate networks and registers; self-checking test benches from the exact simulation | [Circuits](../modules/circuits.md#verilog-and-vhdl) · `ToVerilog`, `ToVhdl`, `ToTestBench` |
| SPICE and Verilog-A export | Netlist of linear circuits with controlled sources, coupling and transformers; $H(s)$ as `laplace_nd` | [Circuits](../modules/circuits.md#spice-and-verilog-a) · `Circuit.ToSpice`, `TransferFunction.ToVerilogA` |
| Register timing | Setup, hold, clock to output, skew, smallest period, highest frequency | [Circuits](../modules/circuits.md#timing-analysis) · `AnalyzeClock`, `Register` |
| Threshold times and Elmore delay | $RC \ln 2$ and rise time exactly; Elmore estimate of RC trees (nodes, resistances and capacitances as objects and quantities) and the computed crossing time | [Circuits](../modules/circuits.md#where-delay-comes-from) · `TimeToReach`, `RiseTime`, `RcTree` |
| Transmission lines | Ideal lines: reflections, bounce table, staircases, terminations, complex loads, standing wave ratio, input impedance | [Circuits](../modules/circuits.md#transmission-lines) · `TransmissionLine`, `LineEnd` |
| Three-phase systems | Star and delta sources and loads, neutral, star point shift, power, two wattmeters, compensation capacitors | [Circuits](../modules/circuits.md#three-phase-systems) · `ThreePhaseSource`, `ThreePhaseLoad` |
| Symmetrical components | Zero, positive and negative sequence and back, degree of unbalance | [Circuits](../modules/circuits.md#three-phase-systems) · `SymmetricalComponents` |
| Bus faults | Three-phase, line to line, line to ground, double line to ground from sequence impedances | [Circuits](../modules/circuits.md#faults) · `SequenceNetwork`, `FaultKind` |
| Clarke and Park transforms | Amplitude or power invariant, exact inverse | [Circuits](../modules/circuits.md#clarke-and-park) · `Clarke`, `ClarkeScaling` |
| Scattering parameters | From circuits and Z, Y, ABCD and back, cascade, reflection figures, reciprocal, lossless, passive, stability and gain | [Circuits](../modules/circuits.md#scattering-parameters) · `ScatteringParameters` |
| Impedance matching and Smith chart | L-sections, quarter-wave transformer, single stub; chart with paths | [Circuits](../modules/circuits.md#matching-and-the-smith-chart) · `Matching`, `SmithChart` |
| Synthesis of state machines | Gates and D, T or JK registers with HDL export | [Synthesis](../modules/circuits.md#synthesis-of-state-machines) · `Synthesize` |
| Stuck-at fault testing | Test patterns by SAT, redundant faults, test sets with coverage | [Stuck-at faults](../modules/circuits.md#stuck-at-faults) · `GateNetwork.TestSet` |
| Transistor operating point | MOSFET square law and bipolar model, checked region, small-signal gain | [Circuits](../modules/circuits.md#transistors-and-their-operating-point) · `Circuit.OperatingPoint` |

## Colour

| Feature / algorithm | What it does | Where |
|---|---|---|
| Colour space conversion | sRGB, linear RGB, HSL, HSV, HWB, CMYK, YCbCr, XYZ, Lab, LCh, Oklab, OkLCh; exact matrices, Bradford adaptation, daylight locus | [Colour](../modules/color.md#colour-spaces) |
| Colour notations | Parse and write CSS-like colour text with exact numbers and error positions, named colours | [Colour](../modules/color.md#notations) · `CssColor` |
| Pixel values | Quantisation with exact error, full and limited range, packed channel orders, RGB565, 10-bit, premultiplied alpha | [Colour](../modules/color.md#pixel-values) · `Quantization`, `PixelPacking` |
| Mixing and gradients | Interpolation in sRGB, linear light, Lab, LCh, Oklab, OkLCh, HSL, HWB, XYZ with hue paths | [Colour](../modules/color.md#mixing-compositing-and-measures) · `ColorMix`, `Gradient<T>` |
| Colour measures | Porter-Duff compositing, contrast ratio, CIE76, CIE94, CIEDE2000, gamut reduction | [Colour](../modules/color.md#mixing-compositing-and-measures) · `Contrast`, `ColorDifference` |
| Image buffers | Allocation-free span conversion of pixels: linear light, channel order, premultiplied alpha, Oklab | [Colour](../modules/color.md#whole-images) · `ColorBlocks` |
| ICC profiles | Read and write versions 2 and 4 with checks for damaged input; matrix, gray and printer (table) profiles with CMYK, soft proof, gamut and total ink check, four intents, black point compensation, exact and pixel paths | [Colour](../modules/color.md#icc-profiles) · `IccProfile`, `IccDevice` |

## Finance

| Feature / algorithm | What it does | Where |
|---|---|---|
| Financing | Price, down payment, commission, residual value, payment, term or rate solved from the other six; payments in arrears or in advance, interest only | [Finance](../modules/finance.md#state-an-offer) · `Financing`, `FinancingPlan` |
| Two unknowns | Relation between two quantities as equation, formula and function | [Finance](../modules/finance.md#two-unknowns) · `FinancingRelation` |
| Repayment schedule | Exact or explicitly rounded rows, sums that match, totals and comparison of offers | [Finance](../modules/finance.md#schedule-and-totals) · `RepaymentSchedule`, `FinancingComparison` |
| Money and rates | Money with a currency; nominal, effective and per-period rates that are never converted silently | [Finance](../modules/finance.md#exact-values) · `Money`, `InterestRate` |
| Formatting of money | Digit groups and separators of a culture, places of the currency | [Formatting](../modules/finance.md#formatting-amounts) · `Money.ToString` |

## Astronomy

| Feature / algorithm | What it does | Where |
|---|---|---|
| Nominal constants | $GM$, radii, luminosity and temperature of the Sun, Earth and Jupiter, exact by definition | [Astronomy](../modules/astronomy.md#nominal-constants) · `NominalConstants` |
| Orbits | Conic of the two-body problem: energy, angular momentum, vis-viva, period, apsides, asymptotes, exact with letters | [Astronomy](../modules/astronomy.md#orbits-in-their-plane) · `Orbit` |
| Position after a time | Kepler's equation to requested digits, Barker's equation in closed form | [Astronomy](../modules/astronomy.md#keplers-and-barkers-equations) · `EllipticOrbit`, `ParabolicOrbit`, `HyperbolicOrbit` |
| Fast floating point positions | Position after a time for every conic and the zero-velocity function, generic over `float` and `double`, no allocation | [Astronomy](../modules/astronomy.md#fast-positions-for-pictures) · `CompiledOrbit<T>`, `CompiledThreeBody<T>` |
| Orbit equations | Vis-viva, third law, energy, apsides, angular momentum, escape speed solved for any quantity | [Astronomy](../modules/astronomy.md#equations-in-every-direction) · `OrbitFormulas` |
| State vectors and elements | Inclination, node, argument of periapsis from position and velocity and back, exact; circular, equatorial and radial cases as types of their own | [Astronomy](../modules/astronomy.md#orbits-in-space) · `OrbitState`, `OrbitalElements` |
| Transfers | Hohmann, bi-elliptic, comparison of both, plane change, combined burn, rocket equation | [Astronomy](../modules/astronomy.md#transfers-and-the-rocket-equation) · `OrbitTransfer`, `OrbitFormulas.Rocket` |
| Restricted three-body problem | L1 to L5, zero-velocity function, Jacobi constant, linear stability of L4 and L5 | [Astronomy](../modules/astronomy.md#restricted-three-body-problem) · `RestrictedThreeBody`, `ThreeBodySystem` |

## Earth

| Feature / algorithm | What it does | Where |
| --- | --- | --- |
| Ellipsoids and coordinates | Exact derived values, radii of curvature, meridian arc, geodetic and earth-centred coordinates in both directions | [Earth](../modules/earth.md#ellipsoids-and-points) · `Ellipsoid`, `GeodeticPoint` |
| Geodesics | Inverse and direct problem to 100 digits, nearly antipodal points included, status by value | [Earth](../modules/earth.md#geodesics) · `GeodesicPath` |
| Great circles and rhumb lines | Exact bearings, midpoints and waypoints on the sphere; lines of constant bearing; whole routes in decimals | [Earth](../modules/earth.md#great-circles-and-rhumb-lines) · `GreatCircle`, `RhumbPath` |
| Map projections | Forward and inverse, scales, areal factor, angular deformation and Tissot axes from the derivative | [Earth](../modules/earth.md#map-projections) · `MapProjection`, `MapDistortion` |
| Universal Transverse Mercator | Zones with the Norwegian and Svalbard exceptions, latitude bands, easting and northing | [Earth](../modules/earth.md#map-projections) · `UtmZone` |
| Hydrostatic atmosphere layers | Pressure, temperature, density and height in every direction, exact | [Earth](../modules/earth.md#atmosphere) · `AtmosphereLayer` |
| Dry air and geostrophic balance | Adiabatic lapse rate, potential temperature, dew point, Coriolis parameter, geostrophic wind | [Earth](../modules/earth.md#atmosphere) · `Atmosphere`, `MagnusCoefficients` |
| Water waves | $\omega^2 = gk\tanh kh$, phase and group speed, limits with their error | [Earth](../modules/earth.md#water-waves) · `WaterWave` |
| Energy balance of a planet | All equilibrium temperatures, their stability and the hysteresis against the solar constant | [Earth](../modules/earth.md#energy-balance) · `EnergyBalance` |
| Reference systems | Datums, geographic, geocentric and projected systems; one conversion between any two, missing datum path as its own answer | [Earth](../modules/earth.md#reference-systems) · `Datum`, `ProjectedSystem`, `Position` |
| Datum shifts | Helmert transformations with true inverse, epochs, stated accuracy and area of use; fit from common points with residuals | [Earth](../modules/earth.md#datum-shifts) · `HelmertShift`, `HelmertShift.DhdnToEtrs89`, `HelmertFit` |
| Ready-made systems | UTM, Gauss-Krueger, Web Mercator with true scales, Universal Polar Stereographic on the ellipsoid, EPSG numbers | [Earth](../modules/earth.md#ready-made-systems) · `ProjectedSystem`, `GridScale` |
| NTv2 grid shifts | Reads grid files in both byte orders with checks, finest sub-grid, bilinear interpolation, iterative inverse | [Earth](../modules/earth.md#grid-files-ntv2) · `Ntv2Grid` |
| Coordinate notations | Degrees, minutes, seconds with carry, MGRS squares including polar areas, geohash cells | [Earth](../modules/earth.md#notations) · `SexagesimalAngle`, `MgrsSquare`, `GeohashCell` |
| Local frames | East-north-up and north-east-down coordinates, azimuth, elevation and slant range | [Earth](../modules/earth.md#local-frames) · `LocalFrame` |
| Layered earth | Direct, reflected and head wave, ray parameter, crossover distance, two layers back from picks | [Earth](../modules/earth.md#layered-earth) · `LayeredEarth`, `SeismicLayer`, `TwoLayerFit` |
| Earthquakes | Distance from S minus P, epicentre and origin time, elastic speeds and moduli, seismic moment and moment magnitude | [Earth](../modules/earth.md#earthquakes) · `Epicentre`, `ElasticMedium`, `SeismicSource` |

## Biology

| Feature / algorithm | What it does | Where |
| --- | --- | --- |
| Sequences | DNA, RNA and protein, complements, transcription, translation, reading frames | [Biology](../modules/biology.md#sequences-and-alignment) · `Dna`, `Rna`, `Protein`, `GeneticCode` |
| Alignment | Global, local, semi-global, affine gaps, number of optimal alignments, edit distance | [Biology](../modules/biology.md#sequences-and-alignment) · `Alignment`, `Scoring` |
| Heredity | Crosses, linkage, Hardy-Weinberg, exact test, kinship and inbreeding | [Biology](../modules/biology.md#heredity) · `Cross`, `HardyWeinberg`, `Pedigree` |
| Sex linkage and pedigrees | X-linked crosses, pedigree probabilities, chi-square, Punnett square | [Biology](../modules/biology.md#sex-linkage-pedigrees-and-counts) · `XLinkedCross`, `PedigreeAnalysis`, `Cross.ChiSquare` |
| Small populations | Fixation probability and expected time with selection, heterozygosity | [Biology](../modules/biology.md#small-populations) · `Moran`, `WrightFisher` |
| Epidemic models | Compartments and flows, $R_0$ by the next-generation matrix, herd immunity threshold, SIR, SEIR, SIS, final size with Lambert's $W$, peak | [Biology](../modules/biology.md#epidemics-and-populations) · `CompartmentModel`, `Epidemic` |
| Population growth | Logistic growth in every direction, Lotka-Volterra with its invariant | [Biology](../modules/biology.md#epidemics-and-populations) · `LogisticGrowth`, `PredatorPrey` |
| Enzyme kinetics | Mechanisms as graphs, King-Altman steady state, Michaelis-Menten with inhibition solved for every quantity, time course with Lambert's $W$ | [Biology](../modules/biology.md#enzyme-kinetics) · `EnzymeMechanism`, `MichaelisMentenLaw` |
| Trees of descent | UPGMA, neighbour joining, additive and ultrametric tests, Fitch and Sankoff parsimony, Newick notation | [Biology](../modules/biology.md#trees-of-descent) · `DistanceMatrix`, `DescentTree` |
| Substitution models | Jukes-Cantor and Kimura: exact transition matrices, distances from shares of differences | [Biology](../modules/biology.md#trees-of-descent) · `SubstitutionModel` |
| Membrane potentials | Nernst and Goldman-Hodgkin-Katz voltage from concentrations | [Biology](../modules/biology.md#membranes-and-nerve-cells) · `MembranePotential`, `Ion` |
| Nerve cells | Integrate-and-fire in closed form, FitzHugh-Nagumo with Hopf points, Hodgkin-Huxley, passive cable | [Biology](../modules/biology.md#membranes-and-nerve-cells) · `LeakyNeuron`, `FitzHughNagumo`, `HodgkinHuxley`, `NerveCable` |

## Languages

| Feature / algorithm | What it does | Where |
| --- | --- | --- |
| Finite automata | NFA and DFA over any letters, runs, subset construction, Hopcroft, boolean and regular operations, shortest counterexamples | [Languages](../modules/languages.md#automata) · `FiniteAutomaton`, `AutomatonBuilder` |
| Regular expressions | Operators, Glushkov automaton, state elimination, simplification, equivalence, parsing and LaTeX | [Languages](../modules/languages.md#regular-expressions) · `RegularExpression`, `Regular` |
| Counting words | Exact counts, recurrence, generating function, closed form, growth rate, enumeration, uniform random words | [Languages](../modules/languages.md#counting-words) · `CountWords`, `GeneratingFunction`, `ClosedForm` |
| State diagrams | SVG and DOT with start arrows, double circles and merged labels | [Languages](../modules/languages.md#state-diagrams) · `ToSvg`, `ToDot` |
| Context-free grammars | Typed rules, shapes, cleaning, Chomsky normal form, empty, finite, shortest word, to and from automata | [Languages](../modules/languages.md#grammars) · `Grammar<T>`, `ChomskyNormalForm` |
| Parsing | Cocke-Younger-Kasami style table, parse trees as text and SVG, exact tree and word counts, ambiguity witness or LL(1) proof | [Languages](../modules/languages.md#grammars) · `Parse`, `CheckAmbiguity`, `CountWords` |
| Pushdown automata | From grammars or by hand, breadth-first runs with stack trace | [Languages](../modules/languages.md#pushdown-automata) · `PushdownAutomaton` |
| Turing machines | Typed rules, step limit, loop proof, trace | [Languages](../modules/languages.md#turing-machines) · `TuringMachine<T>` |

## Dynamical systems

| Feature / algorithm | What it does | Where |
|---|---|---|
| Numerical trajectories | Trajectories, Poincaré sections with direction, largest Lyapunov exponent with error indication, data of bifurcation diagrams (numerical) | [Dynamical systems](../modules/dynamics.md#numerical-trajectories) · `CompiledFlow`, `PoincareSection`, `BifurcationDiagram` |
| Work limit and cancellation | A deterministic limit on the work of a solve and cancellation; a reached limit is reported as such, never as "no solution" | [Solving](solving.md#options-for-production-code) · `SolverOptions.WorkLimit`, `Problem.Solve(CancellationToken)` |
| Fixed points | Points, families with integer parameters and lines of fixed points of autonomous systems, with completeness | [Dynamical systems](../modules/dynamics.md#fixed-points-and-their-type) · `DynamicalSystem` |
| Type of a fixed point | Node, focus, saddle, centre, degenerate; stability from proved signs, Routh-Hurwitz for more states | [Dynamical systems](../modules/dynamics.md#fixed-points-and-their-type) · `FixedPoint` |
| First integrals | Exact check, stability by a strict extremum, Hamiltonian of a plane system, divergence and nullclines | [Dynamical systems](../modules/dynamics.md#first-integrals-and-hamiltonian-systems) · `FirstIntegralCheck`, `HamiltonianCheck` |
| Type by parameter regions | Conditions on the parameters for each type of a fixed point | [Dynamical systems](../modules/dynamics.md#type-by-the-values-of-the-parameters) · `TypeRegion` |
| Bifurcations | Fold, transcritical, pitchfork and Hopf with transversality and first Lyapunov coefficient | [Dynamical systems](../modules/dynamics.md#bifurcations) · `BifurcationSet` |
| Periodic orbits of maps | Fixed points and orbits of minimal period, multiplier and stability; complete for rational maps and maps with `abs` | [Dynamical systems](../modules/dynamics.md#iterated-maps) · `IteratedMap` |
| Period doubling | Exact parameter values with transversality and sub- or supercritical type | [Dynamical systems](../modules/dynamics.md#iterated-maps) · `PeriodDoublingSet` |
| Orbits of maps | Exact orbits, compiled orbits, cobweb data | [Dynamical systems](../modules/dynamics.md#orbits) · `MapOrbit<T>` |

## Antennas

| Feature / algorithm | What it does | Where |
|---|---|---|
| Antenna elements | Short dipole, dipole of any length, small loop, monopole over ground: pattern as expression, directivity, beam width, radiation resistance with `digits` | [Antennas](../modules/antennas.md#elements) |
| Antenna arrays | Array factor as expression and polynomial, exact zeros, steering, grating lobes, directivity, binomial and Dolph-Chebyshev weights, planar product | [Antennas](../modules/antennas.md#arrays) |
| Radio link | Friis transmission with units, effective area, polarisation factor, decibels for display | [Antennas](../modules/antennas.md#radio-link-and-matching) · `RadioLink` |
| Thin-wire method of moments | Numerical input impedance, currents, gain and energy balance of parallel wires, Yagi | [Antennas](../modules/antennas.md#numerical-wire-model) · `NumericalWireModel` |
| Quantities with units | Lengths with wavelength or frequency, typed angles, impedances and radio link values | [Antennas](../modules/antennas.md) |

## Optics

| Feature / algorithm | What it does | Where |
|---|---|---|
| Quantities in optics | Lengths and angles as quantities with exact nanometres and degrees; results carry their unit | [Optics](../modules/optics.md#units) · `Si<TKind>`, `SiResult<TKind>` |
| Ray transfer matrices | Free space, lenses, surfaces, mirrors, thick lenses with letters; cardinal points and imaging | [Optics](../modules/optics.md#rays-and-lenses) · `RayMatrix`, `Lens` |
| Resonators and Gaussian beams | Stability, mode, complex beam parameter through any ray matrix | [Optics](../modules/optics.md#resonators-and-gaussian-beams) · `Resonator`, `GaussianBeam` |
| Fresnel coefficients | Amplitudes, reflectance, transmittance, total reflection, absorbing media at normal incidence | [Optics](../modules/optics.md#interfaces-and-thin-films) · `FresnelCoefficients`, `Refraction` |
| Thin film stacks | Characteristic matrices, exact quarter wave mirrors, values with `digits` | [Optics](../modules/optics.md#interfaces-and-thin-films) · `ThinFilm` |
| Dispersion and prisms | Cauchy and Sellmeier with your coefficients, Abbe number, deviation and index of a prism | [Optics](../modules/optics.md#dispersion-and-prisms) · `Dispersion`, `Prism` |
| Diffraction and gratings | Slits, Airy pattern, Bessel zeros, Fresnel integrals and the straight edge, grating orders and resolving power | [Optics](../modules/optics.md#diffraction-and-gratings) · `Diffraction`, `FresnelIntegral`, `Grating` |
| Interference | Two beams, visibility, Fabry-Perot transmission, finesse and peak spacing | [Optics](../modules/optics.md#interference-and-polarisation) · `Interference`, `FabryPerot` |
| Polarisation | Jones and Stokes vectors, Jones and Mueller matrices, conversion, degree of polarisation | [Optics](../modules/optics.md#interference-and-polarisation) · `JonesMatrix`, `MuellerMatrix` |

## Chemistry

| Feature / algorithm | What it does | Where |
|---|---|---|
| Elements and formulas | 118 elements with configurations and NIST atomic weights, formulas with charges and hydrates, molar mass | [Chemistry](../modules/chemistry.md#elements-and-formulas) · `Element`, `ChemicalFormula` |
| Reactions | Balancing by the exact null space, oxidation numbers, half-equations in acid and base | [Chemistry](../modules/chemistry.md#reactions) · `Reaction`, `Oxidation`, `HalfReaction` |
| Stoichiometry | Limiting reactant, yield, empirical and molecular formulas, dilution | [Chemistry](../modules/chemistry.md#amounts-and-masses) · `Stoichiometry` |
| Equilibria, acids and solubility | Mass action with exact roots, pH from the charge balance, titration curves, solubility product | [Chemistry](../modules/chemistry.md#equilibria-acids-and-solubility) · `MassAction`, `AqueousSolution`, `Titration`, `Solubility` |
| Rates, energy and cells | Rate laws, mechanisms, Arrhenius, Hess, Gibbs, ideal gas, Nernst and Faraday | [Chemistry](../modules/chemistry.md#rates-energy-and-cells) · `RateLaw`, `Mechanism`, `Thermochemistry`, `Electrochemistry` |
| Species of a mechanism as objects | `var (a, b, c) = mech;`, `mech.Solve(t, (a, 1))`, `mech.Rates()[a]` | [Chemistry](../modules/chemistry.md#rates-energy-and-cells) · `ChemicalSpecies`, `SpeciesValues` |
| Hueckel method | Levels, occupation, bond orders, charges, delocalisation, 4n+2 | [Chemistry](../modules/chemistry.md#hueckel-molecular-orbitals) · `PiSystem`, `PiAtom` |
| Isotope patterns | Exact distribution of a molecule from a sample | [Chemistry](../modules/chemistry.md#isotope-patterns) · `IsotopePattern`, `IsotopeSample` |
| Point groups | Exact symmetry operations, closure, classes, group of a point set | [Chemistry](../modules/chemistry.md#point-groups) · `SymmetryOperation`, `PointGroup` |
| Crystals and diffraction | Plane spacing, angles, zone axis, structure factors, Bragg, powder pattern | [Chemistry](../modules/chemistry.md#crystals) · `CrystalLattice`, `Crystal` |

## Signal processing

| Feature / algorithm | What it does | Where |
|---|---|---|
| Convolution and correlation | Exact convolution as polynomial product in $z^{-1}$, cross- and autocorrelation, `double` versions with TensorPrimitives | [Sequences](../modules/signal-processing.md#sequences) · `Sequence`, `Signal.Convolve` |
| Fixed-point FIR and biquad cascades | Exact model with stated formats, rounding and overflow, coefficient error, proven overflow bound; Verilog, VHDL and bit-exact test bench | [Fixed-point filters](../modules/signal-processing.md#fixed-point-filters) · `ToFixedPoint`, `FixedPointFilter` |
| Moving average, difference, running sum | Length-preserving causal filters on exact sequences | [Sequences](../modules/signal-processing.md#sequences) · `Sequence.MovingAverage / Difference / Cumulate` |
| Digital filters | Difference equation over $\mathbb{Q}$, exact application, poles, zeros, series and parallel connection | [Digital filters](../modules/signal-processing.md#digital-filters) · `DigitalFilter` |
| Impulse and step response | Exact samples and closed form by the inverse z-transform | [Digital filters](../modules/signal-processing.md#digital-filters) · `DigitalFilter.ImpulseResponse / StepResponse` |
| Jury stability test | Exact conditions and table, stable, marginal or unstable | [The Jury criterion](../modules/signal-processing.md#the-jury-criterion) · `Jury.Analyze` |
| Digital frequency response | Squared magnitude as an exact rational function of $\cos\omega$, numeric magnitude and phase | [Frequency response](../modules/signal-processing.md#frequency-response) · `DigitalFilter.MagnitudeSquared / FrequencyResponse` |
| Window functions | Rectangular, Bartlett, Hann, Hamming, Blackman | [Windows and FIR design](../modules/signal-processing.md#windows-and-fir-design) · `WindowFunctions` |
| FIR design | Windowed-sinc low-pass, high-pass and band-pass with symmetric coefficients | [Windows and FIR design](../modules/signal-processing.md#windows-and-fir-design) · `FirDesign` |
| Butterworth low-pass | Bilinear transform with rational pre-warped cutoff, exact squared magnitude | [Butterworth filters](../modules/signal-processing.md#butterworth-filters) · `Butterworth` |
| Discrete Fourier transform | Exact for up to 128 points with cyclotomic numbers, direct numeric sum | [Fourier transforms](../modules/signal-processing.md#fourier-transforms) · `Dft` |
| FFT and Hilbert transform | Radix-2 FFT, analytic signal, envelope | [Fourier transforms](../modules/signal-processing.md#fourier-transforms) · `Fft`, `Hilbert` |
| Exact Chebyshev II and elliptic coefficients | Gain and sections in radicals for pre-warped edges, low-, high-, band-pass and band-stop; elliptic for orders 1, 2 and 4 | [Exact coefficients](../modules/signal-processing.md#exact-band-pass-band-stop-and-chebyshev-i-coefficients) · `ChebyshevII.Sections`, `EllipticFilter.Sections`, `BandSections` |
| Chebyshev filters (type I and II) | Low-pass and high-pass via the bilinear transform | [Chebyshev filters](../modules/signal-processing.md#chebyshev-filters) · `ChebyshevI`, `ChebyshevII` |
| Multirate processing | Down- and upsampling, decimation, interpolation, rational resampling | [Multirate processing](../modules/signal-processing.md#multirate-processing) · `Multirate` |
| Sample rate conversion | Polyphase Kaiser FIR from attenuation and transition band, exact conversion of rational sequences, arbitrary ratios, streaming | [Signal processing](../modules/signal-processing.md#sample-rate-conversion) · `ResampleFilter.Design` |
| Biquad cascade | Second-order sections on spans with click-free coefficient changes | [Signal processing](../modules/signal-processing.md#biquad-cascades) · `BiquadCascade<T>.SetCoefficients` |
| Test signals | Sine, sweeps, seeded white and pink noise, saw and square as plain samples; exact sequences where rational | [Signal processing](../modules/signal-processing.md#test-signals) · `SignalGenerator.Sine` |
| Block convolution | Partitioned FFT convolution of a stream with a long response | [Signal processing](../modules/signal-processing.md#block-convolution) · `FftConvolver<T>` |
| Spectra of a function | Periodogram, Welch and spectrogram of a function or expression on an interval | [Signal processing](../modules/signal-processing.md#spectra-of-a-function) · `SpectralEstimation.Welch` |
| Short-time Fourier transform | Overlapping windowed frames with inverse and spectrogram, exact or floating point | [Short-time Fourier transform](../modules/signal-processing.md#short-time-fourier-transform) · `ShortTimeFourier.Transform` |
| Periodogram and Welch | Power spectrum estimates with windows | [Spectral estimation](../modules/signal-processing.md#spectral-estimation) · `SpectralEstimation` |
| Discrete wavelet transform | Haar and Daubechies-4, inverse and multi-level | [Wavelets](../modules/signal-processing.md#wavelets) · `Wavelets` |
| LMS and normalized LMS | Adaptive FIR filters | [Adaptive filters](../modules/signal-processing.md#adaptive-filters) · `AdaptiveFilter` |
| Elliptic (Cauer) filters | Sharpest transition for a given order, low-, high-, band-pass and band-stop | [Elliptic filters](../modules/signal-processing.md#elliptic-filters) · `EllipticFilter` |
| Elliptic filters by order | Order 1 to 12, ripple, attenuation and passband edge; the stopband edge follows | [Elliptic filters](../modules/signal-processing.md#elliptic-filters) · `EllipticFilter.LowPassOfOrder` |
| Recursive least squares and lattice filters | Exact weighted least squares per sample, gradient lattice | [Adaptive filters](../modules/signal-processing.md#adaptive-filters) · `AdaptiveFilter.Rls`, `LeastSquaresLattice`, `GradientLattice` |
| Block (frequency-domain) LMS | Overlap-save form, exact or to a number of digits | [Adaptive filters](../modules/signal-processing.md#adaptive-filters) · `AdaptiveFilter.BlockLms` |
| Decibel levels | power and field ratios, dBu, dBV, dBm, dB SPL, dBFS, $-\infty$ for 0 | [link](../modules/signal-processing.md#levels-in-decibels) · `Levels.Dbu` |
| Sums and means of levels | uncorrelated and coherent sources, $L_{eq}$, distance law | [link](../modules/signal-processing.md#levels-in-decibels) · `Levels.SumUncorrelated` |
| RMS and crest factor | exact for sequences and periodic expressions | [link](../modules/signal-processing.md#rms-peak-and-crest-factor) · `Sequence.Rms` |
| Sliding measures | peak, RMS, crest factor and correlation of two signals over the last samples of a stream | [link](../modules/signal-processing.md#rms-peak-and-crest-factor) · `SlidingMeter`, `SlidingCorrelation` |
| Band RMS | RMS of a frequency band from a one-sided or two-sided spectrum | [link](../modules/signal-processing.md#rms-peak-and-crest-factor) · `PowerSpectrum.BandRms` |
| Frequency weighting | A, B, C, D, Z: exact gain, $H(s)$, digital filter, dB(A) of a spectrum | [link](../modules/signal-processing.md#frequency-and-time-weighting) · `Weighting.Gain` |
| Time weighting | Fast 125 ms and Slow 1 s | [link](../modules/signal-processing.md#frequency-and-time-weighting) · `ExponentialAveraging.Filter` |
| Octave bands | base-10 octave and third-octave bands, band levels and total | [link](../modules/signal-processing.md#octave-and-third-octave-bands) · `OctaveBand.Containing` |
| Loudness (LUFS) | K-weighting, gating, momentary, short-term, integrated, range | [link](../modules/signal-processing.md#loudness) · `LoudnessMeter.Measure` |
| True peak | 4-fold oversampled peak in dBTP | [link](../modules/signal-processing.md#loudness) · `LoudnessMeter.TruePeak` |
| Intervals and pitch scales | cents, octaves, MIDI notes, mel, Bark | [link](../modules/signal-processing.md#intervals-notes-and-perceptual-scales) · `PitchScales.Cents` |
| Parametric equaliser | peaking, shelves, pass, notch, all-pass; exact analog function, digital biquads | [link](../modules/signal-processing.md#parametric-equaliser) · `EqualizerBand.Peaking` |
| Crossovers | Linkwitz-Riley 2, 4, 8 and odd Butterworth, analog and digital, proof of the all-pass sum | [link](../modules/signal-processing.md#crossovers) · `CrossoverNetwork.LinkwitzRiley` |
| Dynamics | compressor, limiter, expander, gate with knee; attack and release coefficients | [link](../modules/signal-processing.md#dynamics-curves) · `DynamicsCurve.Compressor` |
| Distortion and noise | THD, THD+N, SNR, SINAD, ENOB, intermodulation | [link](../modules/signal-processing.md#distortion-and-noise) · `Distortion.FromAmplitudes` |
| Quantisation and dither | uniform quantiser, noise power, sine SNR, dither, noise shaping | [link](../modules/signal-processing.md#quantisation-and-dither) · `Quantizer.OfBits` |
| Room acoustics | reverberation time, critical distance, sound pressure, delay | [link](../modules/signal-processing.md#room-acoustics) · `RoomAcoustics.Sabine` |
| Room modes | modes of a rectangular room, degeneracy, mode count | [link](../modules/signal-processing.md#room-acoustics) · `RectangularRoom.Modes` |
| Comb filter and alignment | notches and peaks of a delayed copy, speaker delays | [link](../modules/signal-processing.md#comb-filter-and-alignment) · `CombFilter.NotchFrequencies` |

## Streaming

| Feature / algorithm | What it does | Where |
|---|---|---|
| Sample format conversion | 8, 16, 24 and 32-bit integers, float and double on caller-owned spans; ties upwards, saturation, no allocation | [Streaming](../modules/streaming.md#sample-formats) · `SampleConvert.Encode` |
| Dither | Seeded rectangular or triangular noise before rounding to integer formats | [Streaming](../modules/streaming.md#dither) · `SampleConvert.ToInt16` |
| Block pipelines | Stored samples through a processor: streams, pipes, channels and async sequences of pooled blocks | [Streaming](../modules/streaming.md#pipelines) · `BlockPipeline<T>.RunAsync` |
| Block processor | Stateful processing of a stream block by block, with a tail | [Streaming](../modules/streaming.md#block-processors) · `IBlockProcessor<T>` |

## Realtime

| Feature / algorithm | What it does | Where |
|---|---|---|
| Real-time driver | One processor per channel on planar blocks, from any thread, without allocation; silence on failure | [Realtime](../modules/realtime.md#driver) · `RealtimeDriver<T>.Process` |
| Deadline statistics | Blocks, missed deadlines, median, 99th percentile and maximum, readable from another thread | [Realtime](../modules/realtime.md#statistics) · `TimingStatistics` |
| Warm-up | Runs the processors by count and time, then resets | [Realtime](../modules/realtime.md#warm-up) · `RealtimeDriver<T>.WarmUp` |
| Dedicated thread | Loop over a device interface with wake-up lateness, optional GC latency mode | [Realtime](../modules/realtime.md#runner) · `RealtimeRunner<T>.Start` |
| Simulated device | Signal and time in memory for tests | [Realtime](../modules/realtime.md#simulated-device) · `SimulatedRealtimeDevice<T>`, `SimulatedClock` |
| Quantities with units | Sample rate given in Hz or kHz | [Realtime](../modules/realtime.md) |

## Audio

| Feature / algorithm | What it does | Where |
|---|---|---|
| Audio buffers | Planar samples, exact sample rate and duration, slicing without copying | [Audio](../modules/audio.md#buffers) · `AudioBuffer<T>.Slice` |
| Spectra of a buffer | Periodogram, Welch and spectrogram in hertz, one channel or the mix | [Audio](../modules/audio.md#spectra) · `AudioBuffer<T>.Welch` |
| Signal generators | Sine, sweeps, seeded white and pink noise, band-limited saw and square | [Audio](../modules/audio.md#generators) · `ToneGenerator.Sine` |
| Audio editing | Cut, insert, mix, channel mapping, fades and crossfade, peak and loudness normalising, silence detection | [Audio](../modules/audio.md#editing) · `AudioBuffer<T>.Crossfade` |
| WAV and AIFF | PCM, float, extensible and RF64 files, streaming and asynchronous, hostile input rejected | [Audio](../modules/audio.md#files) · `WavReader.Open` |
| Exact PCM samples | Integer samples as rationals without rounding | [Audio](../modules/audio.md#exact-integer-samples) · `PcmAudio.ToSequence` |
| Delay and echo | Fractional delay with feedback, ping-pong, exact impulse response and transfer function | [Audio](../modules/audio.md#chains-delay-and-echo) · `DelayEffect<T>.TransferFunction` |
| Effect chains | Series, parallel, dry/wet with latency compensation and tail | [Audio](../modules/audio.md#chains-delay-and-echo) · `AudioEffect<T>.Then` |
| Modulation effects | Chorus, flanger, vibrato, phaser, tremolo, ring modulator, auto-pan | [Audio](../modules/audio.md#modulation) · `ModulatedDelays.Chorus` |
| Stereo | Constant power panner and mid/side width | [Audio](../modules/audio.md#stereo) · `Panner<T>.Gains` |
| Drive | Hard, soft and polynomial shapers with oversampling and exact harmonics | [Audio](../modules/audio.md#drive) · `Drive<T>.Harmonics` |
| Reverb | Stereo room reverberation with damping, delay network with chosen decay time, partitioned FFT convolution | [Audio](../modules/audio.md#reverb) · `RoomReverb<T>`, `FdnReverb<T>.LineGain` |
| Streaming dynamics | Compressor, gate and look-ahead limiter on blocks | [Audio](../modules/audio.md#dynamics) · `LookAheadLimiter<T>` |
| Live loudness | momentary, short-term, integrated LUFS, range and true peak of a running signal | [Audio](../modules/audio.md#live-meters) · `LiveLoudness` |
| Level and stereo meters | peaks with hold, RMS, crest, clips; correlation, balance, mid and side | [Audio](../modules/audio.md#live-meters) · `LevelMeter`, `StereoMeter` |
| Gain reduction | current and largest reduction of compressor and limiter while running | [Audio](../modules/audio.md#live-meters) · `IGainReduction` |
| Bitcrusher | Rate and word length reduction with dither and noise shaping | [Audio](../modules/audio.md#bitcrusher) · `Bitcrusher<T>` |
| Quantities with units | Sample rates, frequencies and times with their unit | [Audio](../modules/audio.md) |

## Topology

| Feature / algorithm | What it does | Where |
|---|---|---|
| Finite topological spaces (open sets, subbasis generation) | Bitmask topology on up to 62 points with axiom check | [Finite topological spaces](../modules/topology.md#finite-topological-spaces) · `FiniteTopology<T>` |
| Interior, closure and boundary | Topological operators on subsets | [Finite topological spaces](../modules/topology.md#finite-topological-spaces) · `FiniteTopology<T>` |
| Separation axioms T0, T1, T2 (Hausdorff), connectedness | Exact property tests of a finite space | [Finite topological spaces](../modules/topology.md#finite-topological-spaces) · `FiniteTopology<T>` |
| Continuity, homeomorphism, subspace topology | Maps between finite spaces | [Finite topological spaces](../modules/topology.md#finite-topological-spaces) · `FiniteTopology<T>.Subspace` |
| Finite metric spaces and metric axiom check | Lists every violated axiom exactly | [Finite metric spaces](../modules/topology.md#finite-metric-spaces) · `FiniteMetricSpace<T>.Violations` |
| Open and closed balls, induced topology | Metric balls and generated topology | [Finite metric spaces](../modules/topology.md#finite-metric-spaces) · `FiniteMetricSpace<T>.OpenBall / Topology` |
| Manhattan, Chebyshev and Hamming metrics | Ready-made rational metrics | [Finite metric spaces](../modules/topology.md#finite-metric-spaces) · `Metrics` |
| Simplicial complexes and Euler characteristic | Complexes from facets, standard spaces (sphere, torus, projective plane) | [Simplicial homology](../modules/topology.md#simplicial-homology) · `SimplicialComplex` |
| Betti numbers over Q and Z/p | Homology ranks by exact elimination | [Simplicial homology](../modules/topology.md#simplicial-homology) · `SimplicialComplex.BettiNumbers` |
| Integral homology and torsion (Smith normal form) | Free rank and torsion coefficients from boundary matrices | [Integral homology and torsion](../modules/topology.md#integral-homology-and-torsion) · `SimplicialComplex.IntegerHomology / InvariantFactors` |
| Universal coefficient theorem | Relates mod-p Betti numbers and torsion | [Integral homology and torsion](../modules/topology.md#integral-homology-and-torsion) · `SimplicialComplex.IntegerHomology` |
| Cubical homology | Homology of pixel and voxel images without triangulation | [Cubical homology](../modules/topology.md#cubical-homology) · `CubicalComplex.IntegerHomology` |
| Čech cohomology of a cover | Nerve of a finite family; cover by subcomplexes checked to be acyclic | [Čech cohomology of a cover](../modules/topology.md#čech-cohomology-of-a-cover) · `SimplicialComplex.CechNerve` |
| Integral cohomology | Cohomology groups from homology | [Cohomology](../modules/topology.md#cohomology) · `SimplicialComplex.IntegerCohomology` |
| Cup product and cohomology ring | Cocycle bases and cup product tables over Q or Z/p | [Cohomology](../modules/topology.md#cohomology) · `SimplicialComplex.CupProductTable / CohomologyBasis` |
| Simplex link | Link of a simplex in a complex | [Triangulated manifolds](../modules/topology.md#triangulated-manifolds) · `SimplicialComplex.Link` |
| Pseudomanifold and boundary complex test | Checks face-sharing conditions and extracts boundary | [Triangulated manifolds](../modules/topology.md#triangulated-manifolds) · `IsPseudomanifold / BoundaryComplex` |
| Combinatorial and homology manifold test | Vertex link sphere or ball recognition (bistellar certificates from dimension 4), homology manifold in any dimension | [Triangulated manifolds](../modules/topology.md#triangulated-manifolds) · `IsCombinatorialManifold / IsHomologyManifold` |
| Orientability test | Sign propagation through shared faces by breadth-first search | [Triangulated manifolds](../modules/topology.md#triangulated-manifolds) · `SimplicialComplex.IsOrientable` |
| Classification of surfaces (sphere, torus, projective plane, Klein bottle, disk, Möbius strip) | Classifies by Euler characteristic, orientability and boundary | [Triangulated manifolds](../modules/topology.md#triangulated-manifolds) · `SimplicialComplex.ClassifySurface` |
| Fundamental group (edge-path group, Tietze moves) | Group presentation with spanning tree and simplification, abelianisation | [Triangulated manifolds](../modules/topology.md#triangulated-manifolds) · `SimplicialComplex.FundamentalGroup` |
| Riemannian metric, Christoffel symbols, curvature tensors | Symbolic Levi-Civita connection, Riemann, Ricci and scalar curvature in tidy form (flat metrics give 0) | [Riemannian geometry](../modules/topology.md#riemannian-geometry) · `RiemannianMetric` |
| Standard metrics (Euclidean, polar, sphere, hyperbolic plane) | Ready-made metrics with known curvature | [Riemannian geometry](../modules/topology.md#riemannian-geometry) · `RiemannianMetric.UnitSphere / HyperbolicPlane` |
| Coordinate change of a metric (pull-back, chart transitions) | Metric in new coordinates by symbolic Jacobian | [Riemannian geometry](../modules/topology.md#riemannian-geometry) · `RiemannianMetric.ChangeCoordinates` |
| Geodesic equation and integration (Runge–Kutta 4) | Initial-value geodesics with speed check | [Riemannian geometry](../modules/topology.md#riemannian-geometry) · `IntegrateGeodesic / GeodesicAcceleration` |
| Curve length (composite Simpson rule) | Length of a parametrised curve in a metric | [Riemannian geometry](../modules/topology.md#riemannian-geometry) · `CurveLength` |
| Geodesic distance (shooting method, relaxation, Richardson error estimate) | Boundary-value geodesic by Newton shooting | [Riemannian geometry](../modules/topology.md#riemannian-geometry) · `GeodesicDistance` |

## Algorithms

| Feature / algorithm | What it does | Where |
|---|---|---|
| Vectorised sorting network | Sorts integers and floating-point numbers with AVX-512, AVX2 or 128-bit vectors; the running time does not depend on the values | [Sorting](../modules/algorithms.md#sorting-networks) · `NetworkSort.Sort, SortDescending` |
| Stable sorting permutation | Indices in sorted order, and items that move with their keys | [Sorting](../modules/algorithms.md#sorting-networks) · `NetworkSort.ArgSort` |
| Smallest and largest values (top-k) | The k best values without sorting everything | [Sorting](../modules/algorithms.md#sorting-networks) · `NetworkSort.Smallest, NetworkSort.Largest` |
| Comparison sorts as objects | Merge, quick, heap, insertion, shell, smooth, patience, cycle sort and many more, with stability and running times | [Comparison sorts](../modules/algorithms.md#comparison-sorts) · `SortAlgorithm.All` |
| Timsort, powersort, driftsort | Stable sorts of modern standard libraries that use existing order | [Comparison sorts](../modules/algorithms.md#comparison-sorts) · `SortAlgorithm.Tim, Power, Drift` |
| Introsort, pattern-defeating quicksort | Quicksorts with a guaranteed $n \log n$ | [Comparison sorts](../modules/algorithms.md#comparison-sorts) · `SortAlgorithm.Intro, PatternDefeatingQuick` |
| Parallel merge sort and sample sort | Sorting on several threads | [Comparison sorts](../modules/algorithms.md#comparison-sorts) · `SortAlgorithm.ParallelMerge, Sample` |
| Counting, radix, American flag, bucket and flash sort | Sorting of numbers without comparisons | [Sorting without comparisons](../modules/algorithms.md#sorting-without-comparisons) · `DistributionSort` |
| Fractal sort and learned sort | Radix sort with a compressed histogram; buckets from a learned distribution | [Sorting without comparisons](../modules/algorithms.md#sorting-without-comparisons) · `DistributionSort.Fractal, Learned` |
| Multikey quicksort and burstsort | Sorting of strings character by character | [Sorting strings](../modules/algorithms.md#sorting-strings) · `StringSort` |
| Suffix arrays and Burrows-Wheeler transform | Induced sorting in linear time, common prefixes, pattern search, distinct and longest repeated or common substrings, transform and inverse | [Suffix arrays](../modules/algorithms.md#suffix-arrays) · `SuffixArray`, `BurrowsWheeler` |

## Visualization

| Feature / algorithm | What it does | Where |
|---|---|---|
| LaTeX output of expressions | Typesets expressions with correct parenthesisation | [ExpressionRenderer: text formats](../modules/visualization.md#expressionrenderer-text-formats) · `ExpressionRenderer.ToLatex` |
| MathML output (renderer) | Presentation MathML for an expression | [ExpressionRenderer: text formats](../modules/visualization.md#expressionrenderer-text-formats) · `ExpressionRenderer.ToMathML` |
| SVG typesetting of formulas | Standalone SVG of a rendered expression | [ExpressionRenderer: text formats](../modules/visualization.md#expressionrenderer-text-formats) · `ExpressionRenderer.ToSVG` |
| Interactive HTML formula page (MathJax) | Page with typeset formula and variable list | [ExpressionRenderer: text formats](../modules/visualization.md#expressionrenderer-text-formats) · `ExpressionRenderer.ToInteractiveHTML` |
| Bitmap rendering of formulas | Skia bitmap of an expression | [ExpressionRenderer: text formats](../modules/visualization.md#expressionrenderer-text-formats) · `ExpressionRenderer.RenderToBitmap` |
| Function plotting (y = f(x)) | Plots functions and several curves with legend | [PlottingEngine: coordinate mapping](../modules/visualization.md#plottingengine-coordinate-mapping) · `PlottingEngine.PlotFunction / PlotFunctions` |
| Parametric and polar plots | Plots parametric curves and polar functions with auto-scaling | [PlottingEngine: coordinate mapping](../modules/visualization.md#plottingengine-coordinate-mapping) · `PlottingEngine.PlotParametric / PlotPolar` |
| Contour plots | Level lines of f(x,y) by marching squares | [PlottingEngine: coordinate mapping](../modules/visualization.md#plottingengine-coordinate-mapping) · `PlottingEngine.PlotContour` |
| Vector field / direction field plots | Arrow plots of planar vector fields | [PlottingEngine: coordinate mapping](../modules/visualization.md#plottingengine-coordinate-mapping) · `PlottingEngine.PlotVectorField` |
| Histogram plots | Equal-width histogram of data | [PlottingEngine: coordinate mapping](../modules/visualization.md#plottingengine-coordinate-mapping) · `PlottingEngine.PlotHistogram` |
| PNG, JPEG, WebP export | Encodes plot surface to image files | [PlottingEngine: coordinate mapping](../modules/visualization.md#plottingengine-coordinate-mapping) · `PlottingEngine.SaveToFile` |
| Vector (SVG) export of Skia plots | Records plot primitives as SVG | [Vector output: `ExportToSVG`](../modules/visualization.md#vector-output-exporttosvg) · `PlottingEngine.ExportToSVG` |
| Managed SVG and PNG plots (no native library) | Series-based plots written as SVG or rasterised | [Managed 2D plots: SvgPlot](../modules/visualization.md#managed-2d-plots-svgplot) · `SvgPlot` |
| Liang–Barsky line clipping | Clips polylines to the plot view | [Managed 2D plots: SvgPlot](../modules/visualization.md#managed-2d-plots-svgplot) · `SvgPlot` |
| Nice tick values (1-2-5 rule) | Exact rational axis ticks | [Nice ticks](../modules/visualization.md#nice-ticks) · `Ticks.Nice` |
| Pole and jump detection in function graphs (adaptive bisection) | Splits curves at asymptotes and discontinuities, robust y range | [Function graphs with poles and jumps](../modules/visualization.md#function-graphs-with-poles-and-jumps) · `CurveSampler.SampleFunction` |
| Compiled curve sampling with error bound | Fast plots; exact evaluation where rounding would show, or for the whole curve | [Compiled and exact evaluation](../modules/visualization.md#compiled-and-exact-evaluation) · `CurveEvaluation` |
| Parametric and polar curve sampling | Break-aware sampling of curves | [Parametric and polar curves](../modules/visualization.md#parametric-and-polar-curves) · `CurveSampler.SampleParametric / SamplePolar` |
| Marching squares contour lines | Traces level sets with saddle disambiguation and polyline joining | [Contour lines: marching squares](../modules/visualization.md#contour-lines-marching-squares) · `MarchingSquares.Contours` |
| Anti-aliased raster drawing, bitmap font and PNG encoder | Pure-managed rasterisation with built-in font | [Raster output without native code](../modules/visualization.md#raster-output-without-native-code) · `RasterImage / BitmapFont / ToPng` |
| Interactive 2D, 3D, parameter-explorer and comparison pages | HTML/JavaScript plots with Chart.js and Plotly | [InteractivePlotter: HTML/JavaScript](../modules/visualization.md#interactiveplotter-htmljavascript) · `InteractivePlotter` |
| Expression to JavaScript translation | Translates expressions and special functions (Gamma, erf, zeta, Bessel, elliptic integrals) for browser evaluation | [InteractivePlotter: HTML/JavaScript](../modules/visualization.md#interactiveplotter-htmljavascript) · `JavaScriptTranslator.Translate` |
