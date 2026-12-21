using System.Numerics;
using AxiomSharp.Calculus;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Calculus.Tests;

public class MultivariableExtremaTests
{
    private static readonly Expression x = Expression.Variable("x");
    private static readonly Expression y = Expression.Variable("y");
    private static readonly Expression z = Expression.Variable("z");
    private static readonly Rational Tol = new(1, BigInteger.Pow(10, 25));

    private static Rational[] At(StationaryPoint p) => p.Coordinates.Select(c => c.RationalValue!.Value).ToArray();

    [Fact]
    public void Minimum_and_saddle_from_the_Hessian()
    {
        // f = x³ - 3x + y²: ∇f = (3x² - 3, 2y) = 0 at (±1, 0); H = diag(6x, 2)
        var r = MultivariableExtrema.CriticalPoints(x * x * x - 3 * x + y * y, x, y);
        Assert.True(r.IsComplete);
        Assert.Equal(2, r.Points.Count);
        // (-1, 0): D1 = -6, det = -12 ≠ 0 → indefinite
        Assert.Equal(new Rational[] { -1, 0 }, At(r.Points[0]));
        Assert.Equal(CriticalPointType.SaddlePoint, r.Points[0].Type);
        // (1, 0): D1 = 6 > 0, D2 = 12 > 0 → minimum f = 1 - 3 = -2
        Assert.Equal(CriticalPointType.LocalMinimum, r.Points[1].Type);
        Assert.Equal(new Rational(-2), r.Points[1].Value.RationalValue);
    }

    [Fact]
    public void Case_split_finds_all_four_points()
    {
        // f = xy - x²y - xy² = xy(1 - x - y): f_x = y(1 - 2x - y), f_y = x(1 - x - 2y)
        // points (0,0), (0,1), (1,0) (saddles, f_xy = ±1 with f_xx f_yy = 0) and (1/3, 1/3) (maximum, f = 1/27)
        var r = MultivariableExtrema.CriticalPoints(x * y - x * x * y - x * y * y, x, y);
        Assert.True(r.IsComplete);
        Assert.Equal(4, r.Points.Count);
        var max = Assert.Single(r.Points, p => p.Type == CriticalPointType.LocalMaximum);
        Assert.Equal(new Rational[] { new(1, 3), new(1, 3) }, At(max));
        Assert.Equal(new Rational(1, 27), max.Value.RationalValue);
        Assert.Equal(3, r.Points.Count(p => p.Type == CriticalPointType.SaddlePoint));
    }

    [Fact]
    public void Irrational_stationary_points_are_exact_surds()
    {
        // f = x⁴ - 4x² + y²: f_x = 4x(x² - 2) → x ∈ {0, ±√2}; minima f(±√2, 0) = 4 - 8 = -4; saddle at the origin
        var r = MultivariableExtrema.CriticalPoints(Expression.Pow(x, 4) - 4 * x * x + y * y, x, y);
        Assert.Equal(3, r.Points.Count);
        Assert.Equal("-\\sqrt{2}", r.Points[0].Coordinates[0].ToLatex());
        Assert.Equal(CriticalPointType.LocalMinimum, r.Points[0].Type);
        Assert.Equal(new Rational(-4), r.Points[0].Value.RationalValue);
        Assert.Equal(CriticalPointType.SaddlePoint, r.Points[1].Type);
    }

    [Fact]
    public void Semidefinite_Hessian_is_undecided()
    {
        // x² + y⁴: H(0,0) = diag(2, 0), positive semidefinite → the second-order test does not decide
        var r = MultivariableExtrema.CriticalPoints(x * x + Expression.Pow(y, 4), x, y);
        Assert.Equal(CriticalPointType.Inconclusive, Assert.Single(r.Points).Type);
        // x² - y² + y⁴... at the origin H = diag(2, -2): indefinite
        var s = MultivariableExtrema.CriticalPoints(x * x - y * y + Expression.Pow(x, 4), x, y);
        Assert.Equal(CriticalPointType.SaddlePoint, Assert.Single(s.Points).Type);
        // det H = 0 but diagonal entries of opposite sign: H = diag(2, -2, 0) for x² - y² + z⁴ → saddle
        var t = MultivariableExtrema.CriticalPoints(x * x - y * y + Expression.Pow(z, 4), x, y, z);
        Assert.Equal(CriticalPointType.SaddlePoint, Assert.Single(t.Points).Type);
    }

    [Fact]
    public void Three_variables_by_linear_elimination()
    {
        // f = x² + y² + z² - xy + x - 2z: ∇f = (2x - y + 1, 2y - x, 2z - 2) = 0 ⇒ z = 1, x = 2y, 3y + 1 = 0
        // point (-2/3, -1/3, 1); H = [[2,-1,0],[-1,2,0],[0,0,2]], minors 2, 3, 6 > 0 → minimum f = -4/3
        var r = MultivariableExtrema.CriticalPoints(x * x + y * y + z * z - x * y + x - 2 * z, x, y, z);
        var p = Assert.Single(r.Points);
        Assert.Equal(new Rational[] { new(-2, 3), new(-1, 3), 1 }, At(p));
        Assert.Equal(CriticalPointType.LocalMinimum, p.Type);
        Assert.Equal(new Rational(-4, 3), p.Value.RationalValue);
        // MultivariableFunction uses the exact solver as well
        var cp = Assert.Single(new MultivariableFunction(x * x + y * y + z * z - x * y + x - 2 * z, "x", "y", "z").FindCriticalPoints());
        Assert.Equal(new Rational[] { new(-2, 3), new(-1, 3), 1 }, cp.Position);
    }

    [Fact]
    public void Lagrange_with_bordered_Hessian()
    {
        // max xy under x + y = 10: y - λ = 0, x - λ = 0 ⇒ (5, 5), λ = 5;
        // bordered H = [[0,1,1],[1,0,1],[1,1,0]], det = 2 > 0 ⇒ maximum (m = 1, (-1)^(3-1) D3 > 0)
        var r = MultivariableExtrema.Lagrange(x * y, [x, y], x + y - 10);
        var p = Assert.Single(r.Points);
        Assert.Equal(new Rational[] { 5, 5 }, At(p));
        Assert.Equal(new Rational(5), p.Multipliers[0].RationalValue);
        Assert.Equal(CriticalPointType.LocalMaximum, p.Type);

        // x + y on the circle x² + y² = 2: 1 = 2λx = 2λy ⇒ x = y = ±1, λ = ±1/2; det B = 16λ
        var c = MultivariableExtrema.Lagrange(x + y, [x, y], x * x + y * y - 2);
        Assert.Equal(2, c.Points.Count);
        Assert.Equal(CriticalPointType.LocalMinimum, c.Points[0].Type);   // (-1, -1), f = -2
        Assert.Equal(new Rational(-2), c.Points[0].Value.RationalValue);
        Assert.Equal(CriticalPointType.LocalMaximum, c.Points[1].Type);   // (1, 1), f = 2
        Assert.Equal(new Rational(1, 2), c.Points[1].Multipliers[0].RationalValue);
    }

    [Fact]
    public void Lagrange_with_two_constraints()
    {
        // min x² + y² + z² under x + y + z = 1 and x - y = 0: with x = y, 2x² + (1 - 2x)² is minimal at x = 1/3
        var r = MultivariableExtrema.Lagrange(x * x + y * y + z * z, [x, y, z], x + y + z - 1, x - y);
        var p = Assert.Single(r.Points);
        Assert.Equal(new Rational[] { new(1, 3), new(1, 3), new(1, 3) }, At(p));
        Assert.Equal(new Rational(1, 3), p.Value.RationalValue);
        Assert.Equal(CriticalPointType.LocalMinimum, p.Type);
    }

    [Fact]
    public void Numerical_Lagrange_solver_classifies_its_point()
    {
        // the rectangle of perimeter 20 with maximal area: a maximum, not just "an extremum"
        var result = LagrangeOptimization.ClassicalProblems.RectangleAreaOptimization(20);
        Assert.Equal(OptimizationType.LocalMaximum, result.Type);
        // a 3×3 Hessian at a saddle: x² + y² - z² at the origin
        var f = new MultivariableFunction(x * x + y * y - z * z, "x", "y", "z");
        Assert.Equal(CriticalPointType.SaddlePoint, f.Hessian().ClassifyCriticalPoint(0, 0, 0));
    }

    [Fact]
    public void Critical_points_in_a_cube_are_proved_complete()
    {
        // f = sin x + cos y: the gradient (cos x, -sin y) vanishes in [-2, 2]^2 only at (±pi/2, 0);
        // at (pi/2, 0) both sin and cos are largest (maximum), at (-pi/2, 0) sin is smallest and cos largest (saddle)
        var x = Expression.Variable("x");
        var y = Expression.Variable("y");
        var search = new MultivariableFunction(Expression.Function("sin", x) + Expression.Function("cos", y), "x", "y").FindCriticalPoints(-2, 2);
        Assert.True(search.IsComplete);
        Assert.Equal(2, search.Points.Count);
        Assert.Equal(-Math.PI / 2, search.Points[0].Position[0].ToDouble(), 12);
        Assert.Equal(CriticalPointType.SaddlePoint, search.Points[0].Type);
        Assert.Equal(Math.PI / 2, search.Points[1].Position[0].ToDouble(), 12);
        Assert.Equal(0, search.Points[1].Position[1].ToDouble(), 12);
        Assert.Equal(CriticalPointType.LocalMaximum, search.Points[1].Type);
    }
}
