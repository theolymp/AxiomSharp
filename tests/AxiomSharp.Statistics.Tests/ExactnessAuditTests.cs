using System.Numerics;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Statistics;
using Xunit;

namespace AxiomSharp.Statistics.Tests;

public class ExactnessAuditTests
{
    [Fact]
    public void CumulativeProbabilityFloorsExactly()
    {
        // x = 3 - 10^-30 lies below 3, so only k = 0, 1, 2 count
        var x = 3 - new Rational(1, BigInteger.Pow(10, 30));
        var binomial = new BinomialDistribution(5, new Rational(1, 2));
        Assert.Equal(binomial.CumulativeProbability(2), binomial.CumulativeProbability(x));
        var geometric = new GeometricDistribution(new Rational(1, 2));
        Assert.Equal(new Rational(3, 4), geometric.CumulativeProbability(x));
    }
}
