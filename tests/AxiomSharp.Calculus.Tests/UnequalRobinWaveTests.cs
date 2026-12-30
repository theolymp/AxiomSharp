using AxiomSharp.Calculus;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;
using E = AxiomSharp.Core.Expressions.Expression;

namespace AxiomSharp.Calculus.Tests;

public class UnequalRobinWaveTests
{
    private static readonly VariableExpression x = new("x");
    private static readonly VariableExpression t = new("t");
    private static readonly RobinCondition left = new(-1, 1);   // u_x - u
    private static readonly RobinCondition right = new(2, 1);   // u_x + 2u

    // independent reference: leapfrog with central differences and ghost points at both ends, q(x, t) = q(t)
    private static double[] Leapfrog(Func<double, double> f, Func<double, double> q, double leftValue, double rightValue, double time, int cells = 200)
    {
        double h = 1.0 / cells;
        var steps = (int)Math.Ceiling(time / (0.5 * h));
        double dt = time / steps;
        var u = Enumerable.Range(0, cells + 1).Select(i => f(i * h)).ToArray();
        double[] Acceleration(double[] v, double s)
        {
            var a = new double[v.Length];
            for (int i = 0; i <= cells; i++)
            {
                var before = i > 0 ? v[i - 1] : v[1] - 2 * h * (leftValue + v[0]);
                var after = i < cells ? v[i + 1] : v[cells - 1] + 2 * h * (rightValue - 2 * v[cells]);
                a[i] = (before - 2 * v[i] + after) / (h * h) + q(s);
            }

            return a;
        }

        var a0 = Acceleration(u, 0);
        var previous = u;
        u = [.. previous.Select((v, i) => v + dt * dt / 2 * a0[i])];
        for (int n = 1; n < steps; n++)
        {
            var a = Acceleration(u, n * dt);
            var next = u.Select((v, i) => 2 * v - previous[i] + dt * dt * a[i]).ToArray();
            (previous, u) = (u, next);
        }

        return u;
    }

    private static double At(SeparatedSolution s, Rational at, Rational time)
        => s.PartialSum.Evaluate(EvaluationContext.Empty.With("x", at).With("t", time).WithDigits(30)).ToDouble();

    // f = 1 + x - 5x²/4 satisfies both homogeneous conditions
    private static readonly E initial = 1 + x - new ConstantExpression(new(5, 4)) * x * x;
    private static double Initial(double v) => 1 + v - 1.25 * v * v;

    [Fact]
    public void Forced_wave_agrees_with_finite_differences()
    {
        var u = BoundaryValueProblems.WaveEquation(initial, E.Constant(0), x, t, E.Constant(1), 1, left, right,
            (E.Constant(0), E.Constant(0)), E.Cos(3 * t), 8, 15);
        var reference = Leapfrog(Initial, s => Math.Cos(3 * s), 0, 0, 1);
        foreach (var i in new[] { 0, 1, 2, 4 })
        {
            Assert.True(Math.Abs(At(u.Solution, new Rational(i, 4), 1) - reference[50 * i]) < 5e-3,
                $"{i}: {At(u.Solution, new Rational(i, 4), 1)} {reference[50 * i]}");
        }
    }

    [Fact]
    public void Forcing_next_to_an_eigenfrequency_is_separated()
    {
        var k = BoundaryValueProblems.SturmLiouville(x, 1, left, right, 1, tolerance: Rational.Pow(10, -40),
            context: EvaluationContext.Empty.WithDigits(50)).Eigenpairs[0].Frequency;
        // rationals at distance about 1e-24 from the eigenfrequency
        var close = Rational.Round(k * Rational.Pow(10, 24)) / Rational.Pow(10, 24);
        var u = BoundaryValueProblems.WaveEquation(E.Constant(0), E.Constant(0), x, t, E.Constant(1), 1, left, right,
            (E.Constant(0), E.Constant(0)), E.Cos(E.Constant(close) * t), 4, 15);
        var reference = Leapfrog(_ => 0, s => Math.Cos(close.ToDouble() * s), 0, 0, 2);
        Assert.True(Math.Abs(At(u.Solution, new Rational(1, 2), 2) - reference[100]) < 5e-3);
    }

    [Fact]
    public void Heat_forcing_next_to_an_eigenvalue_rate_is_continuous()
    {
        var lambda = BoundaryValueProblems.SturmLiouville(x, 1, left, right, 1, tolerance: Rational.Pow(10, -40),
            context: EvaluationContext.Empty.WithDigits(50)).Eigenpairs[0].Eigenvalue;
        double Value(int places)
        {
            var rate = Rational.Round(-lambda * Rational.Pow(10, places)) / Rational.Pow(10, places);
            var u = BoundaryValueProblems.HeatEquation(E.Constant(0), x, t, E.Constant(1), 1, left, right,
                (E.Constant(0), E.Constant(0)), E.Exp(E.Constant(rate) * t), 3, 15);
            return At(u.Solution, new Rational(1, 2), 1);
        }

        // the solution depends continuously on the rate
        Assert.Equal(Value(8), Value(20), 1e-7);
    }
}
