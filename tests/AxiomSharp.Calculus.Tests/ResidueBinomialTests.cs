using AxiomSharp.Calculus;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Calculus.Tests;

public class ResidueBinomialTests
{
    private static readonly VariableExpression z = Expression.Variable("z");

    private static (double Re, double Im) Value(ComplexExpression v)
    {
        var context = EvaluationContext.Empty.WithDigits(30);
        return (v.Real.Evaluate(context).ToDouble(), v.Imaginary.Evaluate(context).ToDouble());
    }

    private static System.Numerics.Complex Number(ComplexExpression v)
    {
        var (re, im) = Value(v);
        return new System.Numerics.Complex(re, im);
    }

    /// <summary>The residue as (1/2πi)∮ f dz over a small circle around the pole (trapezoidal rule).</summary>
    private static System.Numerics.Complex Loop(Func<System.Numerics.Complex, System.Numerics.Complex> f, System.Numerics.Complex center)
    {
        const int n = 400;
        const double r = 0.2;
        var sum = System.Numerics.Complex.Zero;
        for (int k = 0; k < n; k++)
        {
            var e = System.Numerics.Complex.FromPolarCoordinates(r, 2 * Math.PI * k / n);
            sum += f(center + e) * e;
        }

        return sum / n;
    }

    private static void Check(Expression f, Func<System.Numerics.Complex, System.Numerics.Complex> numeric, int count)
    {
        var poles = ComplexAnalysis.ResidueCalculus.Residues(f, "z");
        Assert.Equal(count, poles.Count);
        foreach (var pole in poles)
        {
            var expected = Loop(numeric, Number(pole.Location));
            Assert.True((Number(pole.Residue) - expected).Magnitude < 1e-9, $"{pole.Location}: {Number(pole.Residue)} != {expected}");
        }
    }

    [Fact]
    public void Repeated_poles_at_fourth_roots_have_closed_forms()
    {
        var f = z / Expression.Pow(Expression.Pow(z, 4) - 3, 2);
        Check(f, w => w / System.Numerics.Complex.Pow(w * w * w * w - 3, 2), 4);
        Assert.DoesNotContain("RootOf", string.Concat(ComplexAnalysis.ResidueCalculus.Residues(f, "z").Select(p => p.Location.ToString() + p.Residue)));
    }

    [Fact]
    public void Binomials_of_degree_five_and_six_have_closed_forms()
    {
        Check(1 / (Expression.Pow(z, 5) - 2), w => 1 / (System.Numerics.Complex.Pow(w, 5) - 2), 5);
        Check(z / (Expression.Pow(z, 6) + 2), w => w / (System.Numerics.Complex.Pow(w, 6) + 2), 6);
    }

    [Fact]
    public void An_exponential_factor_is_allowed_at_binomial_poles()
    {
        Check(Expression.Exp(z) / (Expression.Pow(z, 4) + 2), w => System.Numerics.Complex.Exp(w) / (w * w * w * w + 2), 4);
        var f = Expression.Exp(2 * z) / ((z - 3) * Expression.Pow(Expression.Pow(z, 4) - 5, 2));
        Check(f, w => System.Numerics.Complex.Exp(2 * w) / ((w - 3) * System.Numerics.Complex.Pow(w * w * w * w - 5, 2)), 5);
    }
}
