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

    // hand computation with mu = 1/2 and two taps. n=0: f0 = b0 = 1, f1 = 1, b1 = 0, y = 0, g = (1/2, 0).
    // n=1: f1 = b1 = 1, k = 0 + (1 + 1)/2 = 1, y = 1/2, g = (3/4, 1/4).
    // n=2: x = 2: f1 = 2 - 1 = 1, b1 = 1 - 2 = -1, k = 1 + (1*1 + (-1)*2)/2 = 1/2, y = 3/2 - 1/4 = 5/4, e = -5/4,
    // g = (3/4 - 5/4, 1/4 + 5/8) = (-1/2, 7/8).
    [Fact]
    public void GradientLatticeFollowsTheHandComputation()
    {
        var run = AdaptiveFilter.GradientLattice(Sequence.Of(1, 1, 2), Sequence.Of(1, 1, 0), 2, new Rational(1, 2));
        Assert.Equal(Sequence.Of(0, new Rational(1, 2), new Rational(5, 4)), run.Output);
        Assert.Equal(Sequence.Of(1, new Rational(1, 2), new Rational(-5, 4)), run.Error);
        Assert.Equal(Sequence.Of(new Rational(1, 2)), run.ForwardReflection);
        Assert.Equal(run.ForwardReflection, run.BackwardReflection);
        Assert.Equal(Sequence.Of(new Rational(-1, 2), new Rational(7, 8)), run.Regression);
    }

    // with one tap there is no lattice stage and the recursion is LMS
    [Fact]
    public void GradientLatticeWithOneTapIsLms()
    {
        var x = Sequence.Of(1, -2, 3, new Rational(1, 2), 4);
        var d = Sequence.Of(2, 0, -1, 1, 3);
        var mu = new Rational(1, 7);
        var lattice = AdaptiveFilter.GradientLattice(x, d, 1, mu);
        var lms = AdaptiveFilter.Lms(x, d, 1, mu);
        Assert.Equal(lms.Error, lattice.Error);
        Assert.Equal(lms.Weights, lattice.Regression);
    }

    [Fact]
    public void GradientLatticeRoundingKeepsLongRunsShortAndTheDoubleFormAgrees()
    {
        var x = Sequence.From(Enumerable.Range(0, 200).Select(n => new Rational((n * 7) % 11 - 5, 4)).ToArray());
        var d = Sequence.From(Enumerable.Range(0, 200).Select(n => x[n] - x[n - 1] / 2).ToArray());
        var rounded = AdaptiveFilter.GradientLattice(x, d, 4, new Rational(1, 64), digits: 30);
        var floating = AdaptiveFilter.GradientLattice(x.Values.ToArray().Select(v => v.ToDouble()).ToArray(),
            d.Values.ToArray().Select(v => v.ToDouble()).ToArray(), 4, 1.0 / 64);
        for (int n = 0; n < x.Length; n++)
        {
            Assert.Equal(floating.Error[n], rounded.Error[n].ToDouble(), 10);
        }

        for (int m = 0; m < 3; m++)
        {
            Assert.Equal(floating.ForwardReflection[m], rounded.ForwardReflection[m].ToDouble(), 10);
        }

        // at most four rounded factors of 124 bits and the quarters of the input meet in one value
        Assert.All(rounded.Error.Values.ToArray(), e => Assert.True(e.Denominator.GetBitLength() <= 4 * 125 + 8));

        // without digits the exact numbers grow like a power of the sample index and the run is stopped
        Assert.Throws<InvalidOperationException>(() => AdaptiveFilter.GradientLattice(x, d, 4, new Rational(1, 64)));
    }

    // the double form against the exact one, also where the input does not determine all weights (constant signal)
    [Theory]
    [InlineData(false, 1.0)]
    [InlineData(false, 0.75)]
    [InlineData(true, 1.0)]
    public void DoubleLeastSquaresLatticeAgreesWithTheExactOne(bool constant, double forgetting)
    {
        var x = Sequence.From(Enumerable.Range(0, 30).Select(n => (Rational)(constant ? 3 : (n * n) % 7 - 3)).ToArray());
        var d = Sequence.From(Enumerable.Range(0, 30).Select(n => (Rational)((n * 5) % 9 - 4)).ToArray());
        var exact = AdaptiveFilter.LeastSquaresLattice(x, d, 3, Rational.FromDouble(forgetting));
        var run = AdaptiveFilter.LeastSquaresLattice(x.Values.ToArray().Select(v => v.ToDouble()).ToArray(),
            d.Values.ToArray().Select(v => v.ToDouble()).ToArray(), 3, forgetting);
        for (int n = 0; n < x.Length; n++)
        {
            Assert.Equal(exact.Error[n].ToDouble(), run.Error[n], 8);
            Assert.Equal(exact.Output[n].ToDouble(), run.Output[n], 8);
        }

        for (int m = 0; m < 3; m++)
        {
            Assert.Equal(exact.Regression[m].ToDouble(), run.Regression[m], 8);
        }
    }
}
