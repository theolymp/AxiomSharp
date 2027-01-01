#nullable enable

using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using Xunit;

namespace AxiomSharp.Tests.Core.Solving;

/// <summary>
/// Angles that differ by constants, solved with the addition theorems. Every family member for k = -8..8 is substituted
/// into the original equation, and the members in $[0, 2\pi)$ are exactly the values derived in the comment.
/// </summary>
public class AdditionTheoremTests
{
    private static readonly Expression X = Expression.Variable("x");
    private static readonly EvaluationContext Ctx = EvaluationContext.Empty.WithDigits(40);
    private static readonly Rational Tol = new(1, 1_000_000_000_000_000_000L);

    private static Rational Pi => RationalMath.Pi(40);

    private static void Check(Expression f, params Rational[] inPeriod)
    {
        var result = new EquationSolver().Solve(f, "x");
        Assert.True(result.IsExact, $"{f}: {result.Method}");
        var members = new List<Rational>();
        foreach (var s in result.Solutions)
        {
            for (int k = -8; k <= 8; k++)
            {
                var at = s.Evaluate(Ctx.With("k", new Rational(k)));
                Assert.True(Rational.Abs(f.Evaluate(Ctx.With("x", at))) < Tol, $"{s} (k = {k}) does not solve {f} = 0");
                if (at > -Tol && at < 2 * Pi - Tol && members.All(m => Rational.Abs(m - at) > Tol))
                {
                    members.Add(at);
                }
            }
        }

        members.Sort();
        Assert.True(members.Count == inPeriod.Length,
            $"{f}: [{string.Join(", ", members.Select(v => v.ToDouble()))}] from {string.Join(" | ", result.Solutions)}");
        foreach (var (value, want) in members.Zip(inPeriod.Order()))
        {
            Assert.True(Rational.Abs(value - want) < Tol, $"{f}: {value.ToDouble()} instead of {want.ToDouble()}");
        }
    }

    [Fact]
    public void ShiftByANumber()
    {
        // sin(x + 1) = sin(pi/2 - x) => x + 1 = pi/2 - x + 2k pi => x = pi/4 - 1/2 + k pi
        Check(Fn.Sin(X + 1) - Fn.Cos(X), Pi / 4 - new Rational(1, 2), 5 * Pi / 4 - new Rational(1, 2));
    }

    [Fact]
    public void ShiftByAMultipleOfPi()
    {
        // sin(x + pi/3) = sin x => x + pi/3 = pi - x + 2k pi => x = pi/3 + k pi
        Check(Fn.Sin(X + Expression.Pi / 3) - Fn.Sin(X), Pi / 3, 4 * Pi / 3);

        // cos(x + pi/2) = -sin x, so -sin x = sin x => x = k pi
        Check(Fn.Cos(X + Expression.Pi / 2) - Fn.Sin(X), Rational.Zero, Pi);

        // cos(x + pi/4) = cos(x - pi/4) => sin x sin(pi/4) = 0 => x = k pi
        Check(Fn.Cos(X + Expression.Pi / 4) - Fn.Cos(X - Expression.Pi / 4), Rational.Zero, Pi);
    }

    [Fact]
    public void OnlyOneFunctionRemains()
    {
        // cos(x + 1) + cos(x - 1) = 2 cos 1 cos x = 0 => x = pi/2 + k pi
        Check(Fn.Cos(X + 1) + Fn.Cos(X - 1), Pi / 2, 3 * Pi / 2);

        // sin(x + 1) + sin(x - 1) = 2 cos 1 sin x = cos 1 => sin x = 1/2
        Check(Fn.Sin(X + 1) + Fn.Sin(X - 1) - Fn.Cos(1), Pi / 6, 5 * Pi / 6);
    }

    [Fact]
    public void MultipleAnglesWithShifts()
    {
        // sin(2x + 1) = sin(2x) => 2x + 1 = pi - 2x + 2k pi => x = (pi - 1)/4 + k pi/2
        var a = (Pi - 1) / 4;
        Check(Fn.Sin(2 * X + 1) - Fn.Sin(2 * X), a, a + Pi / 2, a + Pi, a + 3 * Pi / 2);
    }

    [Fact]
    public void ProductsOfShiftedFunctions()
    {
        // sin x sin(x + pi/2) = sin x cos x = sin(2x)/2 = 1/4 => 2x in {pi/6, 5 pi/6} + 2k pi
        Check(Fn.Sin(X) * Fn.Sin(X + Expression.Pi / 2) - Expression.Constant(new Rational(1, 4)),
            Pi / 12, 5 * Pi / 12, 13 * Pi / 12, 17 * Pi / 12);
    }

    [Fact]
    public void TangentsOfShiftedAnglesNeverAgree()
    {
        // tan(x + 1) = tan x would need 1 = k pi
        Assert.Empty(new EquationSolver().Solve(Fn.Tan(X + 1) - Fn.Tan(X), "x").Solutions);
        Assert.StartsWith("Inverse function", new EquationSolver().Solve(Fn.Tan(X + 1) - Fn.Tan(X), "x").Description);
    }

    [Fact]
    public void AnIdentityIsReportedAsIdentity()
    {
        // sin(x + pi/2) = cos x for every x
        Assert.Equal(SolutionMethod.Identity, new EquationSolver().Solve(Fn.Sin(X + Expression.Pi / 2) - Fn.Cos(X), "x").Method);
    }

    [Fact]
    public void StepsShowTheAdditionTheorem()
    {
        var steps = Steps.Capture(() => new EquationSolver().Solve(Fn.Sin(X + 1) - Fn.Cos(X), "x")).Steps;
        Assert.Contains(steps, s => s.Description.StartsWith("Addition theorem", StringComparison.Ordinal));
    }
}
