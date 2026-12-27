using AxiomSharp.Calculus;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;
using E = AxiomSharp.Core.Expressions.Expression;

namespace AxiomSharp.Calculus.Tests;

public class SquareRootPoleTests
{
    private static readonly VariableExpression z = (VariableExpression)E.Variable("z");

    private static double Value(E e) => e.Evaluate(EvaluationContext.Empty.WithDigits(30)).ToDouble();

    [Fact]
    public void Residues_at_poles_with_two_different_square_roots()
    {
        var residues = ComplexAnalysis.ResidueCalculus.Residues(1 / ((z - E.Sqrt(2)) * (z * z - 3)), z);
        Assert.Equal(3, residues.Count);
        // at √2: 1/(2-3) = -1; at ±√3: 1/((±√3 - √2)(±2√3))
        foreach (var pole in residues)
        {
            var at = Value(pole.Location.Real);
            var expected = Math.Abs(at - Math.Sqrt(2)) < 1e-9 ? -1 : 1 / ((at - Math.Sqrt(2)) * 2 * at);
            Assert.Equal(expected, Value(pole.Residue.Real), 12);
        }
    }

    [Fact]
    public void Residues_at_fourth_roots()
    {
        // 1/(z² - √2) has the poles ±2^{1/4} with residues 1/(2p)
        var residues = ComplexAnalysis.ResidueCalculus.Residues(1 / (z * z - E.Sqrt(2)), z);
        Assert.Equal(2, residues.Count);
        foreach (var pole in residues)
        {
            var at = Value(pole.Location.Real);
            Assert.Equal(Math.Sqrt(2), at * at, 12);
            Assert.Equal(1 / (2 * at), Value(pole.Residue.Real), 12);
        }
    }

    [Fact]
    public void Cube_roots_of_square_roots_and_hidden_coincidences_stay_refused()
    {
        Assert.Throws<NotSupportedException>(() => ComplexAnalysis.ResidueCalculus.Residues(1 / (z * z * z - E.Sqrt(2)), z));
        // √3 is also a root of z² - 3: never report it as two simple poles
        Assert.Throws<NotSupportedException>(() => ComplexAnalysis.ResidueCalculus.Residues(1 / ((z - E.Sqrt(3)) * (z - E.Sqrt(2)) * (z * z - 3)), z));
    }

    [Fact]
    public void The_radius_about_a_square_root_uses_square_roots()
    {
        // about √2 the poles ±√3 of 1/(z² - 3) are at distance √3 - √2 and √3 + √2
        var series = ComplexAnalysis.LaurentCases(1 / (z * z - 3), z, E.Sqrt(2), 0, 1)[0].Value;
        Assert.Equal(Math.Sqrt(3) - Math.Sqrt(2), Value(series.OuterRadius!), 12);
    }
}
