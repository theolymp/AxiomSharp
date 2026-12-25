using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.SignalProcessing.Tests;

public class Cdf53BoundaryTests
{
    [Fact]
    public void SymmetricRampHasOneDetailAtTheRightEnd()
    {
        // x = 0..7, mirrored about the ends: x8 = x6 = 6. d3 = x7 - (x6 + x8)/2 = 1, the other details are 0.
        // s0 = x0 + (d_-1 + d0)/4 = 0 (d_-1 = d0 = 0), s1 = 2, s2 = 4, s3 = 6 + (0 + 1)/4 = 25/4
        Rational[] x = [0, 1, 2, 3, 4, 5, 6, 7];
        var (s, d) = BiorthogonalWavelets.Cdf53Forward(x, BoundaryExtension.Symmetric);
        Assert.Equal([0, 0, 0, 1], d);
        Assert.Equal([0, 2, 4, new Rational(25, 4)], s);
        Assert.Equal(x, BiorthogonalWavelets.Cdf53Inverse(s, d, BoundaryExtension.Symmetric));
    }

    [Theory]
    [InlineData(2)]
    [InlineData(4)]
    [InlineData(10)]
    public void SpanFormMatchesTheSequenceTransformAndInverts(int length)
    {
        var x = Enumerable.Range(0, length).Select(n => new Rational(n * n * n - 3 * n + 1, n + 2)).ToArray();
        foreach (var boundary in new[] { BoundaryExtension.Periodic, BoundaryExtension.Symmetric })
        {
            var (s, d) = BiorthogonalWavelets.Cdf53Forward(x, boundary);
            var (es, ed) = BiorthogonalWavelets.Forward(Sequence.Of(x), BiorthogonalFamily.Cdf53, boundary);
            Assert.Equal(es.ToArray(), s);
            Assert.Equal(ed.ToArray(), d);
            Assert.Equal(x, BiorthogonalWavelets.Cdf53Inverse(s, d, boundary));
        }
    }

    [Fact]
    public void UnknownBoundaryIsRejected()
    {
        Rational[] x = [1, 2];
        Assert.Throws<ArgumentOutOfRangeException>(() => BiorthogonalWavelets.Cdf53Forward(x, (BoundaryExtension)7));
        Assert.Throws<ArgumentOutOfRangeException>(() => BiorthogonalWavelets.Cdf53Inverse(x, x, (BoundaryExtension)7));
    }
}
