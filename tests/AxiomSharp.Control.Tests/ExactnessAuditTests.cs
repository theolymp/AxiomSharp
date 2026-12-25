using AxiomSharp.Control;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Control.Tests;

public class ExactnessAuditTests
{
    [Fact]
    public void RootLocusKeepsABreakawayWithTinyGain()
    {
        // 1 + K/(s(s+a)) = 0: breakaway at s = -a/2 with K = a^2/4 = 2.5e-15, below the former threshold 1e-12
        var a = new Rational(1, 10_000_000);
        var info = TransferFunction.Of([1], [1, a, 0]).RootLocus();
        var point = Assert.Single(info.Breakaways);
        Assert.Equal(2.5e-15, point.Gain, 1e-24);
    }
}
