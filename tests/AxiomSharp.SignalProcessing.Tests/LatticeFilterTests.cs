using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.SignalProcessing.Tests;

public class LatticeFilterTests
{
    // the independent reference: the weighted normal equations of the samples 0 .. n, solved by elimination
    private static Rational[] BatchWeights(Sequence x, Sequence d, int taps, Rational lambda, int n)
    {
        var a = new Rational[taps, taps + 1];
        for (int i = 0; i <= n; i++)
        {
            var weight = Rational.Pow(lambda, n - i);
            for (int r = 0; r < taps; r++)
            {
                for (int c = 0; c < taps; c++)
                {
                    a[r, c] += weight * x[i - r] * x[i - c];
                }

                a[r, taps] += weight * x[i - r] * d[i];
            }
        }

        for (int p = 0; p < taps; p++)
        {
            int pivot = p;
            while (a[pivot, p].IsZero)
            {
                pivot++;
            }

            for (int c = 0; c <= taps; c++)
            {
                (a[p, c], a[pivot, c]) = (a[pivot, c], a[p, c]);
            }

            for (int r = 0; r < taps; r++)
            {
                if (r != p)
                {
                    var factor = a[r, p] / a[p, p];
                    for (int c = p; c <= taps; c++)
                    {
                        a[r, c] -= factor * a[p, c];
                    }
                }
            }
        }

        return [.. Enumerable.Range(0, taps).Select(r => a[r, taps] / a[r, r])];
    }

    [Theory]
    [InlineData(1, 1, 0)]
    [InlineData(2, 1, 0)]
    [InlineData(3, 1, 0)]
    [InlineData(4, 1, 0)]
    [InlineData(3, 9, 0)]
    [InlineData(3, 9, 2)]
    public void LatticeErrorsAreThoseOfTheLeastSquaresProblem(int taps, int tenths, int leadingZeros)
    {
        var lambda = tenths == 1 ? Rational.One : new Rational(tenths, 10);
        var x = Sequence.From([.. new Rational[leadingZeros], 2, -1, 3, 1, 4, -2, 1, 5, -3, 2]);
        var d = Sequence.From(Enumerable.Range(0, x.Length).Select(n => new Rational((n * n * 3 + 1) % 7 - 3, n % 3 + 1)).ToArray());
        var result = AdaptiveFilter.LeastSquaresLattice(x, d, taps, lambda);
        // from the sample leadingZeros + taps on, the data up to n - 1 determine all weights
        for (int n = leadingZeros + taps; n < x.Length; n++)
        {
            var w = BatchWeights(x, d, taps, lambda, n - 1);
            var output = Enumerable.Range(0, taps).Aggregate(Rational.Zero, (sum, k) => sum + w[k] * x[n - k]);
            Assert.Equal(output, result.Output[n]);
            Assert.Equal(d[n] - output, result.Error[n]);
        }

        Assert.Equal(BatchWeights(x, d, taps, lambda, x.Length - 1)[taps - 1], result.Regression[taps - 1]);
        Assert.Equal(taps - 1, result.ForwardReflection.Length);
        Assert.Equal(taps - 1, result.BackwardReflection.Length);
    }

    [Fact]
    public void LatticeOfConstantsAndItsStart()
    {
        // one tap, all ones: the weight is 1 after the first sample, so the a priori errors are 1, 0, 0
        var ones = Sequence.Of(1, 1, 1);
        var r = AdaptiveFilter.LeastSquaresLattice(ones, ones, 1);
        Assert.Equal(Sequence.Of(1, 0, 0), r.Error);
        Assert.Equal(Sequence.Of(1), r.Regression);
        // zero input determines nothing: the output stays 0
        var zero = AdaptiveFilter.LeastSquaresLattice(Sequence.Of(0, 0, 0), ones, 3);
        Assert.Equal(ones, zero.Error);
        Assert.Throws<ArgumentOutOfRangeException>(() => AdaptiveFilter.LeastSquaresLattice(ones, ones, AdaptiveFilter.MaxRlsTaps + 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => AdaptiveFilter.LeastSquaresLattice(ones, ones, 1, 2));
        Assert.Throws<ArgumentException>(() => AdaptiveFilter.LeastSquaresLattice(Sequence.Step(2000), Sequence.Step(2000), 1));
    }
}
