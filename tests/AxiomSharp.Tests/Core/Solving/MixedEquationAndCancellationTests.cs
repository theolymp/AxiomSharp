#nullable enable

using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using Xunit;

namespace AxiomSharp.Tests.Core.Solving;

/// <summary>Mixed transcendental equations (inspection + monotonicity) and gcd cancellation in Simplify.</summary>
public class MixedEquationAndCancellationTests
{
    private static readonly Expression X = Expression.Variable("x");
    private static Expression C(long n) => Expression.Constant(new Rational(n));

    [Fact]
    public void SinXEqualsX_UniqueExactZero()
    {
        // f = sin x - x, f' = cos x - 1 in [-2, 0]: strictly decreasing, f(0) = 0
        var r = new EquationSolver().Solve(Expression.Sin(X) - X, "x");
        Assert.True(r.IsExact);
        Assert.Equal(C(0), r.Solutions.Single());
    }

    [Fact]
    public void ArctanAndCubic_UniqueExactRoot()
    {
        // f = x^3 + x + arctan(x - 1) - 2: f(1) = 1 + 1 + 0 - 2 = 0; f' = 3x^2 + 1 + 1/(1 + (x-1)^2) > 0
        var r = new EquationSolver().Solve(X * X * X + X + new FunctionExpression("arctan", X - 1) - 2, "x");
        Assert.True(r.IsExact);
        Assert.Equal(C(1), r.Solutions.Single());
    }

    [Fact]
    public void MonotoneWithoutRationalRoot_IsNumericalAndUnique()
    {
        // f = e^x + x - 2 is increasing (f' = e^x + 1 > 0); its only root 0.4428544010023885... is irrational,
        // exactly 2 - W(e^2): then e^x = e^2 / e^W(e^2) = W(e^2) = 2 - x
        var solver = new EquationSolver();
        var exact = solver.Solve(Expression.Exp(X) + X - 2, "x");
        Assert.True(exact.IsExact && exact.IsComplete);
        Assert.Contains("lambertw(", Assert.Single(exact.Solutions).ToString());
        var r = solver.Solve(Expression.Exp(X) + X - 2, "x", EquationSolver.SolutionGoal.NumericalSolution);
        Assert.False(r.IsExact);
        var root = Assert.Single(r.Solutions);
        // e^0.4428544 + 0.4428544 - 2 changes sign between 0.44285440 and 0.44285441
        var v = root.Evaluate(EvaluationContext.Empty);
        Assert.InRange(v, new Rational(4428544, 10000000), new Rational(4428545, 10000000));
    }

    [Fact]
    public void DoubleRoot_IsProvedUnique()
    {
        // e^x = x + 1: x = 0 is a double root; f'' = e^x > 0, so f has no other root
        var r = new EquationSolver().Solve(Expression.Exp(X) - X - 1, "x");
        Assert.True(r.IsExact && r.IsComplete);
        Assert.Equal(C(0), r.Solutions.Single());
    }

    [Fact]
    public void Simplify_CancelsGcd()
    {
        // (x^3 - x)/(x^2 + x) = x(x-1)(x+1) / (x(x+1)) = x - 1
        var e = ((X * X * X - X) / (X * X + X)).Simplify();
        Assert.IsNotType<DivideExpression>(e);
        foreach (var t in new Rational[] { 2, -3, new(5, 7) })
        {
            Assert.Equal(t - 1, e.Evaluate(EvaluationContext.Empty.With("x", t)));
        }
    }

    [Fact]
    public void Simplify_CancelsMultivariateGcd()
    {
        var y = Expression.Variable("y");
        var z = Expression.Variable("z");
        var ctx = EvaluationContext.Empty;
        // (x^2 - y^2)/(x - y) = (x - y)(x + y)/(x - y) = x + y
        var a = ((X * X - y * y) / (X - y)).Simplify();
        Assert.IsNotType<DivideExpression>(a);
        // (x^2 y + x y^2)/(x^2 - y^2) = xy(x + y)/((x - y)(x + y)) = xy/(x - y)
        var b = ((X * X * y + X * y * y) / (X * X - y * y)).Simplify();
        // (x z + y z + x + y)/(x^2 + 2xy + y^2) = (x + y)(z + 1)/(x + y)^2 = (z + 1)/(x + y)
        var c = ((X * z + y * z + X + y) / (X * X + 2 * X * y + y * y)).Simplify();
        // (2x^2 - 2y^2)/(4x + 4y) = (x - y)/2: constant remaining denominator divided into the numerator
        var d = ((2 * X * X - 2 * y * y) / (4 * X + 4 * y)).Simplify();
        Assert.IsNotType<DivideExpression>(d);
        foreach (var (xv, yv, zv) in new (Rational, Rational, Rational)[] { (3, 1, 2), (new(1, 2), -5, 7), (-4, new(2, 3), new(-1, 3)) })
        {
            var at = ctx.With("x", xv).With("y", yv).With("z", zv);
            Assert.Equal(xv + yv, a.Evaluate(at));
            Assert.Equal(xv * yv / (xv - yv), b.Evaluate(at));
            Assert.Equal((zv + 1) / (xv + yv), c.Evaluate(at));
            Assert.Equal((xv - yv) / 2, d.Evaluate(at));
        }
        // coprime quotients stay unchanged
        Assert.IsType<DivideExpression>(((X + y) / (X - y)).Simplify());
        Assert.IsType<DivideExpression>(((X * X + y * y) / (X * y + 1)).Simplify());
    }

    [Fact]
    public void Cancellation_DoesNotCreateExtraneousRoots()
    {
        // (x^2 - 1)/(x - 1) = 2 would give x + 1 = 2, x = 1 after cancelling, but x = 1 is a pole: no solution
        var r = new EquationSolver().Solve((X * X - 1) / (X - 1) - 2, "x");
        Assert.DoesNotContain(C(1), r.Solutions);
        // (x^2 - 1)/(x - 1) = 3: x = 2
        var s = new EquationSolver().Solve((X * X - 1) / (X - 1) - 3, "x");
        Assert.Equal(C(2), s.Solutions.Single());
    }
}
