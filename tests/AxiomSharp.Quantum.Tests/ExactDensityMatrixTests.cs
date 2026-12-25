using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Quantum;

namespace AxiomSharp.Quantum.Tests;

public class ExactDensityMatrixTests
{
    private static readonly Rational Tiny = Rational.Pow(new Rational(1, 10), 20);

    private static DensityMatrix Diagonal(Rational p, Rational q) => new(new[,]
    {
        { CyclotomicNumber.Of(p), CyclotomicNumber.Zero },
        { CyclotomicNumber.Zero, CyclotomicNumber.Of(q) },
    });

    [Fact]
    public void EntropyAndDistanceToManyDigits()
    {
        var rho = Diagonal(new Rational(1, 4), new Rational(3, 4));
        var mixed = Diagonal(new Rational(1, 2), new Rational(1, 2));
        // S = -(1/4) log2(1/4) - (3/4) log2(3/4) = 2 - (3/4) log2 3
        var entropy = 2 - new Rational(3, 4) * RationalMath.Ln(3, 40) / RationalMath.Ln(2, 40);
        Assert.True(Rational.Abs(rho.VonNeumannEntropy(25) - entropy) < Tiny);
        Assert.True(Rational.Abs(rho.TraceDistance(mixed, 25) - new Rational(1, 4)) < Tiny);
        // S(rho || I/2) = 1 - S(rho)
        Assert.True(Rational.Abs(rho.RelativeEntropy(mixed, 25)!.Value - (1 - entropy)) < Tiny);
        Assert.Null(mixed.RelativeEntropy(Diagonal(1, 0), 25));
    }
}
