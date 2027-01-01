#nullable enable

using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using Xunit;

namespace AxiomSharp.Tests.Core.Solving;

/// <summary>
/// Equations with one radical or two different radicals, also in a substituted function $u = f(x)$. Every reported root is
/// substituted into the original equation; candidates that raising to powers adds are expected to be discarded.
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
        Assert.Equal(SolutionMethod.RadicalEquation, result.Method);
    }

    [Fact]
    public void TwoSquareRoots()
    {
        // sqrt(x + 5) = 1 + sqrt x: x + 5 = 1 + 2 sqrt x + x, so sqrt x = 2 and x = 4 (3 - 2 = 1)
        Check(Fn.Sqrt(X + 5) - Fn.Sqrt(X) - 1, new Rational(4));

        // 2x + 3 = (5 - sqrt(x + 1))^2 gives (x - 23)^2 = 100 (x + 1), x^2 - 146x + 429 = 0: x = 3 (3 + 2 = 5) or
        // x = 143, where 17 + 12 = 29 is not 5
        Check(Fn.Sqrt(2 * X + 3) + Fn.Sqrt(X + 1) - 5, new Rational(3));

        // the same with 4 on the right: (x - 14)^2 = 64 (x + 1), x = 46 -+ 8 sqrt 31; x - 14 = -8 sqrt(x + 1) needs x <= 14
        Check(Fn.Sqrt(2 * X + 3) + Fn.Sqrt(X + 1) - 4, new Rational(46) - new Rational(8) * RationalMath.Sqrt(new Rational(31), 40));

        // 10 + 2 sqrt(25 - x^2) = 16 gives x^2 = 16, both signs: 1 + 3 = 4
        Check(Fn.Sqrt(5 - X) + Fn.Sqrt(5 + X) - 4, new Rational(-4), new Rational(4));

        // radical in a denominator: sqrt(x + 5) sqrt x = 6 gives x^2 + 5x - 36 = 0, x = 4 or -9 (sqrt of -9 is not real)
        Check(Fn.Sqrt(X + 5) - 6 / Fn.Sqrt(X), new Rational(4));
    }

    [Fact]
    public void SquareRootAndCubeRoot()
    {
        // cbrt(x + 4) = 4 - sqrt x gives (11x + 60)^2 = x (x + 48)^2, that is (x - 4)(x^2 - 21x + 900) = 0: only x = 4
        Check(Fn.Sqrt(X) + Expression.Pow(X + 4, new Rational(1, 3)) - 4, new Rational(4));
    }

    [Fact]
    public void TwoCubeRoots()
    {
        // a - b = 1 with a^3 - b^3 = 7 gives 3ab = 6, so x (x + 7) = 8: x = 1 (2 - 1) or x = -8 (-1 + 2)
        Check(Expression.Pow(X + 7, new Rational(1, 3)) - Expression.Pow(X, new Rational(1, 3)) - 1, new Rational(-8), Rational.One);
    }

    [Theory]
    [InlineData(2)]     // sqrt(x + 1) = sqrt x + 2 gives sqrt x = -3/4: the candidate 9/16 is extraneous
    [InlineData(-2)]    // sqrt(x + 1) = sqrt x - 2 gives sqrt x = 5/4, x = 25/16, but sqrt(41/16) is not -3/4
    public void TwoRadicalsWithoutARealSolution(int difference)
    {
        var result = new EquationSolver().Solve(Fn.Sqrt(X + 1) - Fn.Sqrt(X) - difference, "x");
        Assert.Empty(result.Solutions);
        Assert.True(result.IsExact);
        Assert.Equal(SolutionMethod.RadicalEquation, result.Method);
    }

    [Fact]
    public void TwoRadicalsInASubstitutedExponential()
    {
        // t = e^x: sqrt(t + 5) - sqrt t = 1 gives t = 4, so x = ln 4
        Check(Fn.Sqrt(Fn.Exp(X) + 5) - Fn.Sqrt(Fn.Exp(X)) - 1, RationalMath.Ln(new Rational(4), 40));
    }

    [Fact]
    public void TwoRadicalsWithRootsOfHigherDegree()
    {
        // Squaring sqrt(x^2 + 1) = 2 + sqrt x twice gives (x^2 - x - 3)^2 = 16 x, irreducible over Q. That quartic has
        // two real roots, near 0.65 and 3.66; at the smaller one the equation reads 1.19 - 0.81 - 2, so only the larger one solves it.
        // The solution is bracketed by the sign of the equation itself, independently of the solver.
        CheckBracketed(Fn.Sqrt(X * X + 1) - Fn.Sqrt(X) - 2, new Rational(3), new Rational(4));

        // increasing left side: sqrt 2 + 3^(1/6) < 3 < 2 + 5^(1/6), so there is exactly one root, between 2 and 4
        CheckBracketed(Fn.Sqrt(X) + Expression.Pow(X + 1, new Rational(1, 6)) - 3, new Rational(2), new Rational(4));
    }

    private static void CheckBracketed(Expression f, Rational low, Rational high)
    {
        Assert.True(f.Evaluate(Ctx.With("x", low)) < 0 && f.Evaluate(Ctx.With("x", high)) > 0);
        var result = new EquationSolver().Solve(f, "x");
        Assert.Equal(SolutionMethod.RadicalEquation, result.Method);
        Assert.True(result.IsExact);
        var value = Assert.Single(result.Solutions).Evaluate(Ctx);
        Assert.True(low < value && value < high);
        Assert.True(Rational.Abs(f.Evaluate(Ctx.With("x", value))) < Tol);
    }

    [Fact]
    public void TwoRadicalsWithAParameterAreNotEliminated()
    {
        var result = new EquationSolver().Solve(Fn.Sqrt(X + Expression.Variable("a")) - Fn.Sqrt(X) - 1, "x");
        Assert.NotEqual(SolutionMethod.RadicalEquation, result.Method);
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
