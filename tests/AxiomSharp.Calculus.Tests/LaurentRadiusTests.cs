using AxiomSharp.Calculus;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Calculus.Tests;

public class LaurentRadiusTests
{
    private static readonly VariableExpression z = (VariableExpression)Expression.Variable("z");
    private static readonly Expression a = Expression.Variable("a");

    private static Rational At(Expression e, Rational value)
        => e.Evaluate(EvaluationContext.Empty.WithDigits(30).With("a", value));

    private static void Close(Rational expected, Rational actual)
        => Assert.True(Rational.Abs(expected - actual) < Rational.Pow(10, -12), $"expected {expected.ToDouble()}, got {actual.ToDouble()}");

    [Fact]
    public void The_radius_of_each_case_is_the_distance_to_the_next_pole()
    {
        // 1/(z (z - a)) about 0: for a ≠ 0 the other pole is a; for a = 0 there is none
        var cases = ComplexAnalysis.LaurentCases(1 / (z * (z - a)), z, 0, -2, 2);
        Assert.Equal(2, cases.Count);
        Close(3, At(cases[0].Value.OuterRadius!, -3));
        Assert.Empty(cases[1].Value.PoleDistances!.Value);
        Assert.Null(cases[1].Value.OuterRadius);
    }

    [Fact]
    public void Imaginary_and_square_root_poles_and_a_minimum_of_several()
    {
        // z² + a² has the poles ±ia at distance |a|
        var imaginary = ComplexAnalysis.LaurentCases(1 / (z * (z * z + a * a)), z, 0, -1, 1)[0].Value;
        Close(2, At(imaginary.OuterRadius!, -2));
        // z² - a has the poles ±√a at distance √|a|
        var root = ComplexAnalysis.LaurentCases(1 / (z * z - a), z, 0, 0, 2)[0].Value;
        Close(2, At(root.OuterRadius!, 4));
        // poles a and 1: two distances, the radius is their minimum
        var two = ComplexAnalysis.LaurentCases(1 / (z * (z - a) * (z - 1)), z, 0, -1, 1)[0].Value;
        Assert.Equal(2, two.PoleDistances!.Value.Length);
        Assert.Null(two.OuterRadius);
        // z² + z + 1 has conjugate roots of modulus 1, z² - 3z + 1 the smaller root (3 - √5)/2
        var conjugate = ComplexAnalysis.LaurentCases(a / (z * z + z + 1), z, 0, 0, 1)[0].Value;
        Close(1, At(conjugate.OuterRadius!, 1));
        var real = ComplexAnalysis.LaurentCases(a / (z * z - 3 * z + 1), z, 0, 0, 1)[0].Value;
        Close((3 - RationalMath.Sqrt(5, 30)) / 2, At(real.OuterRadius!, 1));
    }

    [Fact]
    public void Undetermined_poles_give_no_radius()
    {
        var series = ComplexAnalysis.LaurentCases(1 / (z * z * z - a * z - 1), z, 0, 0, 1)[0].Value;
        Assert.Null(series.PoleDistances);
        Assert.Null(series.OuterRadius);
    }
}
