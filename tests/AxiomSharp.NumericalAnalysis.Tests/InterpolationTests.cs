using AxiomSharp.Core.NumberSystems;
using AxiomSharp.NumericalAnalysis;

namespace AxiomSharp.NumericalAnalysis.Tests;

// Adapted to the real API: Rational[] inputs, InterpolationResult.Polynomial (an Expression in variable "x"),
// Interpolation.CubicSpline.NaturalSpline / Evaluate.
public class InterpolationTests
{
    private static Rational EvalAt(Interpolation.InterpolationResult r, Rational x)
        => r.Polynomial.Evaluate(new Dictionary<string, Rational> { ["x"] = x });

    private static Rational[] R(params long[] v) => v.Select(i => new Rational(i)).ToArray();

    [Fact]
    public void LagrangeInterpolation_LinearPoints_ReturnsExactLine()
    {
        // Points on line y = 2x + 1
        var poly = Interpolation.LagrangeInterpolation(R(0, 1, 2), R(1, 3, 5));

        // y(1.5) = 4
        Assert.Equal(new Rational(4), EvalAt(poly, new Rational(3, 2)));
    }

    [Fact]
    public void LagrangeInterpolation_QuadraticPoints_ReturnsExactParabola()
    {
        // Points on parabola y = x^2
        var poly = Interpolation.LagrangeInterpolation(R(0, 1, 2, 3), R(0, 1, 4, 9));

        // y(2.5) = 6.25
        Assert.Equal(new Rational(25, 4), EvalAt(poly, new Rational(5, 2)));
    }

    [Fact]
    public void NewtonInterpolation_LinearPoints_MatchesLagrange()
    {
        var xs = R(1, 2, 3);
        var ys = R(2, 4, 6);

        var lagrange = Interpolation.LagrangeInterpolation(xs, ys);
        var newton = Interpolation.NewtonInterpolation(xs, ys);

        var testX = new Rational(5, 2);
        Assert.Equal(EvalAt(lagrange, testX), EvalAt(newton, testX));
        Assert.Equal(new Rational(5), EvalAt(newton, testX)); // y = 2x
    }

    [Fact]
    public void HermiteInterpolation_WithDerivatives_InterpolatesCorrectly()
    {
        // f(0)=0, f(1)=1, f'(0)=1, f'(1)=2
        var poly = Interpolation.HermiteInterpolation(R(0, 1), R(0, 1), R(1, 2));

        Assert.Equal(Rational.Zero, EvalAt(poly, Rational.Zero));
        Assert.Equal(Rational.One, EvalAt(poly, Rational.One));
        // Cubic Hermite basis at t = 1/2: h00 = 1/2, h10 = 1/8, h01 = 1/2, h11 = -1/8
        // p(1/2) = 0 + 1/8 * 1 + 1/2 * 1 - 1/8 * 2 = 3/8
        Assert.Equal(new Rational(3, 8), EvalAt(poly, new Rational(1, 2)));
    }

    [Fact]
    public void CubicSplineInterpolation_SmoothCurve_InterpolatesCorrectly()
    {
        var xs = R(0, 1, 2, 3);
        var ys = R(0, 1, 0, 1);

        var spline = Interpolation.CubicSpline.NaturalSpline(xs, ys);

        Assert.Equal(SplineBoundary.Natural, spline.BoundaryCondition);
        // Spline passes through the given points
        for (int i = 0; i < xs.Length; i++)
        {
            Assert.Equal(ys[i], Interpolation.CubicSpline.Evaluate(spline, xs[i]));
        }
    }

    [Fact]
    public void CubicSplineInterpolation_NaturalBoundary_SecondDerivativeZeroAtEnds()
    {
        var spline = Interpolation.CubicSpline.NaturalSpline(R(0, 1, 2, 3), R(0, 1, 0, 1));

        // Segment form a + b dx + c dx^2 + d dx^3: S'' = 2c at the left end, 2c + 6 d h at the right end
        Assert.Equal(Rational.Zero, spline.Segments[0].C);
        var last = spline.Segments[^1];
        Assert.Equal(Rational.Zero, last.C + new Rational(3) * last.D * (last.XEnd - last.XStart));
    }

    [Fact]
    public void InverseInterpolation_FindsXForGivenY()
    {
        // No dedicated API: inverse interpolation = Lagrange interpolation with the roles of x and y swapped.
        // Original function y = x^2 sampled at x = 0..3; find x for y = 4 (x = 2).
        var inverse = Interpolation.LagrangeInterpolation(R(0, 1, 4, 9), R(0, 1, 2, 3));

        Assert.Equal(new Rational(2), EvalAt(inverse, new Rational(4)));
    }

    [Fact]
    public void DividedDifferences_CalculatesCorrectly()
    {
        // Newton coefficients are the divided differences f[x0], f[x0,x1], f[x0,x1,x2]
        var result = Interpolation.NewtonInterpolation(R(1, 2, 4), R(1, 3, 3));

        // f[x0] = 1; f[x0,x1] = (3-1)/(2-1) = 2; f[x1,x2] = 0; f[x0,x1,x2] = (0-2)/(4-1) = -2/3
        Assert.Equal(new[] { new Rational(1), new Rational(2), new Rational(-2, 3) }, result.Coefficients);
    }

}
