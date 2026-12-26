#nullable enable

using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using Xunit;

namespace AxiomSharp.Tests.Core.Solving;

/// <summary>
/// Equations with one radical, also in a substituted function $u = f(x)$. Every reported root is substituted into the
/// original equation; candidates that squaring adds are expected to be discarded.
/// </summary>
public class RadicalEquationTests
{
    private static readonly Expression X = Expression.Variable("x");
    private static readonly EvaluationContext Ctx = EvaluationContext.Empty.WithDigits(40);
    private static readonly Rational Tol = new(1, 1_000_000_000_000_000_000L);

    // the roots (at k = 0) are exactly 'expected' and f vanishes at each of them
    private static void Check(Expression f, params Rational[] expected)
    {
        var result = new EquationSolver().Solve(f, "x");
        Assert.True(result.IsExact, $"{f}: {result.Method}");
        var at = Ctx.With("k", Rational.Zero);
        var values = result.Solutions.Select(s => s.Evaluate(at)).Order().ToList();
        Assert.True(values.Count == expected.Length, $"{f}: {result.Method} [{string.Join(", ", result.Solutions)}]");
        foreach (var (value, want) in values.Zip(expected.Order()))
        {
            Assert.True(Rational.Abs(value - want) < Tol, $"{f}: {value.ToDouble()} instead of {want.ToDouble()}");
            Assert.True(Rational.Abs(f.Evaluate(at.With("x", value))) < Tol, $"{value.ToDouble()} does not solve {f} = 0");
        }
    }

    [Fact]
    public void SquareRootOfThePlainUnknown()
    {
        // x + 1 = (x - 1)^2 gives x = 0 or 3; at x = 0 the left side is 1 and the right side -1
        Check(Fn.Sqrt(X + 1) - (X - 1), new Rational(3));

        // sqrt(x + 1) = 1 - x keeps the other candidate
        Check(Fn.Sqrt(X + 1) - (1 - X), Rational.Zero);

        // 2x + 3 = x^2 gives x = -1 or 3, and sqrt(1) = -1 is false
        Check(Fn.Sqrt(2 * X + 3) - X, new Rational(3));

        // x^2 - 3 = 1 gives x = -2 or 2, both with a root equal to 1
        Check(Fn.Sqrt(X * X - 3) - 1, new Rational(-2), new Rational(2));
    }

    [Fact]
    public void IrrationalRoots()
    {
        // x + 2 = x^2 ... shifted: sqrt(x + 1) = x gives x^2 - x - 1 = 0, only the golden ratio is >= 0
        Check(Fn.Sqrt(X + 1) - X, (Rational.One + RationalMath.Sqrt(new Rational(5), 40)) / new Rational(2));
    }

    [Fact]
    public void HigherRoots()
    {
        // cube root: x + 7 = (x + 1)^3, that is x^3 + 3x^2 + 2x - 6 = (x - 1)(x^2 + 4x + 6) = 0
        Check(Expression.Pow(X + 7, new Rational(1, 3)) - (X + 1), Rational.One);

        // fourth root: 2x^2 - 1 = x^4 gives x = -1 or 1; only x = 1 has a root equal to x
        Check(Expression.Pow(2 * X * X - 1, new Rational(1, 4)) - X, Rational.One);
    }

    [Fact]
    public void RealOddRootsOfNegativeNumbers()
    {
        // x = (x/4)^3 = x^3/64 gives x = -8, 0, 8; the real cube root of -8 is -2
        Check(Expression.Pow(X, new Rational(1, 3)) - X / 4, new Rational(-8), Rational.Zero, new Rational(8));
    }

    [Fact]
    public void NoRealSolution()
    {
        // a square root is never -2 - x^2
        var result = new EquationSolver().Solve(Fn.Sqrt(X + 1) + X * X + 2, "x");
        Assert.Empty(result.Solutions);
        Assert.Equal("Radical equation", result.Method);
    }

    [Fact]
    public void RadicalInASubstitutedExponential()
    {
        // t = e^x: sqrt(t + 1) = t - 1 gives t = 3 (t = 0 is extraneous), so x = ln 3
        Check(Fn.Sqrt(Fn.Exp(X) + 1) - (Fn.Exp(X) - 1), RationalMath.Ln(new Rational(3), 40));

        // t = e^x: sqrt(t^2 + 3) = 2t gives t = 1 (t = -1 has sqrt 4 = -2), so x = 0
        Check(Fn.Sqrt(Fn.Exp(2 * X) + 3) - 2 * Fn.Exp(X), Rational.Zero);
    }

    [Fact]
    public void RadicalInASubstitutedLogarithm()
    {
        // t = ln x: sqrt(t + 7) = t + 1 gives t = 2 (t = -3 is extraneous), so x = e^2
        Check(Fn.Sqrt(Fn.Ln(X) + 7) - (Fn.Ln(X) + 1), RationalMath.Exp(new Rational(2), 40));
    }

    [Fact]
    public void RadicalInASubstitutedCosine()
    {
        // t = cos x: sqrt(t + 1) = 2t gives 4t^2 - t - 1 = 0 and t >= 0: t = (1 + sqrt 17)/8, x = +-arccos t + 2 k pi
        var f = Fn.Sqrt(Fn.Cos(X) + 1) - 2 * Fn.Cos(X);
        var result = new EquationSolver().Solve(f, "x");
        Assert.Equal(2, result.Solutions.Length);
        foreach (var s in result.Solutions)
        {
            for (int k = -2; k <= 2; k++)
            {
                var value = s.Evaluate(Ctx.With("k", new Rational(k)));
                Assert.True(Rational.Abs(f.Evaluate(Ctx.With("x", value))) < Tol, $"{s} (k = {k}) does not solve {f} = 0");
            }
        }
    }
}
