#nullable enable

using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using Xunit;

namespace AxiomSharp.Tests.Core.Solving;

/// <summary>
/// Periodic equations in a non-linear argument: the families are numbered so that $k \ge 0$ describes exactly the real
/// roots. The members for k = 0..6 are substituted back, and the smallest ones are compared with a derivation.
/// </summary>
public class PeriodicRangeTests
{
    private static readonly Expression X = Expression.Variable("x");
    private static readonly EvaluationContext Ctx = EvaluationContext.Empty.WithDigits(40);
    private static readonly Rational Tol = new(1, 1_000_000_000_000_000_000L);

    private static Rational Pi => RationalMath.Pi(40);

    private static Rational Sqrt(Rational x) => RationalMath.Sqrt(x, 40);

    private static List<Rational> Members(Expression f, out EquationSolver.SolutionResult result)
    {
        result = new EquationSolver().Solve(f, "x");
        Assert.True(result.IsExact, $"{f}: {result.Method}");
        Assert.Contains("k", result.Conditions!.Keys);
        Assert.Contains(result.Requirements, r => r.Condition.ToString().Contains('k'));
        var members = new List<Rational>();
        foreach (var s in result.Solutions)
        {
            for (int k = 0; k <= 6; k++)
            {
                var at = s.Evaluate(Ctx.With("k", new Rational(k)));
                Assert.True(Rational.Abs(f.Evaluate(Ctx.With("x", at))) < Tol, $"{s} (k = {k}) does not solve {f} = 0");
                members.Add(at);
            }
        }

        return members;
    }

    // the members of the solution with |x| <= bound are exactly the expected ones
    private static void Check(Expression f, Rational bound, params Rational[] expected)
    {
        var found = new List<Rational>();
        var members = Members(f, out var result);
        foreach (var m in members.Where(m => Rational.Abs(m) < bound).Order())
        {
            if (found.Count == 0 || m - found[^1] > Tol)
            {
                found.Add(m);
            }
        }

        Assert.True(found.Count == expected.Length,
            $"{f}: [{string.Join(", ", found.Select(v => v.ToDouble()))}] from {string.Join(" | ", result.Solutions)}");
        foreach (var (value, want) in found.Zip(expected.Order()))
        {
            Assert.True(Rational.Abs(value - want) < Tol, $"{f}: {value.ToDouble()} instead of {want.ToDouble()}");
        }
    }

    [Fact]
    public void SineOfASquare()
    {
        // x^2 = pi/6 + 2k pi or 5pi/6 + 2k pi, both with k >= 0; below 3: pi/6 = 0.52, 5pi/6 = 2.6, 13pi/6 = 6.8, 17pi/6 = 8.9
        var a = Sqrt(Pi / 6);
        var b = Sqrt(5 * Pi / 6);
        var c = Sqrt(13 * Pi / 6);
        Check(Fn.Sin(X * X) - new Rational(1, 2), new Rational(27, 10), -c, -b, -a, a, b, c);
    }

    [Fact]
    public void NegativeValuesStartLater()
    {
        // x^2 = -pi/6 + 2k pi needs k >= 1, x^2 = 7pi/6 + 2k pi needs k >= 0
        var a = Sqrt(7 * Pi / 6);
        var b = Sqrt(11 * Pi / 6);
        Check(Fn.Sin(X * X) + new Rational(1, 2), new Rational(5, 2), -b, -a, a, b);
    }

    [Fact]
    public void ShiftedAndNegativeSquares()
    {
        // 4 - x^2 = ±pi/3 + 2k pi: x^2 = 4 - pi/3, 4 + pi/3, 4 + 2pi - pi/3 = 9.24 and larger
        var a = Sqrt(4 - Pi / 3);
        var b = Sqrt(4 + Pi / 3);
        Check(Fn.Cos(4 - X * X) - new Rational(1, 2), 3, -b, -a, a, b);
    }

    [Fact]
    public void BothFunctionsOfASquare()
    {
        // tan x^2 = 1: x^2 = pi/4 + k pi, k >= 0; sqrt(pi/4) = 0.89, sqrt(5 pi/4) = 1.98
        var a = Sqrt(Pi / 4);
        Check(Fn.Sin(X * X) - Fn.Cos(X * X), new Rational(19, 10), -a, a);
    }

    [Fact]
    public void ArgumentWithAVertex()
    {
        // x^2 - 2x = k pi >= -1 => k >= 0: x = 1 ± sqrt(1 + k pi)
        // below 21/10: k = 0 gives 0 and 2, k = 1, 2 only the roots on the left
        Check(Fn.Sin(X * X - 2 * X), new Rational(21, 10), Rational.Zero, 2, 1 - Sqrt(1 + Pi), 1 - Sqrt(1 + 2 * Pi));
    }

    [Fact]
    public void ExponentialAndRootArguments()
    {
        // e^x = pi/2 + k pi > 0 => k >= 0
        Check(Fn.Cos(Fn.Exp(X)), 1, RationalMath.Ln(Pi / 2, 40));

        // sqrt x = k pi >= 0
        Check(Fn.Sin(Fn.Sqrt(X)), 40, Rational.Zero, Pi * Pi, 4 * Pi * Pi);
    }

    [Fact]
    public void SubstitutedEquationsKeepTheRestriction()
    {
        // t = sin x^2: 2t^2 - t = 0 => sin x^2 = 0 or 1/2; below 1.8: x = 0, sqrt(pi/6), sqrt(5 pi/6), sqrt(pi)
        var s = Fn.Sin(X * X);
        var a = Sqrt(Pi / 6);
        var b = Sqrt(5 * Pi / 6);
        var c = Sqrt(Pi);
        Check(2 * s * s - s, new Rational(9, 5), -c, -b, -a, Rational.Zero, a, b, c);
    }
}
