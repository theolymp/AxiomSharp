using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Calculus.Tests;

/// <summary>Trigonometric integrands, roots and mixtures: substitutions and the parallel Risch method.</summary>
public class RationalizationTests
{
    private static readonly VariableExpression x = Expression.Variable("x");
    private static readonly Func<Expression, Expression> Sin = Expression.Sin, Cos = Expression.Cos, Exp = Expression.Exp, Sqrt = Expression.Sqrt,
        Tan = a => Expression.Function("tan", a), Ln = a => Expression.Function("ln", a), Arcsin = a => Expression.Function("arcsin", a), Arctan = a => Expression.Function("arctan", a);

    private static Expression P(Expression b, int k) => Expression.Pow(b, k);

    private static double At(Expression f, double v) => f.Evaluate(x.Is(Rational.FromDouble(v))).ToDouble();

    // the difference of the antiderivative against Simpson's rule: finds wrong values and jumps between the limits
    private static Expression Check(Expression f, double a, double b, double tolerance = 1e-7)
    {
        var F = Antiderivatives.TryIntegrate(f, x);
        Assert.True(F is not null, $"no antiderivative of {f}");
        const int steps = 2000;
        double h = (b - a) / steps, sum = 0;
        for (int k = 0; k <= steps; k++)
        {
            sum += (k == 0 || k == steps ? 1 : k % 2 == 1 ? 4 : 2) * At(f, a + k * h);
        }

        double expected = sum * h / 3, actual = At(F, b) - At(F, a);
        Assert.True(Math.Abs(expected - actual) < tolerance * (1 + Math.Abs(expected)), $"{f}: expected {expected}, got {actual} from {F}");
        return F;
    }

    [Fact]
    public void Rational_functions_of_sine_and_cosine()
    {
        foreach (var f in new[]
        {
            P(Tan(x), 2), P(Tan(x), 5), 1 / (1 + Cos(x)), 1 / (Sin(x) + Cos(x)), Sin(x) / (1 + P(Sin(x), 2)), P(Cos(x), 3) / (2 + Sin(x)), 1 / (P(Cos(x), 4)),
            Sin(2 * x) / (3 + Cos(x)), 1 / (3 * Sin(2 * x) + 4 * Cos(2 * x) + 6),
        })
        {
            Check(f, 0.1, 1.3);
        }
    }

    [Fact]
    public void Antiderivatives_have_no_jumps_at_the_poles_of_the_tangent()
    {
        // full periods: ∫₀^{2π} dx/(2 + sin x) = 2π/√3, ∫₀^{2π} dx/(5 + 4 cos x) = 2π/3, ∫₀^{2π} dx/(1 + cos² x) = √2 π
        double pi = Math.PI;
        foreach (var (f, value) in new (Expression, double)[]
        {
            (1 / (2 + Sin(x)), 2 * pi / Math.Sqrt(3)), (1 / (5 + 4 * Cos(x)), 2 * pi / 3), (1 / (1 + P(Cos(x), 2)), Math.Sqrt(2) * pi), (1 / (3 + Sin(x) + 2 * Cos(x)), pi),
        })
        {
            var F = Check(f, 0.1, 0.1 + 2 * pi, 1e-9);
            Assert.Equal(value, At(F, 2 * pi) - At(F, 0), 1e-9);
        }
    }

    [Fact]
    public void Roots()
    {
        foreach (var f in new[]
        {
            Sqrt(x) / (1 + x), Expression.Function("cbrt", x) / (1 + x), 1 / (Sqrt(x) + Expression.Function("cbrt", x)), 1 / (x * Sqrt(x + 1)), x * x / Sqrt(1 - x * x), Sqrt((1 - x) / (1 + x)),
            1 / (x * Sqrt(x * x + 1)), 1 / ((x + 1) * Sqrt(x * x + x + 1)), x / Sqrt(x * x + 2 * x + 5), (x * x + 1) * Sqrt(x * x + 2 * x), 1 / P(Sqrt(x * x + 1), 3), 1 / (x * x * Sqrt(4 - x * x)),
            1 / ((x - 2) * Sqrt(1 - x * x)), P(x, 3) / P(Sqrt(1 + x - x * x), 3), x / Sqrt(P(x, 4) + 1), P(x, 5) / Sqrt(P(x, 3) + 1), Sqrt(Exp(x) + 1), Exp(Sqrt(x)), Sin(Sqrt(x)), Ln(Sqrt(x) + 1),
            Ln(x) / Sqrt(x), P(Ln(x), 2) * Sqrt(x), Arctan(Sqrt(x)), Sqrt(Tan(x)), 1 / Sqrt(1 + Sqrt(x)),
        })
        {
            Check(f, 0.2, 0.9, 1e-6);
        }
    }

    [Fact]
    public void Mixtures()
    {
        foreach (var f in new[]
        {
            x * P(Tan(x), 2), x / P(Cos(x), 2), x * Exp(x) * Cos(2 * x), Exp(x) * P(Sin(x), 3), Sin(Ln(x)), x * Cos(Ln(x)), Ln(Tan(x)) / (Sin(x) * Cos(x)), (x * Cos(x) - Sin(x)) / (x * x),
            (Cos(x) - x * Sin(x)) / (x * Cos(x)), Exp(x) * (1 + Sin(x)) / (1 + Cos(x)), Exp(x) * (Tan(x) + P(Tan(x), 2)), P(x, 3) * Cos(x * x), Ln(x + Sqrt(x * x + 1)), x * Arcsin(x), P(Arcsin(x), 2),
            Exp(x) * Ln(x) + Exp(x) / x, Exp(-x) * x * x * Sin(x), Cos(x) / x - Sin(x) / (x * x) + 1 / (x * x + 1),
        })
        {
            Check(f, 0.3, 0.9);
        }
    }

    [Fact]
    public void Integrals_of_oscillations_are_proven_not_elementary()
    {
        foreach (var f in new[] { Sin(x) / x, Cos(x) / (x + 1), Sin(x * x), Cos(x * x) / x, P(Sin(x), 2) / x, x * x * Cos(P(x, 3)) + Sin(P(x, 3)), Sin(x) / (x * x + 1) })
        {
            Assert.Equal(RischOutcome.NotElementary, RischIntegration.Integrate(f, x).Outcome);
        }
        // close relatives that are elementary or a sum with an elementary mean
        foreach (var f in new[] { x * Sin(x * x), (x * Cos(x) - Sin(x)) / (x * x), P(Sin(x), 2), (P(Sin(x), 2) + P(Cos(x), 2)) / x })
        {
            Assert.NotEqual(RischOutcome.NotElementary, RischIntegration.Integrate(f, x).Outcome);
        }
        // outside the proven class nothing is claimed (an elliptic integral of the third kind under a quartic root, too)
        foreach (var f in new[] { Sqrt(x) * Tan(x), Exp(x) / Cos(x), 1 / ((x - 1) * Sqrt(P(x, 4) + 1)), Sqrt(Sin(x)) })
        {
            Assert.Equal(RischOutcome.Undecided, RischIntegration.Integrate(f, x).Outcome);
        }
    }

    [Fact]
    public void Letters_are_allowed_in_the_argument()
    {
        var k = Expression.Variable("k");
        var F = Antiderivatives.TryIntegrate(1 / (2 + Sin(k * x)), x);
        Assert.NotNull(F);
        Assert.Equal(1 / (2 + Math.Sin(1.5)), F.Differentiate(x).Evaluate(x.Is(new(1, 2)), ("k", 3)).ToDouble(), 1e-12);
    }
}
