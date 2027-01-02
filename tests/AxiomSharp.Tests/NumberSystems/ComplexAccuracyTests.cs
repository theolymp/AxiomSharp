using System.Numerics;
using AxiomSharp.Calculus;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Tests.NumberSystems;

public class ComplexAccuracyTests
{
    private static readonly Rational Tolerance = new(1, BigInteger.Pow(10, 30));

    private static void Near(Rational expected, Rational actual) => Assert.True(Rational.Abs(actual - expected) <= Tolerance, $"{actual.ToDouble()}");

    // tanh(a + ib) = 1 - 2 e^(-2(a + ib)) + ..., and e^(-2000000) is far below 10^-30
    [Fact]
    public void A_hyperbolic_tangent_far_out_is_one()
    {
        var t = ComplexOf<Rational>.Tanh(new ComplexOf<Rational>(1_000_000, 1));
        Near(1, t.Re);
        Near(0, t.Im);
    }

    // sqrt(i 10^-80) = (1 + i) 10^-40 / sqrt 2, below 10^-30 in both parts
    [Fact]
    public void The_root_of_a_tiny_number_is_small()
    {
        var r = ComplexOf<Rational>.Sqrt(new ComplexOf<Rational>(0, new Rational(1, BigInteger.Pow(10, 80))));
        Near(0, r.Re);
        Near(0, r.Im);
    }

    // mpmath 1.3.0 with 80 digits: gamma(40 + i); 47 digits before the point, so the relative error is compared
    [Fact]
    public void Gamma_of_a_large_complex_number()
    {
        var g = ComplexAnalysis.SpecialComplexFunctions.Gamma(new ComplexOf<Rational>(40, 1));
        Assert.Equal(-1.7328598222157222e46, g.Re.ToDouble(), 2e33);
        Assert.Equal(-1.02661400073865e46, g.Im.ToDouble(), 2e33);
    }
}
