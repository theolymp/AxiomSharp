using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Control.Tests;

public class ExactGainSignTests
{
    [Fact]
    public void RootLocusKeepsACriticalGainBelowTheRangeOfDouble()
    {
        // s^3 + 3s^2 + 2s + K 10^400 is stable for 0 < K 10^400 < 6 (Routh: 3 * 2 > K 10^400)
        var s = Expression.Variable("s");
        var g = TransferFunction.From(new Rational(BigInteger.Pow(10, 400)) / (s * (s + 1) * (s + 2)));
        Assert.NotNull(g.RootLocus().CriticalGain);
    }
}
