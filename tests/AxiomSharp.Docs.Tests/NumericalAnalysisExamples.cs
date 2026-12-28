using AxiomSharp.NumericalAnalysis;
using EndCondition = AxiomSharp.Calculus.EndCondition;

namespace AxiomSharp.Docs.Tests;

/// <summary>Samples for docs/modules/numerical-analysis.md (root finding, interpolation, quadrature, differences).</summary>
public class NumericalAnalysisExamples
{
    private static readonly Dictionary<string, Rational> NoVariables = new();

    [Fact]
    public void ParabolicFiniteDifferences()
    {
        #region ParabolicFiniteDifferences
        var (x, t) = (Expression.Variable("x"), Expression.Variable("t"));

        // u_t = (1 + x) u_xx - u on [0, 1], u(x, 0) = sin πx, u = 0 at x = 0, u_x = 0 at x = 1
        var u = ParabolicEquations.Solve(x, t, 0, 1, until: 1, Expression.Sin(Expression.Pi * x),
            EndCondition.Dirichlet(0), EndCondition.Neumann(0), a: 1 + x, c: -1, cells: 100, steps: 100);
        var middle = u.At(0.5, 1);   // interpolated from the grid values
        #endregion

        // halving h and τ changes the value by about a quarter of the error of the coarse grid (order 2)
        var coarse = ParabolicEquations.Solve(x, t, 0, 1, 1, Expression.Sin(Expression.Pi * x),
            EndCondition.Dirichlet(0), EndCondition.Neumann(0), a: 1 + x, c: -1, cells: 50, steps: 50).At(0.5, 1);
        Assert.InRange(Math.Abs(coarse - middle), 1e-7, 1e-4);
        Assert.InRange(middle, 0, 1);
    }

    [Fact]
    public void WaveFiniteDifferences()
    {
        #region WaveFiniteDifferences
        var (x, t) = (Expression.Variable("x"), Expression.Variable("t"));

        // a plucked string u_tt = u_xx: u(x, 0) = sin πx, u_t(x, 0) = 0, fixed ends; after half a period u = -sin πx
        var u = WaveEquations.Solve(x, t, 0, 1, until: 1, Expression.Sin(Expression.Pi * x), 0,
            EndCondition.Dirichlet(0), EndCondition.Dirichlet(0), cells: 100, steps: 100);
        var middle = u.At(0.5, 1);   // close to -1
        #endregion

        Assert.Equal(-1, middle, 1e-3);
    }

    [Fact]
    public void ExactWave()
    {
        #region ExactWave
        var (x, t) = (Expression.Variable("x"), Expression.Variable("t"));

        // u = x² + t² solves u_tt = u_xx, and the scheme is exact for quadratics: u(1/2, 1) = 5/4
        var u = WaveEquations.Solve(x, t, 0, 1, until: 1, x * x, 0,
            EndCondition.Dirichlet(t * t), EndCondition.Dirichlet(1 + t * t), cells: 4, steps: 3, digits: 20);
        var middle = u.At(new Rational(1, 2), 1);   // 5/4
        #endregion

        Assert.Equal(new Rational(5, 4), middle);
    }

    [Fact]
    public void EllipticFiniteDifferences()
    {
        #region EllipticFiniteDifferences
        var (x, y) = (Expression.Variable("x"), Expression.Variable("y"));

        // -∇·((1 + x²) ∇u) = 1 on the unit square, u = 0 on the boundary
        var u = EllipticEquations.Solve(x, y, (0, 1), (0, 1), 0, a: 1 + x * x, f: 1, cells: 40);
        var centre = u.At(0.5, 0.5);
        #endregion

        // a ≥ 1 gives a smaller solution than for a = 1 (comparison principle); for a = 1 the centre value is 0.0736713...
        var poisson = EllipticEquations.Solve(x, y, (0, 1), (0, 1), 0, f: 1, cells: 40).At(0.5, 0.5);
        Assert.Equal(0.0736713, poisson, 1e-4);
        Assert.InRange(centre, 0.04, poisson);
    }

    [Fact]
    public void PlaneHeatFiniteDifferences()
    {
        #region PlaneHeatFiniteDifferences
        var (x, y, t) = (Expression.Variable("x"), Expression.Variable("y"), Expression.Variable("t"));

        // u_t = Δu on the unit square, u = sin πx sin πy at t = 0, u = 0 on the boundary
        var u = ParabolicEquations.Solve(x, y, t, (0, 1), (0, 1), until: Rational.One / 10,
            Expression.Sin(Expression.Pi * x) * Expression.Sin(Expression.Pi * y), 0, cells: 40, steps: 40);
        var centre = u.At(0.5, 0.5, 0.1);   // close to e^{-2π²/10} = 0.1389
        #endregion

        Assert.Equal(Math.Exp(-2 * Math.PI * Math.PI / 10), centre, 1e-3);
    }

    [Fact]
    public void ReactionDiffusion()
    {
        #region ReactionDiffusion
        var (x, t, u) = (Expression.Variable("x"), Expression.Variable("t"), Expression.Variable("u"));

        // u_t = u_xx + u(1 - u): a small bump grows towards the stable state u = 1, with u_x = 0 at both ends
        var s = ParabolicEquations.Solve(x, t, 0, 10, until: 10, Expression.Exp(-x * x) / 10,
            EndCondition.Neumann(0), EndCondition.Neumann(0), f: u * (1 - u), cells: 100, steps: 100, unknown: u);
        var atLeftEnd = s.Values[^1][0];    // close to 1: the state u = 1 has taken over there
        #endregion

        Assert.InRange(atLeftEnd, 0.99, 1.0001);
    }

    [Fact]
    public void NonlinearWave()
    {
        #region NonlinearWave
        var (x, t, u) = (Expression.Variable("x"), Expression.Variable("t"), Expression.Variable("u"));

        // u_tt = u_xx - sin u: the kink 4 atan(e^x) at rest is a steady state that turns u from 0 to 2π
        var kink = 4 * Expression.Atan(Expression.Exp(x));
        var s = WaveEquations.Solve(x, t, -10, 10, until: 5, kink, velocity: 0,
            EndCondition.Dirichlet(kink.Substitute(x, -10)), EndCondition.Dirichlet(kink.Substitute(x, 10)), f: -Expression.Sin(u), cells: 200, steps: 50, unknown: u);
        var centre = s.Values[^1][100];   // still π at x = 0
        #endregion

        Assert.Equal(Math.PI, centre, 1e-3);
    }

    [Fact]
    public void PlaneReactionDiffusion()
    {
        #region PlaneReactionDiffusion
        var (x, y, t, u) = (Expression.Variable("x"), Expression.Variable("y"), Expression.Variable("t"), Expression.Variable("u"));

        // u_t = Δu/100 + u(1 - u) on the unit square, held at u = 1 on the boundary: the interior fills up from u = 0
        var s = ParabolicEquations.Solve(x, y, t, (0, 1), (0, 1), until: 10, initial: 0, boundary: 1,
            a: Expression.Constant(new Rational(1, 100)), f: u * (1 - u), cells: 20, steps: 100, unknown: u);
        var centre = s.At(0.5, 0.5, 10);   // close to 1
        #endregion

        Assert.InRange(centre, 0.99, 1.0001);
    }

    [Fact]
    public void NonlinearDiffusion()
    {
        #region NonlinearDiffusion
        var (x, t, u) = (Expression.Variable("x"), Expression.Variable("t"), Expression.Variable("u"));

        // u_t = ((1 + u) u_x)_x in an insulated rod: the heat 1 + cos πx spreads out to its mean 1
        var s = ParabolicEquations.Solve(x, t, 0, 1, until: 2, 1 + Expression.Cos(Expression.Pi * x),
            EndCondition.Neumann(0), EndCondition.Neumann(0), a: 1 + u, cells: 50, steps: 50, unknown: u);
        var last = s.Values[^1];   // every value close to 1
        #endregion

        Assert.All(last, v => Assert.Equal(1, v, 1e-3));
    }

    [Fact]
    public void PlaneWaveFiniteDifferences()
    {
        #region PlaneWaveFiniteDifferences
        var (x, y, t) = (Expression.Variable("x"), Expression.Variable("y"), Expression.Variable("t"));

        // a drum: u_tt = Δu on the unit square, at rest in the shape sin πx sin πy, clamped at the edge
        var u = WaveEquations.Solve(x, y, t, (0, 1), (0, 1), until: 1,
            Expression.Sin(Expression.Pi * x) * Expression.Sin(Expression.Pi * y), velocity: 0, boundary: 0, cells: 40, steps: 40);
        var centre = u.At(0.5, 0.5, 1);   // close to cos(√2 π) = -0.2663
        #endregion

        Assert.Equal(Math.Cos(Math.Sqrt(2) * Math.PI), centre, 1e-2);
    }

    [Fact]
    public void RootFindingApproximate()
    {
        #region RootFindingApproximate
        // the same methods in double (or float, Half, Real): no step recording, the iterates stay machine numbers
        var newton = RootFinding.NewtonRaphson(x => x * x - 2.0, x => 2.0 * x, 1.0);    // 1.4142135623730951
        var secant = RootFinding.SecantMethod(Math.Cos, 0.0, 1.0);                     // π/2 ≈ 1.5707963267948966
        var bisection = RootFinding.Bisection<Real>(x => x * x - 2, 1, 2, tolerance: Real.Of(new Rational(1, 1000)));
        var brent = RootFinding.BrentMethod(x => x * x * x - 2.0 * x - 5.0, 2.0, 3.0);  // 2.0945514815423265
        var falsi = RootFinding.RegulaFalsi(x => Math.Exp(x) - 2.0, 0.0, 1.0);         // ln 2 ≈ 0.6931471805599453
        var ridders = RootFinding.Ridders(x => x * x - 2.0, 1.0, 2.0);                  // √2
        #endregion

        // Newton converges quadratically to √2; the secant to the first positive zero of cos
        Assert.True(newton.Converged);
        Assert.Equal(Math.Sqrt(2), newton.Root, 14);
        Assert.Equal(Math.PI / 2, secant.Root, 12);
        Assert.True(bisection.Converged);
        Assert.Equal(Math.Sqrt(2), bisection.Root.ToDouble(), 3);
        // x^3 - 2x - 5 = 0 (the classical test equation of Newton's method), root 2.0945514815423265...
        Assert.True(brent.Converged);
        Assert.Equal(2.0945514815423265, brent.Root, 12);
        Assert.Equal(Math.Log(2), falsi.Root, 11);
        Assert.Equal(Math.Sqrt(2), ridders.Root, 11);
    }

    [Fact]
    public void InterpolationApproximate()
    {
        #region InterpolationApproximate
        double[] xs = [0.0, 0.5, 1.0, 1.5, 2.0];
        double[] ys = [.. xs.Select(Math.Exp)];
        var p = Interpolation.BarycentricInterpolation(xs, ys);
        double atOne = p.Evaluate(1.25);                                    // ≈ e^1.25 = 3.4903429...
        var spline = Interpolation.CubicSpline.NaturalSpline(xs, ys);
        double s = spline.Evaluate(1.25);                                   // natural spline, S'' = 0 at both ends
        #endregion

        // degree-4 interpolation of e^x on [0, 2]: error ≤ e^2 / 5! · |∏(x - x_i)| ≈ 0.0027 at x = 1.25
        Assert.Equal(Math.Exp(1.25), atOne, 2);
        Assert.Equal(ys[3], p.Evaluate(1.5));
        Assert.Equal(Math.Exp(1.25), s, 1);
        Assert.Equal(ys[2], spline.Evaluate(1.0), 12);
        // the natural spline of a straight line is that line
        var line = Interpolation.CubicSpline.NaturalSpline([0.0, 1.0, 3.0], [1.0, 3.0, 7.0]);
        Assert.Equal(5.0, line.Evaluate(2.0), 12);
    }

    [Fact]
    public void MinimisationApproximate()
    {
        #region MinimisationApproximate
        // minimum of cos on [2, 4] at π; Rosenbrock (1 - x)^2 + 100 (y - x^2)^2 has its minimum at (1, 1)
        double piApprox = AdvancedNumericalMethods.OptimizationAlgorithms.GoldenSectionSearch(Math.Cos, 2.0, 4.0);
        double[] valley = AdvancedNumericalMethods.OptimizationAlgorithms.NelderMead(
            v => (1 - v[0]) * (1 - v[0]) + 100 * (v[1] - v[0] * v[0]) * (v[1] - v[0] * v[0]), [-1.2, 1.0],
            tolerance: 1e-10, maxIterations: 5000);
        #endregion

        Assert.Equal(Math.PI, piApprox, 6);
        Assert.Equal(1.0, valley[0], 4);
        Assert.Equal(1.0, valley[1], 4);
    }

    [Fact]
    public void QuadratureApproximate()
    {
        #region QuadratureApproximate
        var trapezoid = NumericalIntegration.TrapezoidalRule(Math.Sin, 0.0, Math.PI, 100);   // 1.99983550388...
        var simpson = NumericalIntegration.SimpsonsRule(Math.Exp, 0.0, 1.0, 10);              // e - 1 ≈ 1.71828278...
        var romberg = NumericalIntegration.RombergIntegration(x => 4.0 / (1 + x * x), 0.0, 1.0);  // π to about 1e-12
        var gauss = NumericalIntegration.GaussianQuadrature.GaussLegendre(x => x * x * x * x * x, 0.0, 2.0, 3); // 64/6, exact
        #endregion

        // ∫_0^π sin x dx = 2 and ∫_0^1 e^x dx = e - 1: the Error estimates agree with the true errors within 1 %
        Assert.Equal(2.0, trapezoid.Value, 3);
        Assert.InRange(trapezoid.Error / Math.Abs(trapezoid.Value - 2.0), 0.99, 1.01);
        Assert.Equal(Math.E - 1, simpson.Value, 5);
        Assert.InRange(simpson.Error / Math.Abs(simpson.Value - (Math.E - 1)), 0.99, 1.01);
        // ∫_0^1 4/(1 + x^2) dx = 4 arctan 1 = π
        Assert.Equal(Math.PI, romberg.Value, 10);
        // three Gauss points integrate degree ≤ 5 exactly: ∫_0^2 x^5 dx = 2^6/6
        Assert.Equal(64.0 / 6, gauss.Value, 12);
        Assert.Equal(Math.E - 1, NumericalIntegration.GaussianQuadrature.GaussLegendre(Math.Exp, 0.0, 1.0, 8).Value, 13);
    }

    [Fact]
    public void BisectionSqrtTwo()
    {
        #region Bisection
        // Root of f(x) = x^2 - 2 in [1, 2]: the interval halves in every step.
        var result = RootFinding.Bisection(x => x * x - 2, 1, 2,
            tolerance: 1.Over(1000000));

        double root = result.Root.ToDouble();   // 1.41421...
        #endregion

        Assert.True(result.Converged);
        Assert.InRange(root, Math.Sqrt(2) - 1e-5, Math.Sqrt(2) + 1e-5);
    }

    [Fact]
    public void NewtonExactIterates()
    {
        #region NewtonExact
        // x_{k+1} = x_k - f(x_k) / f'(x_k) = (x_k + 2 / x_k) / 2  stays an exact fraction:
        // 1 -> 3/2 -> 17/12 -> 577/408 (all convergents of sqrt(2)).
        var third = RootFinding.NewtonRaphson(
            x => x * x - 2, x => 2 * x, 1, maxIterations: 3);

        var converged = RootFinding.NewtonRaphson(x => x * x - 2, x => 2 * x, 1);
        #endregion

        Assert.Equal(new Rational(577, 408), third.Root);
        Assert.True(converged.Converged);
        Assert.InRange(converged.Root.ToDouble(), Math.Sqrt(2) - 1e-6, Math.Sqrt(2) + 1e-6);
    }

    [Fact]
    public void SecantAndFixedPoint()
    {
        #region SecantFixedPoint
        // Secant method: no derivative needed, order of convergence (1 + sqrt 5)/2.
        var secant = RootFinding.SecantMethod(x => x * x - 2, 1, 2);

        // Fixed-point iteration x = g(x) = 1 + 1/x converges (|g'| < 1 near the fixed point) to the golden ratio.
        var golden = RootFinding.FixedPointIteration(x => 1 + 1 / x, 1);
        #endregion

        Assert.True(secant.Converged);
        Assert.InRange(secant.Root.ToDouble(), Math.Sqrt(2) - 1e-5, Math.Sqrt(2) + 1e-5);
        Assert.True(golden.Converged);
        Assert.InRange(golden.Root.ToDouble(), (1 + Math.Sqrt(5)) / 2 - 1e-5, (1 + Math.Sqrt(5)) / 2 + 1e-5);
    }

    [Fact]
    public void LagrangeAndNewtonInterpolation()
    {
        #region PolynomialInterpolation
        Rational[] xs = [0, 1, 2];
        Rational[] ys = [1, 3, 7];                     // samples of x^2 + x + 1

        var lagrange = Interpolation.LagrangeInterpolation(xs, ys);
        var newton = Interpolation.NewtonInterpolation(xs, ys);

        Rational At(Expression p, Rational x) => p.Evaluate(("x", x));

        Rational p3 = At(lagrange.Polynomial, 3);          // 13
        Rational pHalf = At(newton.Polynomial, 1.Over(2));      // 7/4

        // Newton form: coefficients are the divided differences f[x0], f[x0,x1], f[x0,x1,x2].
        Rational[] dividedDifferences = newton.Coefficients;             // 1, 2, 1
        #endregion

        Assert.Equal(new Rational(13), p3);
        Assert.Equal(new Rational(7, 4), pHalf);
        Assert.Equal([new Rational(1), new Rational(2), new Rational(1)], dividedDifferences);
    }

    [Fact]
    public void NaturalCubicSpline()
    {
        #region NaturalSpline
        Rational[] xs = [0, 1, 2];
        Rational[] ys = [0, 1, 0];

        var spline = Interpolation.CubicSpline.NaturalSpline(xs, ys);

        Rational atKnot = Interpolation.CubicSpline.Evaluate(spline, 1);       // 1 (interpolates)
        Rational atHalf = Interpolation.CubicSpline.Evaluate(spline, 1.Over(2));    // 11/16
        Rational c1 = spline.Segments[1].C;                                                  // S''(1)/2 = -3/2 (curvature at the middle knot)
        #endregion

        Assert.Equal(new Rational(1), atKnot);
        Assert.Equal(new Rational(11, 16), atHalf);
        Assert.Equal(new Rational(-3, 2), c1);
    }

    [Fact]
    public void TrapezoidAndSimpson()
    {
        #region TrapezoidSimpson
        // Integral of x^2 over [0, 1] = 1/3.
        var trapezoid = NumericalIntegration.TrapezoidalRule(x => x * x, 0, 1, 4);
        // T = h * (f0/2 + f1 + f2 + f3 + f4/2) = 11/32; trapezoid.Error = |T_4 - T_2| / 3 = 1/96,
        // here exactly the true error because f'' = 2 is constant.

        // Simpson's rule is exact for polynomials up to degree 3 (error term contains f'''').
        var simpson = NumericalIntegration.SimpsonsRule(x => x * x * x, 0, 1, 2);
        var simpson38 = NumericalIntegration.Simpsons38Rule(x => x * x * x, 0, 1, 3);
        #endregion

        Assert.Equal(new Rational(11, 32), trapezoid.Value);
        Assert.Equal(new Rational(1, 96), trapezoid.Error);
        Assert.Equal(new Rational(1, 4), simpson.Value);
        Assert.Equal(new Rational(1, 4), simpson38.Value);
    }

    [Fact]
    public void RombergExtrapolation()
    {
        #region Romberg
        // Richardson extrapolation of trapezoid sums: the diagonal of the Romberg table
        // reaches the exact value 1/5 of the integral of x^4 over [0, 1] after a few halvings.
        var result = NumericalIntegration.RombergIntegration(
            x => x * x * x * x, 0, 1, maxIterations: 6);
        #endregion

        Assert.Equal(new Rational(1, 5), result.Value);
    }

    [Fact]
    public void DoubleExponentialApproximate()
    {
        #region DoubleExponentialApproximate
        // tanh-sinh in double: the end-point singularity of 1/sqrt(x) is harmless, ∫_0^1 x^(-1/2) dx = 2
        var singular = NumericalIntegration.DoubleExponentialQuadrature(x => 1 / Math.Sqrt(x), 0.0, 1.0);
        // sinh-sinh over the real line: ∫ dx/(1 + x^2) = π
        var line = NumericalIntegration.DoubleExponentialRealLine((double x) => 1 / (1 + x * x));
        #endregion

        Assert.Equal(2.0, singular.Value, 10);
        Assert.Equal(Math.PI, line.Value, 10);
        Assert.Equal(Math.E - 1, NumericalIntegration.DoubleExponentialQuadrature(Math.Exp, 0.0, 1.0).Value, 13);
        Assert.Equal(2f, NumericalIntegration.DoubleExponentialQuadrature(x => 1 / MathF.Sqrt(x), 0f, 1f, 1e-5f).Value, 3);
    }

    [Fact]
    public void FiniteDifferences()
    {
        #region FiniteDifferences
        Func<Rational, Rational> f = x => x * x * x;
        var one = 1;
        var h = 1.Over(10);

        // f'(1) = 3, f''(1) = 6
        Rational forward = AdvancedNumericalMethods.NumericalDifferentiation.ForwardDifference(f, one, h);   // 331/100 (error O(h))
        Rational central = AdvancedNumericalMethods.NumericalDifferentiation.CentralDifference(f, one, h);   // 301/100 (error O(h^2))
        Rational fivePoint = AdvancedNumericalMethods.NumericalDifferentiation.FivePointStencil(f, one, h);  // 3 (exact up to degree 4)
        Rational second = AdvancedNumericalMethods.NumericalDifferentiation.SecondDerivative(f, one, h);     // 6

        // in double (or any T with roots) the step may be omitted: d/dx sin x at 1 = cos 1
        double dSin = AdvancedNumericalMethods.NumericalDifferentiation.CentralDifference(Math.Sin, 1.0);   // 0.5403023…
        double dSin4 = AdvancedNumericalMethods.NumericalDifferentiation.FivePointStencil(Math.Sin, 1.0);   // error ~1e-13
        #endregion

        Assert.Equal(Math.Cos(1), dSin, 9);
        Assert.Equal(Math.Cos(1), dSin4, 11);
        Assert.Equal(-Math.Sin(1), AdvancedNumericalMethods.NumericalDifferentiation.SecondDerivative(Math.Sin, 1.0), 6);
        Assert.Equal(Math.Cos(1), AdvancedNumericalMethods.NumericalDifferentiation.RichardsonExtrapolation(Math.Sin, 1.0, 0.01, 2), 9);

        Assert.Equal(new Rational(331, 100), forward);
        Assert.Equal(new Rational(301, 100), central);
        Assert.Equal(new Rational(3), fivePoint);
        Assert.Equal(new Rational(6), second);
    }

    [Fact]
    public void NewtonSymbolicDerivative()
    {
        #region NewtonExpression
        // Expression overload: the derivative is computed symbolically (Calculus) and compiled together with f.
        var x = Expression.Variable("x");
        var result = RootFinding.NewtonRaphson(x * x - 2, x, 1, maxIterations: 3);   // 577/408

        // User constants and accuracy come from an EvaluationContext: here sqrt(t) + t = 3 with t^(1/2) evaluated to 40 digits.
        var t = Expression.Variable("t");
        var context = EvaluationContext.Empty.WithDigits(40);
        var rootOfSum = RootFinding.NewtonRaphson(Expression.Sqrt(t) + t - 3, t, 2, context,
            tolerance: 1.Over(1_000_000_000_000));   // (7 - sqrt 13) / 2 = 1.69722436226...
        #endregion

        Assert.Equal(new Rational(577, 408), result.Root);
        Assert.True(rootOfSum.Converged);
        Assert.InRange(rootOfSum.Root.ToDouble(), 1.6972243622, 1.6972243623);
    }

    [Fact]
    public void NewtonWithSteps()
    {
        #region NewtonSteps
        var x = Expression.Variable("x");

        // Steps.Capture records one section per iteration: iterate, function value and the stopping criterion.
        Solution<RootFinding.RootResult> solution = Steps.Capture(() =>
            RootFinding.NewtonRaphson(x * x - 2, x, 1, maxIterations: 3));

        Console.WriteLine(solution.Steps);     // numbered, indented steps
        string latex = solution.Steps.ToLatex();
        #endregion

        Assert.Equal(new Rational(577, 408), solution.Value.Root);
        Assert.Equal(4, solution.Steps.Count(step => step.Description.StartsWith("Iteration")));
        Assert.Contains(solution.Steps, step => step.Formula == "x_{3} = \\frac{577}{408}");
        Assert.Contains("577", latex);
    }

    [Fact]
    public void BrentAndMuller()
    {
        #region BrentMuller
        var x = Expression.Variable("x");
        var f = x * x * x - 2 * x - 5;                       // real root 2.0945514815423265

        var brent = RootFinding.BrentMethod(f, x, 2, 3, tolerance: 1.Over(1_000_000_000));
        var muller = RootFinding.MullerMethod(f, x, 2, 5.Over(2), 3, tolerance: 1.Over(1_000_000_000));

        // Müller: the parabola through three points is exact for a quadratic, so one step suffices.
        var quadratic = RootFinding.MullerMethod(t => t * t - 9, 0, 1, 4);
        #endregion

        Assert.InRange(brent.Root.ToDouble(), 2.0945514815, 2.0945514816);
        Assert.InRange(muller.Root.ToDouble(), 2.0945514815, 2.0945514816);
        Assert.Equal(new Rational(3), quadratic.Root);
    }

    [Fact]
    public void ClampedAndChebyshev()
    {
        #region SplineChebyshev
        // Clamped spline: end slopes are prescribed, so a cubic is reproduced exactly.
        Rational[] xs = [0, 1, 3, 4];
        Rational[] ys = [0, 0, 24, 60];                          // y = x^3 - x
        var clamped = Interpolation.CubicSpline.ClampedSpline(xs, ys, slopeAtStart: -1, slopeAtEnd: 47);
        Rational inside = Interpolation.CubicSpline.Evaluate(clamped, 2);    // 6

        // Chebyshev nodes x_i = cos((2i+1) pi / (2(n+1))) tame the Runge phenomenon of 1/(1+25x^2).
        var nodes = Interpolation.ChebyshevNodes(-1, 1, 3);
        double largestNode = nodes[0].ToDouble();                                          // cos(pi/8) = 0.92388
        #endregion

        Assert.Equal(new Rational(6), inside);
        Assert.InRange(largestNode, 0.92387, 0.92389);
    }

    [Fact]
    public void PadeOfExponential()
    {
        #region Pade
        // exp(x) = 1 + x + x^2/2 + x^3/6 + x^4/24 + ...: the [2/2] Pade approximant is (1 + x/2 + x^2/12) / (1 - x/2 + x^2/12).
        Rational[] taylor = [1, 1, 1.Over(2), 1.Over(6), 1.Over(24)];
        var (numerator, denominator) = Interpolation.PadeCoefficients(taylor, 2, 2);
        var padeAtOne = Interpolation.PadeApproximation(taylor, 2, 2)
            .Evaluate(("x", 1));                     // 19/7 = 2.7143 (e = 2.7183)
        #endregion

        Assert.Equal([new Rational(1), new Rational(1, 2), new Rational(1, 12)], numerator);
        Assert.Equal([new Rational(1), new Rational(-1, 2), new Rational(1, 12)], denominator);
        Assert.Equal(new Rational(19, 7), padeAtOne);
    }

    [Fact]
    public void BestApproximation()
    {
        #region Minimax
        // the best line for x^2 at the points 0, 1, 2, 3 is 3x - 1: the errors are 1, -1, -1, 1
        var line = Interpolation.MinimaxPolynomial([0, 1, 2, 3], [0, 1, 4, 9], degree: 1);
        var p = line.Polynomial;                     // 3x - 1
        var e = line.Error;                          // 1, exactly

        // e^x on [-1, 1] by a cubic: the largest error is 0.00553, the Taylor polynomial has 0.0516
        var x = Expression.Variable("x");
        var cubic = Interpolation.MinimaxPolynomial(Expression.Exp(x), x, -1, 1, degree: 3);
        var alternation = cubic.AlternationPoints;   // 5 points

        // a proved bound of the error at every point of [-1, 1], not only at those that were searched
        var bound = cubic.ProveError(digits: 4);     // a rational number close to 0.00553
        var floor = cubic.ProveLowerBound();         // proved: no cubic has a smaller error than this
        #endregion

        Assert.Equal([-1, 3], p.Coefficients.AsEnumerable());
        Assert.Equal(1, e);
        Assert.Equal(0.00553, cubic.Error.ToDouble(), 5);
        Assert.Equal(5, alternation.Count);
        Assert.NotNull(bound);
        Assert.Equal(0.00553, bound.Value.ToDouble(), 5);
        Assert.NotNull(floor);
        Assert.True(floor <= bound);
        Assert.Equal(0.00553, floor.Value.ToDouble(), 5);
    }

    [Fact]
    public void BestRationalApproximation()
    {
        #region MinimaxRational
        // 1/(1 + x) plus 1/8, minus 1/8, plus 1/8 at 0, 1, 2: the best p/q with deg p = 0 and deg q <= 1 is 1/(1 + x)
        var best = Interpolation.MinimaxRational([0, 1, 2], [9.Over(8), 3.Over(8), 11.Over(24)], numeratorDegree: 0, denominatorDegree: 1);
        var at3 = best.Evaluate(3);                  // 1/4
        var bracket = (best.LowerBound, best.Error); // both 1/8 up to 1e-15

        // e^x on [-1, 1] with degrees (2, 2): the largest error is 0.000087, the best quartic polynomial has 0.00055
        var x = Expression.Variable("x");
        var exp = Interpolation.MinimaxRational(Expression.Exp(x), x, -1, 1, numeratorDegree: 2, denominatorDegree: 2);
        var poleFree = exp.PoleFree;                 // true

        // proved: no p/q of these degrees without a pole on [-1, 1] has a smaller error
        var floor = exp.ProveLowerBound();
        #endregion

        Assert.Equal(0.25, at3.ToDouble(), 10);
        Assert.Equal(0.125, bracket.LowerBound.ToDouble(), 12);
        Assert.Equal(0.125, bracket.Error.ToDouble(), 12);
        Assert.Equal(0.000087, exp.Error.ToDouble(), 6);
        Assert.True(poleFree);
        Assert.InRange(floor!.Value.ToDouble(), 0.999 * exp.Error.ToDouble(), exp.Error.ToDouble());
    }

    [Fact]
    public void GaussQuadrature()
    {
        #region GaussLegendre
        // n-point Gauss-Legendre is exact up to degree 2n-1; nodes are the roots of the Legendre polynomial P_n.
        var x = Expression.Variable("x");
        var (nodes, weights) = NumericalIntegration.GaussLegendreRule(2);            // nodes +-1/sqrt(3), weights 1, 1

        var exact = NumericalIntegration.GaussLegendre(x * x * x + x * x, x, 0, 2, n: 2);   // 4 + 8/3 = 20/3 (degree 3)

        // Gauss-Kronrod G7/K15: 15 points, exact up to degree 22; the difference K15 - G7 estimates the error.
        var kronrod = NumericalIntegration.GaussKronrod(Expression.Constant(1) / (Expression.Constant(1) + x * x), x, 0, 1);   // pi/4
        #endregion

        Assert.InRange(nodes[1].ToDouble(), 1 / Math.Sqrt(3) - 1e-15, 1 / Math.Sqrt(3) + 1e-15);
        Assert.InRange((exact.Value - new Rational(20, 3)).ToDouble(), -1e-25, 1e-25);
        Assert.InRange(kronrod.Value.ToDouble(), Math.PI / 4 - 1e-10, Math.PI / 4 + 1e-10);
        Assert.True(kronrod.Error > Rational.Zero);
    }

    [Fact]
    public void DoubleExponentialIntegrals()
    {
        #region DoubleExponential
        var x = Expression.Variable("x");

        // Integral of exp(-x^2) over the whole real line = sqrt(pi): the substitution makes the integrand decay double-exponentially.
        var gauss = NumericalIntegration.DoubleExponentialRealLine(Expression.Exp(-(x * x)), x);

        // Integrable end-point singularity: integral of 1/sqrt(x) over [0, 1] = 2.
        var singular = NumericalIntegration.DoubleExponentialQuadrature(Expression.Constant(1) / Expression.Sqrt(x), x, 0, 1);
        #endregion

        Assert.InRange(gauss.Value.ToDouble(), Math.Sqrt(Math.PI) - 1e-9, Math.Sqrt(Math.PI) + 1e-9);
        Assert.InRange(singular.Value.ToDouble(), 2 - 1e-7, 2 + 1e-7);
    }

    [Fact]
    public void NonlinearSystemNewton()
    {
        #region NonlinearSystem
        // x^2 + y^2 = 4 and x = y: the Jacobian is derived symbolically.
        var (x, y) = Expression.Variables("x", "y");
        Rational[] solution = AdvancedNumericalMethods.NonlinearSystems.NewtonRaphsonSystem(
            [x * x + y * y - 4, x - y], [x, y], [1, 1],
            tolerance: 1.Over(1_000_000_000_000));                                  // (sqrt 2, sqrt 2)
        #endregion

        Assert.InRange(solution[0].ToDouble(), Math.Sqrt(2) - 1e-9, Math.Sqrt(2) + 1e-9);
        Assert.InRange(solution[1].ToDouble(), Math.Sqrt(2) - 1e-9, Math.Sqrt(2) + 1e-9);
    }
}
