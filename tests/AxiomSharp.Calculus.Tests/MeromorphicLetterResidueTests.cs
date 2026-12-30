using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;
using E = AxiomSharp.Core.Expressions.Expression;

namespace AxiomSharp.Calculus.Tests;

public class MeromorphicLetterResidueTests
{
    private static readonly VariableExpression z = new("z");
    private static readonly VariableExpression a = new("a");

    private static E Residue(E f, E point) => ComplexAnalysis.ResidueCalculus.ResidueAt(f, z, point)!;

    private static double At(E e, int value)
        => e.Evaluate(EvaluationContext.Empty.WithDigits(30).With("a", value)).ToDouble();

    [Fact]
    public void A_letter_in_the_numerator_of_a_trigonometric_quotient()
    {
        // e^{az}/sin z at pi: e^{a pi}/cos pi
        Assert.Equal(-Math.Exp(2 * Math.PI), At(Residue(E.Exp(a * z) / E.Sin(z), E.Pi), 2), 9);
    }

    [Fact]
    public void A_letter_in_the_denominator_needs_it_to_be_nonzero()
    {
        var f = E.Exp(z) / E.Sin(a * z);
        var e = Assert.Throws<NotSupportedException>(() => Residue(f, 0));
        Assert.Contains("a", e.Message);
        using (Assumptions.That(a.NotEqualTo(0)))
        {
            // 1/a
            Assert.Equal(1.0 / 3, At(Residue(f, 0), 3), 12);
        }
    }

    [Fact]
    public void A_double_pole_with_a_letter()
    {
        // e^{az}/(cos z - 1) = -2 e^{az}/z^2 (1 + z^2/12 + ...): residue -2a
        Assert.Equal(-10, At(Residue(E.Exp(a * z) / (E.Cos(z) - 1), 0), 5), 9);
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, 3)]
    [InlineData(-2, 3)]
    [InlineData(-1, -4)]
    public void Two_sided_exponentials_give_Bessel_values(int p, int q)
    {
        // residue of e^{pz + q/z}: sum over n of q^{n+1} p^n / (n! (n+1)!)
        double sum = 0, term = q;
        for (int n = 0; n < 40; n++)
        {
            sum += term;
            term *= (double)p * q / ((n + 1) * (n + 2));
        }

        var f = E.Exp(E.Constant(p) * z + E.Constant(q) / z);
        Assert.Equal(sum, Residue(f, 0).Evaluate(EvaluationContext.Empty.WithDigits(30)).ToDouble(), 9);
    }

    [Fact]
    public void An_essential_singularity_away_from_zero()
    {
        // e^{1/(z-1)}: residue 1
        Assert.Equal(E.Constant(Rational.One), Residue(E.Exp(E.Constant(1) / (z - 1)), 1));
    }

    /// <summary>Residue of e^(bz)/sin^3(az) at 0: with sin^-3(az) = (az)^-3 (1 + a^2 z^2/2 + ...) it is (a^2 + b^2)/(2a^3), without nested fractions.</summary>
    [Fact]
    public void Triple_pole_with_two_letters_is_one_fraction()
    {
        var (a, b, z) = (E.Variable("a"), E.Variable("b"), E.Variable("z"));
        using (Assumptions.That(a.NotEqualTo(0)))
        {
            var residue = ComplexAnalysis.ResidueCalculus.ResidueAt(E.Exp(b * z) / E.Pow(E.Sin(a * z), 3), z, 0)!;
            var quotient = Assert.IsType<DivideExpression>(residue);
            Assert.DoesNotContain("/ a", quotient.Left.ToString());
            Assert.Equal(new Rational(13, 16), residue.Evaluate(("a", 2), ("b", 3)));
        }
    }
}
