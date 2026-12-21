using System.Numerics;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Tests.Core.Algebra;

/// <summary><see cref="MultivariatePolynomial{T}"/> over coefficient rings other than ℚ.</summary>
public class MultivariatePolynomialGenericTests
{
    private static readonly ICoefficientRing<BigInteger> Z = WitnessRing<BigInteger, RingOf<BigInteger>>.Instance;
    private static readonly ICoefficientRing<GF<P7>> F7 = WitnessField<GF<P7>, ElementField<GF<P7>>>.Instance;

    [Fact]
    public void IntegerCoefficients_BinomialAndValue()
    {
        // (x + y)^3 = x^3 + 3x^2y + 3xy^2 + y^3 over Z; at (2, 5): 7^3 = 343
        var ring = new MultivariatePolynomialRing<BigInteger>(Z, "x", "y");
        var (x, y) = (ring.Variable("x"), ring.Variable("y"));
        var f = (x + y).Power(3);
        Assert.Equal("x^3 + 3*x^2*y + 3*x*y^2 + y^3", f.ToString());
        Assert.Equal(new BigInteger(343), f.ValueAt(("x", 2), ("y", 5)));
        Assert.Equal(f, x * x * x + 3 * x * x * y + 3 * x * y * y + y * y * y);
        Assert.Throws<InvalidOperationException>(() => (2 * x + 1).MakeMonic());   // 1/2 is not in Z
    }

    [Fact]
    public void PrimeFieldCoefficients_FrobeniusAndMonic()
    {
        // in characteristic 7, (x + y)^7 = x^7 + y^7 (all middle binomial coefficients are divisible by 7)
        var ring = new MultivariatePolynomialRing<GF<P7>>(F7, MonomialOrder.Lex, "x", "y");
        var (x, y) = (ring.Variable("x"), ring.Variable("y"));
        Assert.Equal(x.Power(7) + y.Power(7), (x + y).Power(7));
        // 3x + y made monic: 3^{-1} = 5 mod 7, so x + 5y
        Assert.Equal(x + (GF<P7>)5 * y, ((GF<P7>)3 * x + y).MakeMonic());
        Assert.True((x * (GF<P7>)7).IsZero);
    }

    [Fact]
    public void Univariate_And_Substitution_StayInTheRing()
    {
        // x^2 y - 2 over Z with y = 3: 3x^2 - 2, as a univariate polynomial [-2, 0, 3]
        var ring = new MultivariatePolynomialRing<BigInteger>(Z, "x", "y");
        var (x, y) = (ring.Variable("x"), ring.Variable("y"));
        var p = (x * x * y - 2).Substitute("y", 3);
        Assert.Equal(Polynomial<BigInteger>.Create(Z, [-2, 0, 3]), p.ToUnivariate(0));
    }
}
