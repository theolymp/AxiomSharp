#nullable enable

using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using Xunit;

namespace AxiomSharp.Tests.Core.Solving;

/// <summary>
/// Equations that are polynomial (or rational) in one function of the variable only after a power or trigonometric identity.
/// Every root is compared with the value derived in the comment and substituted back into the original equation.
/// </summary>
public class SubstitutedEquationTests
{
    private static readonly Expression X = Expression.Variable("x");
    private static readonly EvaluationContext Ctx = EvaluationContext.Empty.WithDigits(40);
    private static readonly Rational Tol = new(1, 1_000_000_000_000_000_000L);

    private static Expression Power(int a, Expression x) => Expression.Pow(a, x);

    private static Rational Ln(Rational x) => RationalMath.Ln(x, 40);

    // the solutions of f = 0 at k = 0 are exactly 'expected', and f vanishes at every member k = -2..2
    private static EquationSolver.SolutionResult Check(Expression f, params Rational[] expected)
    {
        var result = new EquationSolver().Solve(f, "x");
        Assert.True(result.IsExact);
        Assert.Equal(expected.Length, result.Solutions.Length);
        var values = result.Solutions.Select(s => s.Evaluate(Ctx.With("k", Rational.Zero))).Order().ToList();
        foreach (var (value, want) in values.Zip(expected.Order()))
        {
            Assert.True(Rational.Abs(value - want) < Tol, $"{f}: {value.ToDouble()} instead of {want.ToDouble()}");
        }

        foreach (var s in result.Solutions)
        {
            for (int k = -2; k <= 2; k++)
            {
                var at = s.Evaluate(Ctx.With("k", new Rational(k)));
                Assert.True(Rational.Abs(f.Evaluate(Ctx.With("x", at))) < Tol, $"{s} (k = {k}) does not solve {f} = 0");
            }
        }

        return result;
    }

    [Fact]
    public void PowersOfTheNaturalExponential()
    {
        // t = e^x: t^2 - 3t + 2 = 0 => t in {1, 2} => x in {0, ln 2}
        Check(Fn.Exp(2 * X) - 3 * Fn.Exp(X) + 2, Rational.Zero, Ln(2));

        // t + 1/t - 2 = 0 => (t - 1)^2 = 0 => x = 0
        Check(Fn.Exp(X) + Fn.Exp(-X) - 2, Rational.Zero);

        // t - 4/t - 3 = 0 => t in {4, -1}; e^x > 0 leaves x = ln 4
        Check(Fn.Exp(X) - 4 * Fn.Exp(-X) - 3, Ln(4));

        // t^2 + 3t + 2 = 0 has only negative roots
        Assert.Empty(new EquationSolver().Solve(Fn.Exp(2 * X) + 3 * Fn.Exp(X) + 2, "x").Solutions);
    }

    [Fact]
    public void PowersOfOneRationalBaseGiveRationalRoots()
    {
        // t = 2^x, 4^x = t^2: t^2 - 3t + 2 = 0 => t in {1, 2} => x in {0, 1}
        var result = Check(Power(4, X) - 3 * Power(2, X) + 2, Rational.Zero, Rational.One);
        Assert.All(result.Solutions, s => Assert.IsType<ConstantExpression>(s));

        // 2^(2x+1) = 2 t^2: 2t^2 - 5t + 2 = 0 => t in {1/2, 2} => x in {-1, 1}
        Check(Power(2, 2 * X + 1) - 5 * Power(2, X) + 2, -Rational.One, Rational.One);

        // t = 3^x: t^2 - 4t + 3 = 0 => x in {0, 1}
        Check(Power(9, X) - 4 * Power(3, X) + 3, Rational.Zero, Rational.One);

        // (1/2)^x = 1/t: t + 1/t = 5/2 => t in {2, 1/2} => x = ±1
        Check(Expression.Pow(new Rational(1, 2), X) + Power(2, X) - new Rational(5, 2), -Rational.One, Rational.One);
    }

    [Fact]
    public void PythagoreanIdentity()
    {
        var sin = Fn.Sin(X);
        var cos = Fn.Cos(X);
        var pi = RationalMath.Pi(40);

        // 1 - s^2 + s - 1 = s (1 - s) = 0: sin x = 0 => x = 2k pi or pi + 2k pi; sin x = 1 => x = pi/2 + 2k pi
        var result = Check(cos * cos + sin - 1, Rational.Zero, pi / 2, pi);
        Assert.Contains("k", result.Conditions!.Keys);

        // 2 (1 - c^2) + 3c - 3 = -(2c - 1)(c - 1): cos x = 1 => x = 2k pi; cos x = 1/2 => x = ±pi/3 + 2k pi
        Check(2 * sin * sin + 3 * cos - 3, -pi / 3, Rational.Zero, pi / 3);
    }

    [Fact]
    public void TangentAndReciprocalCosine()
    {
        var pi = RationalMath.Pi(40);
        var cos = Fn.Cos(X);
        var tan = Fn.Tan(X);

        // 1/cos^2 = 1 + t^2: t^2 - (1 + t^2) + t = t - 1 => tan x = 1 => x = pi/4 + k pi
        Check(tan * tan - 1 / (cos * cos) + tan, pi / 4);

        // 1/cos^2 x = 2 => cos x = ±sqrt(2)/2 => x = ±pi/4 + 2k pi and ±3pi/4 + 2k pi
        Check(1 / (cos * cos) - 2, -3 * pi / 4, -pi / 4, pi / 4, 3 * pi / 4);
    }

    [Fact]
    public void RootsAtPolesOfTheOriginalEquationAreDiscarded()
    {
        // (sin^2 x - 1)/(sin x - 1) = 0: t = 1 makes the denominator vanish, t = -1 => x = -pi/2 + 2k pi
        var sin = Fn.Sin(X);
        Check((sin * sin - 1) / (sin - 1), -RationalMath.Pi(40) / 2);
    }

    [Fact]
    public void ANegativeSquareIsNotReportedAsARoot()
    {
        // t = exp(x^2): 2t^2 - 3t + 1 = 0 => t = 1 or 1/2; x^2 = ln(1/2) < 0 has no real solution, so only x = 0
        var t = Fn.Exp(X * X);
        Check(2 * t * t - 3 * t + 1, Rational.Zero);
    }

    [Fact]
    public void PythagoreanIdentityIsReportedAsIdentity()
    {
        // sin^2 + cos^2 - 1 is 0 everywhere: every value solves it
        var result = new EquationSolver().Solve(Fn.Sin(X) * Fn.Sin(X) + Fn.Cos(X) * Fn.Cos(X) - 1, "x");
        Assert.Equal(SolutionMethod.Identity, result.Method);
    }

    [Fact]
    public void StepsShowTheSubstitution()
    {
        var steps = Steps.Capture(() => new EquationSolver().Solve(Power(4, X) - 3 * Power(2, X) + 2, "x")).Steps;
        Assert.Contains(steps, s => s.Description.StartsWith("Substitute t = ", StringComparison.Ordinal));
    }
}
