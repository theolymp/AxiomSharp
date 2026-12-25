#nullable enable

using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using Xunit;

namespace AxiomSharp.Tests.Core.Solving;

/// <summary>
/// Equations that need an angle, amplitude-phase, hyperbolic or logarithm identity. The solutions are compared as sets:
/// every member found for k = -8..8 must satisfy the original equation, and the members in $[0, 2\pi)$ must be exactly the
/// values derived in the comment.
/// </summary>
public class IdentityEquationTests
{
    private static readonly Expression X = Expression.Variable("x");
    private static readonly EvaluationContext Ctx = EvaluationContext.Empty.WithDigits(40);
    private static readonly Rational Tol = new(1, 1_000_000_000_000_000_000L);

    private static Rational Pi => RationalMath.Pi(40);

    private static EquationSolver.SolutionResult CheckAngles(Expression f, params Rational[] inPeriod)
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
            $"{f}: [{string.Join(", ", members.Select(m => m.ToDouble()))}] from {string.Join(" | ", result.Solutions)}");
        foreach (var (value, want) in members.Zip(inPeriod.Order()))
        {
            Assert.True(Rational.Abs(value - want) < Tol, $"{f}: {value.ToDouble()} instead of {want.ToDouble()}");
        }

        return result;
    }

    [Fact]
    public void DoubleAngles()
    {
        // 1 - 2s^2 + s = 0: sin x = 1 (pi/2) or sin x = -1/2 (7pi/6, 11pi/6)
        CheckAngles(Fn.Cos(2 * X) + Fn.Sin(X), Pi / 2, 7 * Pi / 6, 11 * Pi / 6);

        // cos x (2 sin x - 1) = 0: cos x = 0 (pi/2, 3pi/2) or sin x = 1/2 (pi/6, 5pi/6)
        CheckAngles(Fn.Sin(2 * X) - Fn.Cos(X), Pi / 6, Pi / 2, 5 * Pi / 6, 3 * Pi / 2);

        // 2c^2 - c - 1 = 0: cos x = 1 (0) or cos x = -1/2 (2pi/3, 4pi/3)
        CheckAngles(Fn.Cos(2 * X) - Fn.Cos(X), Rational.Zero, 2 * Pi / 3, 4 * Pi / 3);

        // sin x (2 cos x - 1) = 0: sin x = 0 (0, pi) or cos x = 1/2 (pi/3, 5pi/3)
        CheckAngles(Fn.Sin(2 * X) - Fn.Sin(X), Rational.Zero, Pi / 3, Pi, 5 * Pi / 3);
    }

    [Fact]
    public void TripleAndQuadrupleAngles()
    {
        // cos 3x + cos x = 2 cos 2x cos x: x = pi/2 + n pi or x = pi/4 + n pi/2
        CheckAngles(Fn.Cos(3 * X) + Fn.Cos(X), Pi / 4, Pi / 2, 3 * Pi / 4, 5 * Pi / 4, 3 * Pi / 2, 7 * Pi / 4);

        // sin 4x = sin 2x: sin 2x (2 cos 2x - 1) = 0: x = n pi/2, or 2x = ±pi/3 + 2n pi
        CheckAngles(Fn.Sin(4 * X) - Fn.Sin(2 * X), Rational.Zero, Pi / 6, Pi / 2, 5 * Pi / 6, Pi, 7 * Pi / 6, 3 * Pi / 2, 11 * Pi / 6);
    }

    [Fact]
    public void DoubleAngleTangentRespectsItsDomain()
    {
        // tan 2x = tan x only for x = n pi (the other zeros of the cleared form are poles of tan)
        CheckAngles(Fn.Tan(2 * X) - Fn.Tan(X), Rational.Zero, Pi);

        // tan 2x = 3 tan x with t = tan x: 2t = 3t (1 - t^2) => t = 0 or t^2 = 1/3
        CheckAngles(Fn.Tan(2 * X) - 3 * Fn.Tan(X), Rational.Zero, Pi / 6, 5 * Pi / 6, Pi, 7 * Pi / 6, 11 * Pi / 6);
    }

    [Fact]
    public void OddPowersOfBothFunctions()
    {
        // sin x = tan x: sin x (cos x - 1) = 0 => sin x = 0
        CheckAngles(Fn.Sin(X) - Fn.Tan(X), Rational.Zero, Pi);

        // sin x cos x + sin x + cos x = -1 is (sin x + 1)(cos x + 1) = 0
        CheckAngles(Fn.Sin(X) * Fn.Cos(X) + Fn.Sin(X) + Fn.Cos(X) + 1, Pi, 3 * Pi / 2);
    }

    [Fact]
    public void SineEqualsCosine()
    {
        // sqrt(2) sin(x - pi/4) = 0 => x = pi/4 + k pi
        var result = CheckAngles(Fn.Sin(X) - Fn.Cos(X), Pi / 4, 5 * Pi / 4);
        Assert.Single(result.Solutions);
    }

    [Fact]
    public void AmplitudePhaseForm()
    {
        // sqrt(2) sin(x + pi/4) = 1 => x = 0 or pi/2
        CheckAngles(Fn.Sin(X) + Fn.Cos(X) - 1, Rational.Zero, Pi / 2);

        // 2 sin(x + pi/3) = 1 => x = -pi/6 or pi/2
        CheckAngles(Fn.Sin(X) + Fn.Sqrt(3) * Fn.Cos(X) - 1, Pi / 2, 11 * Pi / 6);

        // cos x - sin x = -1 is sqrt(2) sin(x + 3pi/4) = -1 => x = pi/2 or pi
        CheckAngles(Fn.Cos(X) - Fn.Sin(X) + 1, Pi / 2, Pi);

        // 5 sin(x + arctan(4/3)) = 5: only x = pi/2 - arctan(4/3)
        CheckAngles(3 * Fn.Sin(X) + 4 * Fn.Cos(X) - 5, Pi / 2 - RationalMath.Atan(new Rational(4, 3), 40));

        // 5 sin(x + arctan(4/3)) = 1: x = arcsin(1/5) - arctan(4/3) + 2 pi and pi - arcsin(1/5) - arctan(4/3)
        var phi = RationalMath.Atan(new Rational(4, 3), 40);
        var a = RationalMath.Asin(new Rational(1, 5), 40);
        CheckAngles(3 * Fn.Sin(X) + 4 * Fn.Cos(X) - 1, a - phi + 2 * Pi, Pi - a - phi);

        // the same for the angle 2x: 2x in {0, pi/2} (+ 2k pi)
        CheckAngles(Fn.Sin(2 * X) + Fn.Cos(2 * X) - 1, Rational.Zero, Pi / 4, Pi, 5 * Pi / 4);
    }

    [Fact]
    public void AmplitudeTooSmallHasNoSolution()
    {
        // |3 sin x + 4 cos x| <= 5 < 6
        var result = new EquationSolver().Solve(3 * Fn.Sin(X) + 4 * Fn.Cos(X) - 6, "x");
        Assert.Empty(result.Solutions);
        Assert.NotEqual("No solution found", result.Method);
    }

    [Fact]
    public void AmplitudeStepsShowThePhase()
    {
        var steps = Steps.Capture(() => new EquationSolver().Solve(Fn.Sin(X) - Fn.Cos(X), "x")).Steps;
        Assert.Contains(steps, s => s.Description.Contains("R sin(u + phi)", StringComparison.Ordinal));
    }

    // exactly the expected real roots, without a period, each substituted back
    private static void CheckRoots(Expression f, params Rational[] expected)
    {
        var result = new EquationSolver().Solve(f, "x");
        Assert.True(result.IsExact, $"{f}: {result.Method}");
        Assert.NotEqual("No solution found", result.Method);
        var values = result.Solutions.Select(s => s.Evaluate(Ctx)).Order().ToList();
        Assert.True(values.Count == expected.Length, $"{f}: {string.Join(" | ", result.Solutions)}");
        foreach (var (value, want) in values.Zip(expected.Order()))
        {
            Assert.True(Rational.Abs(value - want) < Tol, $"{f}: {value.ToDouble()} instead of {want.ToDouble()}");
            Assert.True(Rational.Abs(f.Evaluate(Ctx.With("x", value))) < Tol, $"{value.ToDouble()} does not solve {f} = 0");
        }
    }

    private static Rational Ln(Rational x) => RationalMath.Ln(x, 40);

    private static Rational Sqrt(int x) => RationalMath.Sqrt(x, 40);

    [Fact]
    public void HyperbolicFunctions()
    {
        // t + 1/t = 4 => t = 2 ± sqrt(3), so x = ±ln(2 + sqrt(3))
        CheckRoots(Fn.Cosh(X) - 2, -Ln(2 + Sqrt(3)), Ln(2 + Sqrt(3)));

        // 3t + 1/t = 6 => 3t^2 - 6t + 1 = 0 => t = 1 ± sqrt(6)/3, both positive
        CheckRoots(Fn.Sinh(X) + 2 * Fn.Cosh(X) - 3, Ln(1 - Sqrt(6) / 3), Ln(1 + Sqrt(6) / 3));

        // t - 1/t = -2 => t = sqrt(2) - 1 (the other root is negative)
        CheckRoots(Fn.Sinh(X) + 1, Ln(Sqrt(2) - 1));

        // (t^2 - 1)/(t^2 + 1) = 1/2 => t = sqrt(3)
        CheckRoots(Fn.Tanh(X) - new Rational(1, 2), Ln(3) / 2);

        // cosh 2x = 2c^2 - 1 with c = cosh x: 2c^2 - 3c + 1 = 0 => c = 1 (c = 1/2 is below the range) => x = 0
        CheckRoots(Fn.Cosh(2 * X) - 3 * Fn.Cosh(X) + 2, Rational.Zero);
    }

    [Fact]
    public void HyperbolicValuesOutsideTheRangeHaveNoSolution()
    {
        // cosh x >= 1 and |tanh x| < 1
        CheckRoots(Fn.Cosh(X) - new Rational(1, 2));
        CheckRoots(Fn.Tanh(X) - 2);
    }

    [Fact]
    public void HyperbolicStepsShowTheExponentialForm()
    {
        var steps = Steps.Capture(() => new EquationSolver().Solve(Fn.Cosh(X) - 2, "x")).Steps;
        Assert.Contains(steps, s => s.Description.Contains("cosh u = (e^u + e^-u)/2", StringComparison.Ordinal));
    }

    private static Rational E => RationalMath.Exp(Rational.One, 40);

    [Fact]
    public void LogarithmsOfPowers()
    {
        // ln x^2 = 2 ln|x| = 2 => x = ±e
        CheckRoots(Fn.Ln(X * X) - 2, -E, E);

        // ln x^2 = ln x: x^2 = x, x > 0 => x = 1 only
        CheckRoots(Fn.Ln(X * X) - Fn.Ln(X), Rational.One);

        // x > 0 is needed for ln x: 2t + t = 3 => t = 1
        CheckRoots(Fn.Ln(X * X) + Fn.Ln(X) - 3, E);

        // 4t^2 - 4t = 0 with t = ln|x|: |x| = 1 or e
        CheckRoots(Fn.Ln(X * X) * Fn.Ln(X * X) - Fn.Ln(X * X * X * X), -E, -1, Rational.One, E);

        // ln(-x) needs x < 0: t + 2t = 3 => x = -e
        CheckRoots(Fn.Ln(-X) + Fn.Ln(X * X) - 3, -E);
    }

    [Fact]
    public void SumsOfLogarithms()
    {
        // x (x - 1) = 2 => x = 2 or -1; only 2 makes both arguments positive
        CheckRoots(Fn.Ln(X) + Fn.Ln(X - 1) - Fn.Ln(2), 2);

        // x (x + 1) = e => x = (-1 + sqrt(1 + 4e))/2
        CheckRoots(Fn.Ln(X) + Fn.Ln(X + 1) - 1, (RationalMath.Sqrt(1 + 4 * E, 40) - 1) / 2);

        // x^2 = x + 2 => x = 2 (x = -1 violates ln x)
        CheckRoots(2 * Fn.Ln(X) - Fn.Ln(X + 2), 2);

        // x + 1 = 3 (x - 1) => x = 2
        CheckRoots(Fn.Ln(X + 1) - Fn.Ln(X - 1) - Fn.Ln(3), 2);

        // x (2 - x) = e has no real root
        CheckRoots(Fn.Ln(X) + Fn.Ln(2 - X) - 1);
    }

    [Fact]
    public void AngleStepsNameTheIdentity()
    {
        var steps = Steps.Capture(() => new EquationSolver().Solve(Fn.Sin(2 * X) - Fn.Cos(X), "x")).Steps;
        Assert.Contains(steps, s => s.Description.Contains("angle", StringComparison.OrdinalIgnoreCase));
    }
}
