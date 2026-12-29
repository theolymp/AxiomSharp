using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Statistics;

namespace AxiomSharp.Docs.Tests;

public class InformationCodingExamples
{
    [Fact]
    public void Capacity()
    {
        #region ChannelCapacity
        var bsc = ChannelCapacity.BinarySymmetric(new Rational(11, 100));     // 1 - H(11/100) bits
        var z = ChannelCapacity.ZChannel(new Rational(1, 2));                 // log2(5/4)
        var channel = new Rational[,] { { 1, 0 }, { new Rational(1, 2), new Rational(1, 2) } };
        var bounds = ChannelCapacity.Bounds(channel, digits: 30);             // Lower <= C <= Upper
        var code = ArithmeticCoding.Encode([0, 1, 0], [new Rational(3, 4), new Rational(1, 4)]);
        var message = ArithmeticCoding.Decode(code.Bits, [new Rational(3, 4), new Rational(1, 4)], 3);
        #endregion

        Assert.Equal(0.5001, bsc.Evaluate(EvaluationContext.Empty).ToDouble(), 1e-4);
        var exact = z.Evaluate(EvaluationContext.Empty.WithDigits(45));
        Assert.True(bounds.Lower <= exact && exact <= bounds.Upper);
        Assert.Equal(new[] { 0, 1, 0 }, message);
    }


    [Fact]
    public void HiddenMarkov()
    {
        #region HiddenMarkov
        Rational half = new(1, 2), tenth = new(1, 10);
        var model = new HiddenMarkovModel([half, half], new[,] { { 9 * tenth, tenth }, { tenth, 9 * tenth } },
            new[,] { { 8 * tenth, 2 * tenth }, { 2 * tenth, 8 * tenth } });
        int[] observed = [0, 0, 1, 1];
        var likelihood = model.Likelihood(observed);
        var best = model.Viterbi(observed);                 // states 0, 0, 1, 1; best.IsUnique
        var smoothed = model.Smooth(observed);              // smoothed[t][i]
        var trained = model.BaumWelchStep(observed);
        #endregion

        Assert.Equal(new[] { 0, 0, 1, 1 }, best.Path);
        Assert.True(best.IsUnique);
        Assert.Equal(Rational.One, smoothed[0][0] + smoothed[0][1]);
        Assert.True(trained.Likelihood(observed) >= likelihood);
    }


    [Fact]
    public void BootstrapAndPower()
    {
        #region BootstrapPower
        var means = Bootstrap.ExactMean([3, 5, 8, 13]);
        var interval = means.PercentileInterval(new Rational(9, 10));
        var medians = Bootstrap.Resample([3, 5, 8, 13, 21], s => s.Order().ElementAt(2), resamples: 1000, seed: 1);
        var half = new Rational(1, 2);
        var n = PowerAnalysis.TTestSampleSize(effect: half, power: new Rational(4, 5), alpha: new Rational(1, 20));   // 34
        var exact = PowerAnalysis.BinomialTest(half, new Rational(3, 4), 5, new Rational(1, 20), Alternative.Greater); // 243/1024
        #endregion

        Assert.Equal(new Rational(29, 4), means.Mean);
        Assert.True(interval.Lower < interval.Upper);
        Assert.False(medians.IsExact);
        Assert.Equal(34, n);
        Assert.Equal(new Rational(243, 1024), exact);
    }


    [Fact]
    public void PrincipalComponentsAndLogisticRegression()
    {
        #region PcaLogistic
        var pca = PrincipalComponents.Of(new Rational[,] { { 1, 1 }, { -1, -1 }, { 2, -2 }, { -2, 2 } });
        var share = pca.Components[0].ExplainedRatio;                   // 4/5 (variances 16/3 and 4/3)
        Rational[,] x = { { 0 }, { 0 }, { 0 }, { 0 }, { 1 }, { 1 }, { 1 }, { 1 } };
        var fit = LogisticRegression.Fit(x, [true, false, false, false, true, true, true, false]);
        var p = fit.Probability([1]);                                   // 3/4 to 20 places
        var separable = LogisticRegression.IsSeparable(new Rational[,] { { 1 }, { 2 } }, [false, true]);
        #endregion

        Assert.Equal(new Rational(4, 5), share);
        Assert.Equal(0.75, p.ToDouble(), 1e-9);
        Assert.True(separable);
    }
}
