using AxiomSharp.Calculus;

namespace AxiomSharp.Docs.Tests;

/// <summary>Samples for the curve discussion, extrema, improper integrals, series, multiple integrals and differential
/// equation sections of docs/modules/calculus.md.</summary>
public class CalculusAnalysisExamples
{
    private static readonly Rational Tol = new(1, BigInteger.Pow(10, 20));

    private static bool Close(Rational a, Rational b) => Rational.Abs(a - b) < Tol;

    private static Rational Value(Expression e) => e.Evaluate(EvaluationContext.Empty.WithDigits(40));

    [Fact]
    public void CurveDiscussion()
    {
        #region CurveDiscussion
        var x = Expression.Variable("x");

        // f(x) = x^2/(x-1) = x + 1 + 1/(x-1)
        var discussion = Steps.Capture(() => CurveAnalysis.AnalyzeFunction(x * x / (x - 1), x));
        CurveAnalysis.FunctionAnalysis a = discussion.Value;

        string domain = a.Domain.ToLatex();                    // (-\infty, 1) \cup (1, \infty)
        ZeroInfo zero = a.Zeros[0];                            // x = 0, multiplicity 2 (no sign change)
        PoleInfo pole = a.Poles[0];                            // x = 1, order 1, sign change
        AsymptoteInfo oblique = a.Asymptotes.Single(s => s.Type == AsymptoteType.Oblique);  // y = x + 1
        ExtremumInfo max = a.Extrema[0], min = a.Extrema[1];   // maximum (0, 0), minimum (2, 4)
        var centre = a.Symmetry.SymmetryCenter;                // point symmetry about (1, 2)
        int steps = discussion.Steps.Count;                    // the complete discussion as worked steps
        #endregion

        Assert.Equal("(-\\infty, 1) \\cup (1, \\infty)", domain);
        Assert.Equal((Rational.Zero, 2, false), (zero.Point.RationalValue!.Value, zero.Multiplicity!.Value, zero.SignChange));
        Assert.Equal((Rational.One, 1, true), (pole.Point.RationalValue!.Value, pole.Order!.Value, pole.SignChange));
        Assert.Equal(new Rational(3), oblique.Equation!.Evaluate(x.Is(2)));
        Assert.Equal((ExtremumType.LocalMaximum, Rational.Zero), (max.Type, max.Y!.RationalValue!.Value));
        Assert.Equal((ExtremumType.LocalMinimum, new Rational(4)), (min.Type, min.Y!.RationalValue!.Value));
        Assert.Equal(new Rational(2), Value(centre!.Value.Y));
        Assert.True(steps > 20);
    }

    [Fact]
    public void CurveDiscussionTranscendental()
    {
        #region CurveDiscussionTranscendental
        var x = Expression.Variable("x");

        // f(x) = ln(x)/x on (0, ∞)
        var a = CurveAnalysis.AnalyzeFunction(Fn.Ln(x) / x, x);

        RealValue top = a.Extrema[0].X!;          // x = e  (f' = (1 - ln x)/x² = 0 ⇔ ln x = 1)
        RealValue bend = a.InflectionPoints[0].X!; // x = e^{3/2}  (f'' = (2 ln x - 3)/x³)
        int right = a.Asymptotes[0].RightLimit;  // vertical asymptote x = 0: f → -∞ for x → 0+
        Expression level = a.Asymptotes[1].Equation!;  // horizontal asymptote y = 0 for x → ∞
        #endregion

        Assert.True(top.IsExact && Close(RationalMath.E(40), top.Approximation));
        Assert.True(Close(RationalMath.Exp(new Rational(3, 2), 40), bend.Approximation));
        Assert.Equal(-1, right);
        Assert.Equal(Rational.Zero, Value(level));
    }

    [Fact]
    public void ExtremaOfSeveralVariables()
    {
        #region ExtremaOfSeveralVariables
        var x = Expression.Variable("x");
        var y = Expression.Variable("y");

        // f = xy(1 - x - y): ∇f = (y(1 - 2x - y), x(1 - x - 2y)) = 0 has four solutions
        ExtremaResult free = MultivariableExtrema.CriticalPoints(x * y - x * x * y - x * y * y, x, y);
        StationaryPoint top = free.Points.Single(p => p.Type == CriticalPointType.LocalMaximum);   // (1/3, 1/3), f = 1/27
        int saddles = free.Points.Count(p => p.Type == CriticalPointType.SaddlePoint);            // 3

        // x + y on the circle x² + y² = 2: maximum at (1, 1) with λ = 1/2 (bordered Hesse determinant 16λ > 0)
        ExtremaResult onCircle = MultivariableExtrema.Lagrange(x + y, [x, y], x * x + y * y - 2);
        StationaryPoint best = onCircle.Points.Single(p => p.Type == CriticalPointType.LocalMaximum);
        #endregion

        Assert.True(free.IsComplete);
        Assert.Equal(new Rational(1, 27), top.Value.RationalValue);
        Assert.Equal(new Rational(1, 3), top.Coordinates[0].RationalValue);
        Assert.Equal(3, saddles);
        Assert.Equal((Rational.One, new Rational(1, 2)), (best.Coordinates[0].RationalValue!.Value, best.Multipliers[0].RationalValue!.Value));
    }

    [Fact]
    public void VariableObjectsExample()
    {
        #region VariableObjects
        var (x, u, z, re, im) = (Var.New(), Var.New(), Var.New(), Var.New(), Var.New());

        // integral of cos(x^2) 2x dx with u = x^2
        var antiderivative = IntegrationMethods.SubstitutionIntegration(Expression.Cos(u), x * x, x, u);   // sin(x^2)
        var work = IntegralApplications.EconomicApplications.CapitalFormation(x * x, x, 3);                  // 9
        var square = ComplexAnalysis.ComplexFunction.FromExpression(z * z, z, re, im);                       // re^2 - im^2 + 2 re im i
        #endregion

        Assert.Equal([x.Symbol], antiderivative.GetSymbols());
        Assert.InRange(work.ToDouble(), 9 - 1e-9, 9 + 1e-9);
        Assert.True(square.IsAnalytic(re, im));
    }

    [Fact]
    public void CurvatureAndArcLength()
    {
        #region CurvatureAndArcLength
        var x = Expression.Variable("x");
        var t = Expression.Variable("t");

        Expression tangent = CurveAnalysis.Tangent(x * x, x, 1);           // y = 2x - 1
        Expression normal = CurveAnalysis.Normal(x * x, x, 1)!;            // y = -x/2 + 3/2
        OsculatingCircle c = CurveAnalysis.OsculatingCircle(x * x, x, 1);  // centre (-4, 7/2), ρ = 5^{3/2}/2

        // y = x^{3/2} on [0, 4]: s = (8/27)(10√10 - 1)
        ArcLengthResult s = CurveAnalysis.ArcLength(Expression.Pow(x, 3.Over(2)), x, 0, 4);

        // cycloid x = t - sin t, y = 1 - cos t: one arch has length 8
        ArcLengthResult arch = CurveAnalysis.ParametricArcLength(t - Expression.Sin(t), 1 - Expression.Cos(t), t, 0, 2 * Expression.Pi);
        #endregion

        Assert.Equal(new Rational(5), tangent.Evaluate(x.Is(3)));
        Assert.Equal(Rational.Zero, normal.Evaluate(x.Is(3)));
        Assert.Equal((new Rational(-4), new Rational(7, 2)), (Value(c.CenterX), Value(c.CenterY)));
        Assert.True(s.IsExact);
        Assert.True(Close(new Rational(8, 27) * (10 * RationalMath.Sqrt(10, 40) - 1), s.Value));
        Assert.True(Rational.Abs(arch.Value - 8) < new Rational(1, 1_000_000));
    }

    [Fact]
    public void ImproperIntegralsExample()
    {
        #region ImproperIntegrals
        var x = Expression.Variable("x");

        // ∫_0^1 dx/√x = lim_{ε→0+} [2√x]_ε^1 = 2 (singular end point, limit of the antiderivative)
        ImproperIntegralResult singular = ImproperIntegrals.Evaluate(1 / Expression.Sqrt(x), x, 0, 1);

        // ∫_1^∞ dx/x diverges: ln x → ∞
        ImproperIntegralResult harmonic = ImproperIntegrals.Evaluate(1 / x, x, 1, null);

        // ∫_0^∞ dx/√(x⁵+1): no antiderivative, but the integrand ~ x^{-5/2} (p = 5/2 > 1) converges;
        // the value comes from double-exponential quadrature
        ImproperIntegralResult compared = ImproperIntegrals.Evaluate(1 / Expression.Sqrt(Expression.Pow(x, 5) + 1), x, 0, null);

        // ∫_0^∞ ln x/(1+x²) dx: |f| ~ |ln x| at 0 and ~ x^{-2} ln x at ∞ converge; x = 1/u turns the integral into its negative
        ImproperIntegralResult symmetric = ImproperIntegrals.Evaluate(Expression.Ln(x) / (1 + x * x), x, 0, null);
        #endregion

        Assert.True(singular.IsExact);
        Assert.Equal(new Rational(2), singular.Value);
        Assert.Equal(Convergence.Divergent, harmonic.Convergence);
        Assert.Equal(Convergence.Convergent, compared.Convergence);
        Assert.False(compared.IsExact);
        // Γ(1/5)Γ(3/10)/(5√π) = 1.54970... (substitute t = x⁵ and use the beta integral)
        Assert.True(Rational.Abs(compared.Value!.Value - new Rational(1549696, 1_000_000)) < new Rational(1, 100_000));
        Assert.True(symmetric.IsExact);
        Assert.Equal(Rational.Zero, symmetric.Value);
    }

    [Fact]
    public void ImproperIntegralsWithDigits()
    {
        #region ImproperIntegralQuadrature
        var x = Expression.Variable("x");

        // no closed form: 40 digits by double-exponential quadrature (ln x / (x - 1) integrates to π²/6)
        ImproperIntegralResult basel = ImproperIntegrals.Evaluate(Expression.Ln(x) / (x - 1), x, 0, 1, 40);

        // the quadrature alone, without a convergence proof: ∫_{-∞}^{∞} e^{-x²} dx = √π
        Rational gauss = ImproperIntegrals.Quadrature(Expression.Exp(-x * x), x, null, null, 40);

        // a slowly decaying oscillation: ∫_0^∞ sin x / x dx = π/2
        Rational dirichlet = ImproperIntegrals.Quadrature(Expression.Sin(x) / x, x, 0, null, 40);

        // a polynomial phase with several terms: beyond a point the phase is the new variable
        Rational cubic = ImproperIntegrals.Quadrature(Expression.Sin(x * x * x + x), x, 0, null, 20);

        // several oscillating factors are rewritten into single ones: ∫_0^∞ sin³ x / x dx = π/4
        Rational cube = ImproperIntegrals.Quadrature(Expression.Pow(Expression.Sin(x), 3) / x, x, 0, null, 30);
        #endregion

        Assert.False(basel.IsExact);
        var pi = RationalMath.Pi(60);
        Assert.True(Rational.Abs(basel.Value!.Value - pi * pi / 6) < new Rational(1, BigInteger.Pow(10, 38)));
        Assert.True(Rational.Abs(gauss - RationalMath.Sqrt(pi, 50)) < new Rational(1, BigInteger.Pow(10, 38)));
        Assert.True(Rational.Abs(dirichlet - pi / 2) < new Rational(1, BigInteger.Pow(10, 38)));
        // the series of Γ((k+1)/3)/k! on the ray arg x = π/6, see ImproperOscillatoryTests
        Assert.Equal(0.534115930272041, cubic.ToDouble(), 1e-12);
        // sin³ x = (3 sin x - sin 3x)/4, and both integrals of sin(kx)/x are π/2
        Assert.True(Rational.Abs(cube - pi / 4) < new Rational(1, BigInteger.Pow(10, 28)));
    }

    [Fact]
    public void ImproperIntegralsWithLetterBoundsExample()
    {
        #region ImproperIntegralsWithLetterBounds
        var x = Expression.Variable("x");
        var letters = new SymbolScope();
        letters.Positive(out var a);

        // ∫_a^∞ dx/x² = 1/a and ∫_0^a dx/√x = 2√a: null stands for ±∞
        var tail = ImproperIntegrals.EvaluateBetween(1 / (x * x), x, a, null);
        var root = ImproperIntegrals.EvaluateBetween(1 / Expression.Sqrt(x), x, 0, a);
        #endregion

        Assert.Equal((1 / a).Tidy(), tail.Exact!.Tidy());
        Assert.Equal(2 * Math.Sqrt(3), root.Exact!.Substitute(a, 3).Evaluate().ToDouble(), 1e-12);
    }

    [Fact]
    public void SeriesExample()
    {
        #region SeriesConvergence
        var n = Expression.Variable("n");
        Expression Factorial(Expression e) => Fn.Factorial(e);

        SeriesTestResult p = SeriesAnalysis.Test(1 / (n * n), n);                           // p-series, p = 2: convergent
        SeriesTestResult ratio = SeriesAnalysis.Test(Expression.Pow(2, n) / Factorial(n), n); // ratio 2/(n+1) → 0
        SeriesTestResult leibniz = SeriesAnalysis.Test(Expression.Pow(-1, n + 1) / n, n);  // only conditionally convergent

        Expression? telescoping = SeriesAnalysis.Sum(1 / (n * (n + 1)), n, 1);   // 1/n - 1/(n+1): sum 1
        Expression? zeta2 = SeriesAnalysis.Sum(1 / (n * n), n, 1);               // π²/6
        Expression? exp2 = SeriesAnalysis.Sum(Expression.Pow(2, n) / Factorial(n), n, 0);  // e²

        // Σ (x-2)^n/(3^n n): R = lim |a_n/a_{n+1}| = 3, converges at x = -1 (Leibniz), diverges at x = 5
        ConvergenceRegion region = SeriesAnalysis.PowerSeries(1 / (Expression.Pow(3, n) * n), n, 2, 1);
        string interval = region.Interval.ToLatex();                              // [-1, 5)
        #endregion

        Assert.Equal((Convergence.Convergent, ConvergenceTest.LimitComparisonTest), (p.Convergence, p.Test));
        Assert.Equal((Convergence.Convergent, ConvergenceTest.RatioTest), (ratio.Convergence, ratio.Test));
        Assert.False(leibniz.Absolute);
        Assert.Equal(Expression.Constant(Rational.One), telescoping);
        var pi = RationalMath.Pi(45);
        Assert.True(Close(pi * pi / 6, Value(zeta2!)));
        Assert.True(Close(RationalMath.Exp(2, 45), Value(exp2!)));
        Assert.Equal(new Rational(3), region.Radius!.RationalValue);
        Assert.Equal("[-1, 5)", interval);
    }

    [Fact]
    public void MultipleIntegralsExample()
    {
        #region MultipleIntegrals
        var (x, y) = (Expression.Variable("x"), Expression.Variable("y"));
        var (r, theta, phi) = (Expression.Variable("r"), Expression.Variable("theta"), Expression.Variable("phi"));

        // ∫_0^1 ∫_0^x xy dy dx = ∫_0^1 x³/2 dx = 1/8 (bounds of the inner integral depend on x)
        MultipleIntegralResult inner = (x * y).Integrate((x, 0, 1), (y, 0, x));

        // ∬_{x²+y²≤1} (x² + y²) dA in polar coordinates: the Jacobian r gives ∫_0^{2π} ∫_0^1 r³ dr dφ = π/2
        MultipleIntegralResult polar = IteratedIntegrals.Integrate(x * x + y * y, CoordinateSystem.Polar,
            new IntegrationLimits(r, 0, 1), new IntegrationLimits(phi, 0, 2 * Expression.Pi));

        // upper half of the unit ball (spherical, |det J| = r² sin θ): volume 2π/3, centroid z = 3/8
        MassProperties halfBall = IteratedIntegrals.Properties(1, CoordinateSystem.Spherical,
            new IntegrationLimits(r, 0, 1), new IntegrationLimits(theta, 0, Expression.Pi / 2), new IntegrationLimits(phi, 0, 2 * Expression.Pi));
        #endregion

        Assert.Equal(new Rational(1, 8), inner.Value);
        Assert.True(polar.IsExact);
        Assert.True(Close(RationalMath.Pi(45) / 2, polar.Value));
        Assert.True(Close(2 * RationalMath.Pi(45) / 3, halfBall.Mass.Value));
        Assert.Equal(new Rational(3, 8), halfBall.Centroid[2].Value);
    }

    [Fact]
    public void DifferentialEquationsExample()
    {
        #region SystemsAndBoundaryValueProblems
        var (x, t) = (Expression.Variable("x"), Expression.Variable("t"));

        // x' = y, y' = -x with x(0) = 1, y(0) = 0: x = cos t, y = -sin t (matrix exponential)
        var a = new AxiomSharp.LinearAlgebra.Matrix(new Expression[,] { { 0, 1 }, { -1, 0 } });
        AxiomSharp.LinearAlgebra.Vector rotation = BoundaryValueProblems.SolveSystem(a, new AxiomSharp.LinearAlgebra.Vector([1, 0]), t);

        // Bessel's equation of order 0: J_0(x) = 1 - x²/4 + x⁴/64 - … (Frobenius, r = 0)
        SeriesSolution j0 = BoundaryValueProblems.BesselSeries(0, x, 5);

        // -y'' = λy, y(0) = 0, y'(1) = 0: λ_n = ((2n-1)π/2)², y_n = sin((2n-1)πx/2)
        IReadOnlyList<Eigenpair> modes = BoundaryValueProblems.SturmLiouville(x, 1, BoundaryCondition.Dirichlet, BoundaryCondition.Neumann, 3);

        // heat equation u_t = u_xx on [0, π], u = 0 at the ends, u(x, 0) = x(π - x):
        // u = Σ b_n e^{-n² t} sin nx with b_n = 4(1 - (-1)^n)/(π n³)
        SeparatedSolution heat = BoundaryValueProblems.HeatEquation(x * (Expression.Pi - x), x, t, 1, Expression.Pi, 3);

        // with a source, u_t = u_xx + sin x, u(x, 0) = 0, u = 0 at the ends: u = (1 - e^{-t}) sin x
        var zero = EndCondition.Dirichlet(0);
        SeparatedSolution heated = BoundaryValueProblems.HeatEquation(0, x, t, 1, Expression.Pi, zero, zero, source: Expression.Sin(x), terms: 3);
        #endregion

        Assert.Equal(Expression.Cos(t), rotation[0]);
        Assert.Equal(new Rational(1, 64), j0.Coefficients[4]);
        var pi = RationalMath.Pi(45);
        Assert.True(Close(pi * pi / 4, Value(modes[0].Eigenvalue)));
        Assert.True(Close(8 / pi, Value(heat.GeneralTerm!.Substitute("n", 1).Substitute("t", 0).Substitute("x", pi / 2))));
        Assert.True(Close(1 - RationalMath.Exp(-1, 45), Value(heated.PartialSum.Substitute("t", 1).Substitute("x", pi / 2))));
    }

    [Fact]
    public void SpecialFunctionIntegralsExample()
    {
        #region SpecialFunctionIntegralTable
        Expression gamma = SpecialFunctionIntegrals.GammaIntegral(5.Over(2));      // ∫_0^∞ x^{3/2} e^{-x} dx = 3√π/4
        Expression beta = SpecialFunctionIntegrals.BetaIntegral(1.Over(2), 3.Over(2));  // π/2
        Expression gauss = SpecialFunctionIntegrals.GaussianMoment(2, 1);                    // ∫_0^∞ x² e^{-x²} dx = √π/4
        Expression wallis = SpecialFunctionIntegrals.WallisIntegral(5);                      // ∫_0^{π/2} sin⁵x dx = 8/15
        #endregion

        var pi = RationalMath.Pi(45);
        var sqrtPi = RationalMath.Sqrt(pi, 45);
        Assert.True(Close(3 * sqrtPi / 4, Value(gamma)));
        Assert.True(Close(pi / 2, Value(beta)));
        Assert.True(Close(sqrtPi / 4, Value(gauss)));
        Assert.Equal(new Rational(8, 15), Value(wallis));
    }

    [Fact]
    public void Series_expansion()
    {
        #region SeriesExpansion
        var n = Expression.Variable("n");
        var parts = SeriesAnalysis.Test(Expression.Sqrt(n + 1) - Expression.Sqrt(n), n);   // divergent: 1/(2√n)
        var rest = SeriesAnalysis.Test(Expression.Sin(1 / n) - 1 / n, n);                  // absolutely convergent: -1/(6n³)
        #endregion
        Assert.Equal(Convergence.Divergent, parts.Convergence);
        Assert.Equal(Convergence.Convergent, rest.Convergence);
        Assert.True(rest.Absolute);
    }

    [Fact]
    public void Limit_cases()
    {
        #region LimitCases
        var (x, a) = (Expression.Variable("x"), Expression.Variable("a"));
        var power = Limits.LimitAtInfinityCases(Expression.Pow(x, a), x);   // ∞ (a > 0), 0 (a < 0), 1 (a = 0)
        var two = power.For(a.Is(2));                                        // +∞
        var none = power.For(a.Is(0));                                       // 1
        var b = Expression.Variable("b");
        var race = Limits.LimitAtInfinityCases(Expression.Exp(a * x) / Expression.Pow(x, b), x);   // a decides, at a = 0 then b
        var ratio = Limits.LimitCases(Expression.Sin(a * x) / (b * x), x, 0);                      // a/b for b ≠ 0
        var waves = Limits.LimitCases(Expression.Sin(a * x) / Expression.Sin(b * x), x, 0);        // a/b, only for b ≠ 0
        var bases = Limits.LimitAtInfinityCases(Expression.Pow(a, x) / Expression.Pow(b, x), x);   // ∞, 0, 1 for a >, <, = b
        var share = Limits.LimitAtInfinityCases(Expression.Pow(a, x) / (1 + Expression.Pow(a, x)), x);
        var half = share.For(a.Is(1));                                                             // 1/2
        #endregion
        Assert.Equal(3, power.Count);
        Assert.Equal(1, two.Infinity);
        Assert.Equal(Rational.One, none.Value);
        Assert.Equal(5, race.Count);
        Assert.Equal("a / b", ratio.For().Symbolic!.ToString().Trim('(', ')'));
        Assert.Equal("b ≠ 0", Assert.Single(Assert.Single(waves).Requirements).Condition.ToString());
        Assert.Equal(Rational.Zero, bases.For(a.Is(2), b.Is(5)).Value);
        Assert.Equal(new Rational(1, 2), half.Value);
    }
}
