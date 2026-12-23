using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using Xunit;

namespace AxiomSharp.Calculus.Tests;

/// <summary>Linear differential equations with parameters as coefficients: cases, requirements, resonance, values for the parameters.</summary>
public class OdeParameterTests
{
    private static readonly VariableExpression M = Expression.Variable("m"), C = Expression.Variable("c"), K = Expression.Variable("k"),
        W = Expression.Variable("w"), F = Expression.Variable("F");

    private static string[] Conditions(DifferentialSolution s) => [.. s.Requirements.Select(r => r.Condition.ToString())];

    private static void Same(DifferentialSolution s, Func<double, double> expected, params double[] at)
    {
        foreach (double x in at)
        {
            Assert.Equal(expected(x), s.ValueAt(x), 1e-9 * (1 + Math.Abs(expected(x))));
        }
    }

    [Fact]
    public void Oscillator_with_a_squared_frequency_is_one_family()
    {
        var s = Solver.Differential((x, y, dy, d2y) => d2y + W * W * y);
        Assert.Equal(SolutionStatus.Complete, s.Status);
        Assert.Empty(s.Cases);
        Assert.Equal(["w ≠ 0"], Conditions(s));
        Assert.Equal("y = ((C1 * cos((w * x))) + (C2 * sin((w * x)))) for w ≠ 0", s.ToString());
        // symbolic initial values: y(0) = A, y'(0) = B gives A cos(wx) + B/w sin(wx)
        var started = s.At(0, Expression.Variable("A"), Expression.Variable("B"));
        Assert.Empty(started.Constants);
        Same(started.For(("w", 2), ("A", 3), ("B", 4)), x => 3 * Math.Cos(2 * x) + 2 * Math.Sin(2 * x), 0.5, 2);
    }

    [Fact]
    public void Unknown_sign_gives_three_cases_and_For_picks_one()
    {
        var s = Solver.Differential((x, y, dy, d2y) => d2y + K * y);
        Assert.Equal(["k > 0", "k < 0", "k = 0"], s.Cases.Select(c => Assert.Single(Conditions(c))));
        Assert.Equal(["C1", "C2"], s.Constants.Select(c => c.Name));
        Assert.Contains("Cases", Assert.Throws<InvalidOperationException>(() => s.Function).Message);
        var started = s.At(0, 1, 1);
        Same(started.For(K.Is(4)), x => Math.Cos(2 * x) + Math.Sin(2 * x) / 2, 0.5, 2);
        Same(started.For(K.Is(-4)), x => Math.Cosh(2 * x) + Math.Sinh(2 * x) / 2, 0.5, 2);
        Same(started.For(K.Is(0)), x => 1 + x, 0.5, 2);
        Assert.Contains("k is free", Assert.Throws<InvalidOperationException>(() => started.ValueAt(1)).Message);
    }

    [Fact]
    public void Domains_decide_the_sign()
    {
        using var scope = new SymbolScope();
        scope.Variable(out var m, Domain.PositiveReals);
        scope.Variable(out var k, Domain.PositiveReals);
        scope.Variable(out var c, Domain.PositiveReals);
        var free = Solver.Differential((x, y, dy, d2y) => m * d2y + k * y);
        Assert.Empty(free.Cases);
        Assert.Empty(free.Requirements);
        Same(free.For(m.Is(1), k.Is(9)).At(0, 1, 0), x => Math.Cos(3 * x), 0.5, 2);
        // with damping the sign of c^2 - 4km stays open
        Assert.Equal(3, Solver.Differential((x, y, dy, d2y) => m * d2y + c * dy + k * y).Cases.Length);
        // an older symbol of the same name without a domain does not interfere
        Assert.Equal(["w ≠ 0"], Conditions(Solver.Differential((x, y, dy, d2y) => d2y + W * W * y)));
        var w = scope.Variable("w", Domain.PositiveReals);
        Assert.Empty(Solver.Differential((x, y, dy, d2y) => d2y + w * w * y).Requirements);
    }

    [Fact]
    public void Resonance_is_a_requirement_or_recognised()
    {
        var w0 = Expression.Variable("w0");
        // F (cos(wx) - cos(w0 x)) / (w0^2 - w^2)
        var s = Solver.Differential((x, y, dy, d2y) => d2y + w0 * w0 * y - F * Expression.Cos(W * x)).At(0, 0, 0);
        Same(s.For(("w0", 3), ("w", 2), ("F", 5)), x => Math.Cos(2 * x) - Math.Cos(3 * x), 0.5, 2);
        Assert.Throws<InvalidOperationException>(() => s.For(("w0", 3), ("w", 3)));
        // the same frequency on both sides: F x sin(wx) / (2w)
        var r = Solver.Differential((x, y, dy, d2y) => d2y + W * W * y - F * Expression.Cos(W * x)).At(0, 0, 0);
        Same(r.For(("w", 2), ("F", 4)), x => x * Math.Sin(2 * x), 0.5, 2);
        // also if the frequency is written as a root
        using var scope = new SymbolScope();
        scope.Variable(out var q, Domain.PositiveReals);
        var root = Solver.Differential((x, y, dy, d2y) => d2y + q * y - Expression.Cos(Expression.Sqrt(q) * x)).At(0, 0, 0);
        Same(root.For(q.Is(4)), x => x * Math.Sin(2 * x) / 4, 0.5, 2);
    }

    // m y'' + c y' + k y = F cos(wx) + x e^(-x): the formula with the numbers inserted against the solution of the equation with numbers
    [Fact]
    public void Formula_agrees_with_the_equation_for_numbers()
    {
        var general = Solver.Differential((x, y, dy, d2y) => M * d2y + C * dy + K * y - F * Expression.Cos(W * x) - x * Expression.Exp(-x)).At(0, 1, -1);
        Assert.Equal(3, general.Cases.Length);
        foreach (var (m, c, k, f, w) in new[] { (1, 2, 5, 3, 2), (1, 5, 4, 1, 3), (2, 4, 2, 5, 1), (1, 0, -4, 2, 1), (3, -1, 1, 1, 2), (-1, 1, 3, 2, 2) })
        {
            // -1 is a root of m λ² + c λ + k exactly for m - c + k = 0: resonance with x e^(-x)
            bool resonance = m - c + k == 0;
            if (resonance)
            {
                Assert.Throws<InvalidOperationException>(() => general.For(("m", m), ("c", c), ("k", k), ("F", f), ("w", w)));
                continue;
            }
            var own = general.For(("m", m), ("c", c), ("k", k), ("F", f), ("w", w));
            var number = Solver.Differential((x, y, dy, d2y) => m * d2y + c * dy + k * y - f * Expression.Cos(w * x) - x * Expression.Exp(-x)).At(0, 1, -1);
            Same(own, x => number.ValueAt((Rational)x), 0.5, 1.5);
        }
    }

    [Fact]
    public void First_order_and_higher_order()
    {
        // y' + k y = m: m/k + (y0 - m/k) e^(-kx)
        var first = Solver.Differential((x, y, dy) => dy + K * y - M);
        Assert.Equal(["k ≠ 0"], Conditions(first));
        Same(first.At(0, 1).For(("k", 2), ("m", 6)), x => 3 - 2 * Math.Exp(-2 * x), 0.5, 2);
        // beam with a uniform load: the fourth derivative of q x^4 / (24 E) is q / E
        var e = Expression.Variable("E");
        var beam = Solver.Differential(4, (x, y) => e * y[4] - F).At(0, 0, 0, 0, 0);
        Same(beam.For(("E", 2), ("F", 48)), x => x * x * x * x, 0.5, 2);
        // beam on an elastic foundation: λ⁴ + 4k⁴ = (λ² + 2kλ + 2k²)(λ² - 2kλ + 2k²); y = cosh(kx) cos(kx) has y(0) = 1 and the other derivatives 0
        var foundation = Solver.Differential(4, (x, y) => y[4] + 4 * K.Power(4) * y[0]).At(0, 1, 0, 0, 0);
        Same(foundation.For(("k", 2)), x => Math.Cosh(2 * x) * Math.Cos(2 * x), 0.5, 1);
        // no factorisation into degrees 1 and 2
        Assert.Equal(SolutionStatus.Unknown, Solver.Differential(4, (x, y) => y[4] + K * y[1] + M * y[0]).Status);
    }

    [Fact]
    public void Two_open_signs_leave_out_the_contradictory_case()
    {
        // (λ² + k)(λ² + m) with k ≠ m: k = m = 0 is excluded, so 8 cases remain
        var s = Solver.Differential(4, (x, y) => y[4] + (K + M) * y[2] + K * M * y[0]);
        Assert.Equal(8, s.Cases.Length);
        // k = 1, m = 0: y'''' + y'' = 0 with y = cos x + x: y = 1, y' = 1, y'' = -1, y''' = 0
        Same(s.For(("k", 1), ("m", 0)).At(0, 1, 1, -1, 0), x => Math.Cos(x) + x, 0.5, 2);
    }

    [Fact]
    public void Cauchy_Euler_with_parameters()
    {
        var s = Solver.Differential((x, y, dy, d2y) => x * x * d2y + x * dy - M * M * y - x);
        Assert.Equal("Cauchy-Euler equation", s.Method);
        // m = 2: particular solution x / (1 - 4); y = x^2 + x^(-2) - x/3 has y(1) = 5/3, y'(1) = -1/3
        Same(s.For(("m", 2)).At(1, new Rational(5, 3), new Rational(-1, 3)), x => x * x + 1 / (x * x) - x / 3, 2, 3);
        // resonance x^m: x^m ln(x) / (2m); m = 2, y(1) = 0, y'(1) = 1/4
        var r = Solver.Differential((x, y, dy, d2y) => x * x * d2y + x * dy - M * M * y - Expression.Pow(x, M));
        Same(r.For(("m", 2)).At(1, 0, new Rational(1, 4)), x => x * x * Math.Log(x) / 4, 2, 3);
    }

    [Fact]
    public void Irrational_numbers_as_coefficients()
    {
        // double root -sqrt(2); y(0) = 1, y'(0) = -sqrt(2): e^(-sqrt(2) x)
        var s = Solver.Differential((x, y, dy, d2y) => d2y + 2 * Expression.Sqrt(2) * dy + 2 * y);
        Assert.Empty(s.Cases);
        Same(s.At(0, 1, -Expression.Sqrt(2)), x => Math.Exp(-Math.Sqrt(2) * x), 0.5, 2);
        Same(Solver.Differential((x, y, dy, d2y) => d2y + Expression.Pi * y).At(0, 1, 0), x => Math.Cos(Math.Sqrt(Math.PI) * x), 0.5, 2);
    }

    [Fact]
    public void Variation_of_the_constants_with_a_parameter()
    {
        // y'' + w² y = 1 / cos(wx): x sin(wx) / w + cos(wx) ln(cos(wx)) / w²
        var s = Solver.Differential((x, y, dy, d2y) => d2y + W * W * y - 1 / Expression.Cos(W * x));
        Assert.DoesNotContain("3/10", s.ToString());
        Same(s.At(0, 0, 0).For(("w", 2)), x => x * Math.Sin(2 * x) / 2 + Math.Cos(2 * x) * Math.Log(Math.Cos(2 * x)) / 4, 0.25, 0.5);
    }

    [Fact]
    public void Partial_values_and_errors()
    {
        var s = Solver.Differential((x, y, dy, d2y) => M * d2y + K * y);
        var part = s.For(("m", 1));
        Assert.Equal(3, part.Cases.Length);
        Assert.DoesNotContain("m", string.Join(" ", part.Cases.SelectMany(Conditions)));
        Assert.Throws<InvalidOperationException>(() => s.For(("m", 0)));
        Assert.Throws<ArgumentException>(() => s.For(("x", 1)));
        // the steps contain no internal names
        Assert.DoesNotContain("ode_", s.Steps.ToString());
        Assert.Contains(s.Steps, t => t.ToString()!.Contains("Characteristic polynomial"));
    }
}
