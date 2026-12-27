using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;
using static AxiomSharp.Calculus.ComplexAnalysis;

namespace AxiomSharp.Calculus.Tests;

public class AlgebraicCoefficientResidueTests
{
    private static readonly VariableExpression z = Expression.Variable("z"), a = Expression.Variable("a"), b = Expression.Variable("b");
    private static readonly Expression i = Expression.Variable("i"), r2 = Expression.Sqrt(2);

    private static (double Re, double Im) Value(ComplexExpression e) => ((double)e.Real.Evaluate().ToDouble(), (double)e.Imaginary.Evaluate().ToDouble());

    private static void Near(double re, double im, ComplexExpression actual)
    {
        var (x, y) = Value(actual);
        Assert.Equal(re, x, 12);
        Assert.Equal(im, y, 12);
    }

    [Fact]
    public void Residues_with_a_surd_coefficient()
    {
        // 1/((z - √2)(z² - 2)) = 1/((z - √2)²(z + √2)): double pole at √2 with residue d/dz (z+√2)⁻¹ = -1/8,
        // simple pole at -√2 with residue 1/(-2√2)² = 1/8
        var poles = ResidueCalculus.Residues(1 / ((z - r2) * (z * z - 2)), z);
        Assert.Equal(2, poles.Count);
        var at = poles.ToDictionary(p => Math.Sign(Value(p.Location).Re));
        Assert.Equal(2, at[1].Order);
        Near(-0.125, 0, at[1].Residue);
        Assert.Equal(1, at[-1].Order);
        Near(0.125, 0, at[-1].Residue);
    }

    [Fact]
    public void Residues_with_the_imaginary_unit()
    {
        // 1/((z - i)(z - 1)): residue 1/(i - 1) = -1/2 - i/2 at i and the negative at 1
        var poles = ResidueCalculus.Residues(1 / ((z - i) * (z - 1)), z);
        var at = poles.ToDictionary(p => Value(p.Location).Im > 0.5);
        Near(-0.5, -0.5, at[true].Residue);
        Near(0.5, 0.5, at[false].Residue);
    }

    [Fact]
    public void Residues_with_roots_shifted_by_a_surd()
    {
        // z² - 2√2 z + 1 = (z - √2 - 1)(z - √2 + 1): residues ±1/2
        var poles = ResidueCalculus.Residues(1 / (z * z - 2 * r2 * z + 1), z).OrderBy(p => Value(p.Location).Re).ToList();
        Near(Math.Sqrt(2) - 1, 0, poles[0].Location);
        Near(-0.5, 0, poles[0].Residue);
        Near(0.5, 0, poles[1].Residue);
    }

    [Fact]
    public void Square_root_poles_outside_the_coefficient_field_are_found()
    {
        // poles √2 and ±√3 of the first, ±2^{1/4} of the second function; the residues are checked in SquareRootPoleTests
        Assert.Equal(3, ResidueCalculus.Residues(1 / ((z - r2) * (z * z - 3)), z).Count);
        Assert.Equal(2, ResidueCalculus.Residues(1 / (z * z - r2), z).Count);
    }

    [Fact]
    public void Residues_with_letters_for_general_values()
    {
        // 1/((z - a)(z - b)): residues ±1/(a - b); at a = 5, b = 2 these are ±1/3
        var poles = ResidueCalculus.Residues(1 / ((z - a) * (z - b)), z);
        Assert.Equal(2, poles.Count);
        foreach (var p in poles)
        {
            var location = p.Location.Real.Evaluate(a.Is(5), b.Is(2));
            Assert.Equal(location == 5 ? new Rational(1, 3) : new Rational(-1, 3), p.Residue.Real.Evaluate(a.Is(5), b.Is(2)));
        }

        // the poles of 1/(z² + a) are real or imaginary by the sign of a
        Assert.Contains("ResidueCases", Assert.Throws<NotSupportedException>(() => ResidueCalculus.Residues(1 / (z * z + a), z)).Message);
    }

    [Fact]
    public void Laurent_series_with_surd_and_imaginary_coefficients()
    {
        // 1/(z - √2) around 0: -Σ z^n/√2^(n+1)
        var s = Laurent(1 / (z - r2), z, ComplexOf<Rational>.Zero, 0, 2);
        Near(-1 / Math.Sqrt(2), 0, s.Coefficient(0));
        Near(-0.5, 0, s.Coefficient(1));
        Near(-1 / Math.Pow(2, 1.5), 0, s.Coefficient(2));

        // i/(z - i) + z around i: i w⁻¹ + i + w
        var t = Laurent(i / (z - i) + z, z, new ComplexOf<Rational>(0, 1), -1, 1);
        Near(0, 1, t.Coefficient(-1));
        Near(0, 1, t.Coefficient(0));
        Near(1, 0, t.Coefficient(1));
    }
}
