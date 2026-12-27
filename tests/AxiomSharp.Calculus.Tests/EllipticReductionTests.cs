using System.Reflection;
using AxiomSharp.Calculus;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;
using Xunit.Abstractions;

namespace AxiomSharp.Calculus.Tests;

/// <summary>Every antiderivative is differentiated and compared with the integrand to 30 digits; definite integrals are compared with numerical quadrature.</summary>
public class EllipticReductionTests(ITestOutputHelper output)
{
    private static readonly Expression x = Expression.Variable("x");
    private static readonly Rational Tol = 1 / Rational.Pow(10, 30);

    private static Rational R(int n, int d = 1) => new(n, d);
    private static Expression C(int n, int d = 1) => Expression.Constant(new Rational(n, d));
    private static Rational Eval(Expression e, Rational at) => e.Evaluate(EvaluationContext.Of(("x", at)).WithDigits(45));

    private static Expression? OnInterval(Expression f, Rational a, Rational b) =>
        (Expression?)typeof(Antiderivatives).GetMethod("EllipticOnInterval", BindingFlags.NonPublic | BindingFlags.Static)!.Invoke(null, [f.Tidy(), "x", a, b]);

    // every point lies on its own short interval, so that the form for that interval is used
    private void Check(Expression radicand, Expression[] numerators, params Rational[] points)
    {
        var failures = new List<string>();
        foreach (var r in numerators)
        {
            var f = r / Expression.Sqrt(radicand);
            foreach (var p in points)
            {
                try
                {
                    // where another Legendre form is real, the interval form is left to it
                    var F = OnInterval(f, p - R(1, 1000), p + R(1, 1000)) ?? Antiderivatives.TryIntegrate(f, "x");
                    if (F is null)
                    {
                        failures.Add($"{f} at {p}: no form");
                        continue;
                    }

                    var error = Rational.Abs(Eval(f, p) - Eval(F.Differentiate("x"), p));
                    if (error > Tol * (1 + Rational.Abs(Eval(f, p))))
                    {
                        failures.Add($"{f} at {p}: off by {error.ToDouble():R}");
                    }
                }
                catch (Exception e)
                {
                    failures.Add($"{f} at {p}: {(e.InnerException ?? e).Message}");
                }
            }
        }

        foreach (var line in failures)
        {
            output.WriteLine(line);
        }

        Assert.True(failures.Count == 0, string.Join("\n", failures.Take(12)));
    }

    private static Expression[] Numerators(params int[] poles) =>
        [C(1), x, x * x, Expression.Pow(x, 4) - 3 * x + 1, .. poles.Select(p => 1 / (x - p)), .. poles.Select(p => 1 / Expression.Pow(x - p, 2)),
            (x * x * x + 2) / ((x - poles[0]) * (x - poles[^1]))];

    [Fact]
    public void Cubic_with_three_roots()
    {
        // roots 2, 1, -1; poles beyond, between and at the roots
        var p = (x - 2) * (x - 1) * (x + 1);
        Check(p, Numerators(3, 0, -3, 1), R(-1, 2), R(1, 2), R(5, 2), R(7, 2), R(20));
        // negative leading coefficient: positive below -1 and on (1, 2)
        Check(-p, Numerators(3, 0, -3, 2), R(-10), R(-2), R(5, 4), R(7, 4));
    }

    [Fact]
    public void Cubic_with_one_root_and_a_pair()
    {
        // x³ + 1 (s = √3): poles on both sides of the root, and at it
        Check(x * x * x + 1, Numerators(1, -3, -1), R(-1, 2), R(1, 2), R(2), R(30));
        Check(8 - x * x * x, Numerators(1, 5, 2), R(-20), R(-1), R(1, 2), R(3, 2));
        // s = 3 is rational: x³ + 2x² + 3x... (x - 0)(x² + 2x + 9), poles 3 and -3 give the cases without cos φ and without constant
        Check(x * (x * x + 2 * x + 9), Numerators(3, -3, -1), R(1, 2), R(2), R(5));
    }

    [Fact]
    public void Quartic_with_two_roots_and_a_pair()
    {
        var p = (x - 1) * (x + 2) * (x * x + x + 1);
        Check(p, Numerators(3, -3, 0, 1, -2), R(-10), R(-5, 2), R(3, 2), R(2), R(7, 2));
        Check(-p, Numerators(0, 3, -3, 1), R(-3, 2), R(-1, 2), R(1, 2));
        // q(1) = q(-1): x⁴ - 1
        Check(x * x * x * x - 1, Numerators(2, 0, 1), R(-3), R(-3, 2), R(3, 2), R(4));
        Check(1 - x * x * x * x, Numerators(2, 0, -1), R(-1, 2), R(1, 3), R(2, 3));
    }

    [Fact]
    public void Quartic_with_four_roots()
    {
        var p = (x - 1) * (x - 2) * (x - 4) * x;
        Check(p, Numerators(3, 5, -3, 1, 2), R(-7), R(-1, 2), R(3, 2), R(9, 2), R(9));
        Check(-p, Numerators(3, 5, -3, 1, 4), R(1, 2), R(5, 2), R(7, 2));
    }

    [Fact]
    public void Quartic_with_two_pairs()
    {
        // equal linear coefficients
        Check((x * x + 2 * x + 2) * (x * x + 2 * x + 5), Numerators(1, -1, -3), R(-5), R(-1, 2), R(1, 2), R(2));
        // different linear coefficients
        Check((x * x + 1) * (x * x + 2 * x + 3), [C(1), x, 1 / (x - 1), 1 / (x + 2), 1 / Expression.Pow(x - 1, 2), 1 / x], R(-5), R(-1, 2), R(1, 2), R(2), R(9));
        Check((x * x - 2 * x + 2) * (x * x + 4), [C(1), x, 1 / (x - 1), 1 / (x + 3)], R(-5), R(-1, 2), R(1, 2), R(3), R(9));
        // even with |e| < 2r, and with irrational pairs
        Check(x * x * x * x + 1, [C(1), x, x * x, x * x * x], R(-3), R(1, 2), R(2));
        Check(x * x * x * x + x * x + 4, [C(1), x, x * x], R(-3), R(1, 2), R(2));
        Check(x * x * x * x + 5 * x * x + 2, [C(1), x, x * x, 1 / (x - 1)], R(-3), R(1, 2), R(2));
    }

    // Gauss-Legendre with 40 nodes on a smooth integrand
    private static Rational Quadrature(Expression f, Rational a, Rational b) =>
        NumericalIntegration.GaussianQuadrature(f.Substitute("x", Expression.Variable("t")), "t", a, b, 40, EvaluationContext.Empty.WithDigits(45)).Value;

    [Fact]
    public void Definite_integrals_agree_with_quadrature()
    {
        var cases = new (Expression F, Rational A, Rational B)[]
        {
            (1 / ((x - 3) * Expression.Sqrt((x - 2) * (x - 1) * (x + 1))), R(-1, 2), R(1, 2)),
            (1 / ((x - 3) * Expression.Sqrt((x - 2) * (x - 1) * (x + 1))), R(4), R(5)),
            (x * x / Expression.Sqrt(x * x * x + 1), R(0), R(1)),
            (1 / ((x + 3) * Expression.Sqrt(x * x * x + 1)), R(0), R(2)),
            (x / Expression.Sqrt((x - 1) * (x + 2) * (x * x + x + 1)), R(2), R(3)),
            (x / Expression.Sqrt((x * x + 1) * (x * x + 2 * x + 3)), R(-1), R(1)),
            (1 / Expression.Pow(x - 3, 2) / Expression.Sqrt((x * x + 1) * (x * x + 2 * x + 3)), R(-1), R(1)),
        };
        foreach (var (f, a, b) in cases)
        {
            var r = ImproperIntegrals.Evaluate(f, x, a, b);
            Assert.NotNull(r.Exact);
            var value = r.Exact!.Evaluate(EvaluationContext.Empty.WithDigits(45));
            Assert.True(Rational.Abs(value - Quadrature(f, a, b)) < 1 / Rational.Pow(10, 15), $"{f}: {value.ToDouble():R} != {Quadrature(f, a, b).ToDouble():R}");
        }
    }

    [Fact]
    public void Poles_and_slow_decay_diverge()
    {
        var cubic = Expression.Sqrt((x - 2) * (x - 1) * (x + 1));
        var cases = new (Expression F, int A, int? B)[]
        {
            (1 / ((x - 3) * cubic), 2, 4),        // pole inside
            (1 / ((x - 3) * cubic), 3, 5),        // pole at an end
            (1 / ((x - 2) * cubic), 2, 4),        // pole at a root of the radicand: (x - 2)^(-3/2)
            (x * x / cubic, 2, null),             // x^(1/2) at infinity
            (x / cubic, 2, null),                 // x^(-1/2)
            (Expression.Pow(x, 3) / Expression.Sqrt((x * x + 1) * (x * x + 4)), 0, null),
        };
        foreach (var (f, a, b) in cases)
        {
            var r = ImproperIntegrals.Evaluate(f, x, a, b is { } v ? new Rational(v) : (Rational?)null);
            Assert.Equal(Convergence.Divergent, r.Convergence);
        }
    }
}
