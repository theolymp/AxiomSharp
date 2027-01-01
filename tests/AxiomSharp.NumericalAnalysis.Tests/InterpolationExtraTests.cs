using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.NumericalAnalysis;

namespace AxiomSharp.NumericalAnalysis.Tests;

// Splines, Chebyshev, barycentric, rational and Pade interpolation, exact coefficients, steps.
public class InterpolationExtraTests
{
    private static Rational[] R(params long[] v) => v.Select(i => new Rational(i)).ToArray();
    private static Dictionary<string, Rational> At(Rational x) => new() { ["x"] = x };
    private static Rational EvalAt(Interpolation.InterpolationResult r, Rational x) => r.Polynomial.Evaluate(At(x));
    private static readonly Rational Eps15 = new(1, 1_000_000_000_000_000);

    [Fact]
    public void LinearSplineInterpolation_PiecewiseLinear_InterpolatesCorrectly()
    {
        var spline = Interpolation.LinearSplineInterpolation(R(0, 1, 2, 3), R(0, 2, 1, 3));

        Assert.Equal(Rational.One, Interpolation.CubicSpline.Evaluate(spline, new Rational(1, 2)));
        Assert.Equal(new Rational(3, 2), Interpolation.CubicSpline.Evaluate(spline, new Rational(3, 2)));
        Assert.Equal(new Rational(2), Interpolation.CubicSpline.Evaluate(spline, new Rational(5, 2)));
        Assert.Equal(new Rational(9, 2), Interpolation.CubicSpline.Integrate(spline, 0, 3));   // 1 + 3/2 + 2
    }

    [Fact]
    public void BarycentricInterpolation_EfficientEvaluation_MatchesLagrange()
    {
        // (-1,1),(0,0),(1,1),(2,4) lie on y = x^2
        var b = Interpolation.BarycentricInterpolation(R(-1, 0, 1, 2), R(1, 0, 1, 4));
        var lagrange = Interpolation.LagrangeInterpolation(R(-1, 0, 1, 2), R(1, 0, 1, 4));

        Assert.Equal(new Rational(1, 4), b.Evaluate(new Rational(1, 2)));
        foreach (var x in new[] { new Rational(-3, 7), new Rational(5, 3), new Rational(10) })
        {
            Assert.Equal(EvalAt(lagrange, x), b.Evaluate(x));
        }

        Assert.Equal(new Rational(4), b.Evaluate(2));
    }

    [Fact]
    public void ChebyshevInterpolation_MinimizesError_InterpolatesCorrectly()
    {
        Func<Rational, Rational> f = x => Rational.One / (Rational.One + new Rational(25) * x * x);
        var result = Interpolation.ChebyshevInterpolation(f, new Rational(-1), Rational.One, 10);

        // degree-10 Chebyshev interpolant of the Runge function: max error about 0.1 (equispaced nodes: ~2 at the ends)
        foreach (var xd in new[] { -0.95, -0.5, 0.0, 0.5, 0.95 })
        {
            var x = Rational.FromDouble(xd);
            var err = Math.Abs(EvalAt(result, x).ToDouble() - f(x).ToDouble());
            Assert.True(err < 0.1, $"error {err} at x={xd}");
        }
    }

    [Fact]
    public void ChebyshevNodes_AreCosinesAndSymmetric()
    {
        var nodes = Interpolation.ChebyshevNodes(-1, 1, 3);

        Assert.Equal(4, nodes.Length);
        Assert.True(Math.Abs(nodes[0].ToDouble() - Math.Cos(Math.PI / 8)) < 1e-14);
        Assert.True(Math.Abs(nodes[1].ToDouble() - Math.Cos(3 * Math.PI / 8)) < 1e-14);
        Assert.True(Rational.Abs(nodes[0] + nodes[3]) < Eps15);
        var mapped = Interpolation.ChebyshevNodes(0, 4, 3);
        Assert.True(Rational.Abs(mapped[0] - (2 + 2 * nodes[0])) < Eps15);
    }

    [Fact]
    public void ChebyshevInterpolation_BeatsEquispacedNodesOnRungeFunction()
    {
        Func<Rational, Rational> f = x => Rational.One / (Rational.One + new Rational(25) * x * x);
        var cheb = Interpolation.ChebyshevInterpolation(f, new Rational(-1), Rational.One, 10);
        var xs = Enumerable.Range(0, 11).Select(i => new Rational(-1) + new Rational(i, 5)).ToArray();
        var equi = Interpolation.LagrangeInterpolation(xs, xs.Select(f).ToArray());

        var x95 = new Rational(95, 100);
        Assert.True(Rational.Abs(EvalAt(equi, x95) - f(x95)) > 5 * Rational.Abs(EvalAt(cheb, x95) - f(x95)));
    }

    [Fact]
    public void RationalInterpolation_HandlesPolesCorrectly()
    {
        // (x+1)/(x-1) has a pole at 1; through (0,-1), (2,3), (3,2) with m = n = 1
        var r = Interpolation.RationalInterpolation(R(0, 2, 3), R(-1, 3, 2), 1, 1);

        Assert.Equal(new Rational(-1), EvalAt(r, 0));
        Assert.Equal(new Rational(3), EvalAt(r, 2));
        Assert.Equal(new Rational(2), EvalAt(r, 3));
        Assert.Equal(new Rational(3, 2), EvalAt(r, 5));
        Assert.Equal(Rational.Zero, EvalAt(r, -1));
    }

    [Fact]
    public void Lagrange_Coefficients_AreMonomialCoefficients()
    {
        var poly = Interpolation.LagrangeInterpolation(R(0, 1, 2), R(1, 2, 5));   // x^2 + 1

        Assert.Equal(R(1, 0, 1), poly.Coefficients);
    }

    [Fact]
    public void Hermite_CubicIsReproducedExactly()
    {
        // f = x^3 - 2x + 1, f' = 3x^2 - 2 at 0 and 2
        var poly = Interpolation.HermiteInterpolation(R(0, 2), R(1, 5), R(-2, 10));

        Assert.Equal(R(1, -2, 0, 1), poly.Coefficients);
        Assert.Equal(new Rational(1, 8), EvalAt(poly, new Rational(1, 2)));   // 1/8 - 1 + 1
    }

    [Fact]
    public void Hermite_MatchesValuesAndDerivativesAtThreeNodes()
    {
        var xs = R(0, 1, 3);
        var ys = R(1, -2, 4);
        var ds = R(2, 0, -1);
        var poly = Interpolation.HermiteInterpolation(xs, ys, ds);
        var derivative = AxiomSharp.Calculus.DifferentialCalculus.Differentiate(poly.Polynomial, new VariableExpression("x"));

        for (int i = 0; i < xs.Length; i++)
        {
            Assert.Equal(ys[i], EvalAt(poly, xs[i]));
            Assert.Equal(ds[i], derivative.Evaluate(At(xs[i])));
        }
    }

    [Fact]
    public void NaturalSpline_IsTwiceContinuouslyDifferentiable()
    {
        var xs = R(0, 1, 3, 4, 7);
        var ys = R(0, 2, 1, 5, -3);
        var spline = Interpolation.CubicSpline.NaturalSpline(xs, ys);

        for (int i = 0; i < spline.Segments.Length - 1; i++)
        {
            var l = spline.Segments[i];
            var r = spline.Segments[i + 1];
            var h = l.XEnd - l.XStart;
            Assert.Equal(r.A, l.A + h * (l.B + h * (l.C + h * l.D)));
            Assert.Equal(r.B, l.B + h * (2 * l.C + 3 * l.D * h));
            Assert.Equal(2 * r.C, 2 * l.C + 6 * l.D * h);
        }
        Assert.Equal(Rational.Zero, Interpolation.CubicSpline.EvaluateDerivative(spline, 0, 2));
        Assert.Equal(Rational.Zero, Interpolation.CubicSpline.EvaluateDerivative(spline, 7, 2));
    }

    [Fact]
    public void NaturalSpline_KnownThreePointSolution()
    {
        // (0,0), (1,1), (2,0): 4 c1 = 3 (-1 - 1) = -6, c1 = -3/2; b0 = 1 + 1/2 = 3/2, d0 = -1/2
        var spline = Interpolation.CubicSpline.NaturalSpline(R(0, 1, 2), R(0, 1, 0));

        Assert.Equal(new Rational(-3, 2), spline.Segments[1].C);
        Assert.Equal(new Rational(3, 2), spline.Segments[0].B);
        Assert.Equal(new Rational(-1, 2), spline.Segments[0].D);
        Assert.Equal(new Rational(11, 16), Interpolation.CubicSpline.Evaluate(spline, new Rational(1, 2)));   // 3/4 - 1/16
    }

    [Fact]
    public void ClampedSpline_ReproducesCubicExactly()
    {
        // y = x^3 - x, y'(0) = -1, y'(4) = 47
        var xs = R(0, 1, 3, 4);
        var ys = xs.Select(v => v * v * v - v).ToArray();
        var spline = Interpolation.CubicSpline.ClampedSpline(xs, ys, -1, 47);

        Assert.Equal(SplineBoundary.Clamped, spline.BoundaryCondition);
        foreach (var t in new[] { new Rational(1, 2), new Rational(2), new Rational(7, 2) })
        {
            Assert.Equal(t * t * t - t, Interpolation.CubicSpline.Evaluate(spline, t));
        }
    }

    [Fact]
    public void Spline_Extrapolation_IsContinuousAndTangent()
    {
        var spline = Interpolation.CubicSpline.NaturalSpline(R(0, 1, 2, 3), R(0, 1, 0, 1));
        var yEnd = Interpolation.CubicSpline.Evaluate(spline, 3);
        var slope = Interpolation.CubicSpline.EvaluateDerivative(spline, 3);

        Assert.Equal(Rational.One, yEnd);
        Assert.Equal(yEnd + slope * 2, Interpolation.CubicSpline.Evaluate(spline, 5));
        Assert.Equal(spline.Segments[0].A + spline.Segments[0].B * (-2), Interpolation.CubicSpline.Evaluate(spline, -2));
    }

    [Fact]
    public void Spline_Integral_IsExactForLinearData()
    {
        var spline = Interpolation.CubicSpline.NaturalSpline(R(0, 1, 2, 3), R(1, 3, 5, 7));   // y = 2x + 1

        Assert.Equal(new Rational(12), Interpolation.CubicSpline.Integrate(spline, 0, 3));
    }

    [Fact]
    public void Spline_RejectsUnsortedNodes()
    {
        Assert.Throws<ArgumentException>(() => Interpolation.CubicSpline.NaturalSpline(R(0, 2, 1), R(0, 1, 2)));
    }

    [Fact]
    public void AdvancedCubicSplines_IsARealCubicSpline()
    {
        var pieces = AdvancedNumericalMethods.Interpolation.CubicSplines(R(0, 1, 2, 3), R(0, 1, 0, 3));
        var x = new VariableExpression("x");

        Assert.Equal(3, pieces.Length);
        Assert.Equal(Rational.One, pieces[1].Evaluate(At(1)));
        Assert.Equal(Rational.Zero, pieces[1].Evaluate(At(2)));
        Assert.NotEqual(new Rational(1, 2), pieces[1].Evaluate(At(new Rational(3, 2))));   // not linear
        var d0 = AxiomSharp.Calculus.DifferentialCalculus.Differentiate(pieces[0], x).Evaluate(At(1));
        var d1 = AxiomSharp.Calculus.DifferentialCalculus.Differentiate(pieces[1], x).Evaluate(At(1));
        Assert.Equal(d0, d1);
    }

    [Fact]
    public void PadeApproximation_ExponentialTwoTwo_IsTheKnownApproximant()
    {
        // exp(x) series; [2/2] Pade = (1 + x/2 + x^2/12)/(1 - x/2 + x^2/12)
        var c = new[] { Rational.One, Rational.One, new Rational(1, 2), new Rational(1, 6), new Rational(1, 24) };
        var (p, q) = Interpolation.PadeCoefficients(c, 2, 2);

        Assert.Equal(new[] { Rational.One, new Rational(1, 2), new Rational(1, 12) }, p);
        Assert.Equal(new[] { Rational.One, new Rational(-1, 2), new Rational(1, 12) }, q);
        var expr = Interpolation.PadeApproximation(c, 2, 2);
        Assert.Equal(new Rational(19, 7), expr.Evaluate(At(1)));   // (19/12)/(7/12)
    }

    [Fact]
    public void PadeApproximation_GeometricSeries_RecoversPole()
    {
        var (p, q) = Interpolation.PadeCoefficients(R(1, 1, 1, 1), 0, 1);

        Assert.Equal(R(1), p);
        Assert.Equal(R(1, -1), q);
    }

    [Fact]
    public void PadeApproximation_SingularSystem_Throws()
    {
        Assert.Throws<InvalidOperationException>(() => Interpolation.PadeCoefficients([Rational.One, Rational.Zero, Rational.Zero], 1, 1));
    }

    [Fact]
    public void Steps_NaturalSpline_ReportsSystemAndPieces()
    {
        var solution = Steps.Capture(() => Interpolation.CubicSpline.NaturalSpline(R(0, 1, 2, 3), R(0, 1, 0, 1)));

        Assert.Contains(solution.Steps, s => s.Description.StartsWith("Continuity of"));
        Assert.Equal(3, solution.Steps.Count(s => s.Description.StartsWith("Piece")));
    }

    [Fact]
    public void Steps_Newton_ListsDividedDifferences()
    {
        var solution = Steps.Capture(() => Interpolation.NewtonInterpolation(R(1, 2, 4), R(1, 3, 3)));

        Assert.Contains(solution.Steps, s => s.Formula != null && s.Formula.Contains("-\\frac{2}{3}"));
    }
}
