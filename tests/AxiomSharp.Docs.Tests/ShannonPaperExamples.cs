using System.Globalization;
using AxiomSharp.Calculus;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Statistics;

namespace AxiomSharp.Docs.Tests;

/// <summary>
/// The samples of docs/papers/shannon.md: the theory of communication of 1948 step by step, with own numbers.
/// The decimal values were computed independently with Python (math.log2, math.log).
/// </summary>
public class ShannonPaperExamples
{
    #region ShannonHelpers
    // six decimals of an exact expression
    private static string Num(Expression value) =>
        value.Evaluate(30).ToString("F6", CultureInfo.InvariantCulture);

    // the entropy of a yes-or-no question whose "yes" has probability p, in bits
    private static Expression H2(Expression p) =>
        -(p * Fn.Log2(p) + (1 - p) * Fn.Log2(1 - p));
    #endregion

    private static readonly Rational Tiny = Rational.Pow(10, -25);

    private static bool Close(Expression a, Expression b) => Rational.Abs(a.Evaluate(40) - b.Evaluate(40)) < Tiny;

    private static string Zero(Expression e) => e.Simplify().ToString();

    [Fact]
    public void InformationAndEntropy()
    {
        #region ShannonEntropy
        Rational third = new(1, 3);
        var rare = -Fn.Log2(third);       // log2 3 bits for the rarer event
        var rareBits = Num(rare);         // 1.584963

        // ln 3 / ln 2 - 2/3
        var h = InformationMeasures.Entropy([2 * third, third]);
        var bits = Num(h);                // 0.918296
        #endregion

        Assert.Equal("1.584963", rareBits);
        Assert.Equal("0.918296", bits);
        // by hand: 2/3 (log2 3 - 1) + 1/3 log2 3 = log2 3 - 2/3
        Assert.True(Close(h, Fn.Log2(3) - 2 * third));

        #region ShannonBits
        Rational half = new(1, 2), eighth = new(1, 8);
        // 1: one fair coin is one bit
        var coin = InformationMeasures.Entropy([half, half]);
        // 3: eight equal outcomes need three questions
        var eight = InformationMeasures.Entropy([.. Enumerable.Repeat(eighth, 8)]);
        #endregion

        Assert.Equal("1", coin.ToString());
        Assert.Equal("3", eight.ToString());
    }

    [Fact]
    public void Properties()
    {
        #region ShannonBounds
        Rational[] p = [new(1, 2), new(3, 10), new(1, 5)];
        Rational[] uniform = [new(1, 3), new(1, 3), new(1, 3)];

        var certain = InformationMeasures.Entropy([1, 0, 0]);   // 0
        var h = InformationMeasures.Entropy(p);
        var most = InformationMeasures.Entropy(uniform);        // log2 3
        var values = (Num(h), Num(most));    // ("1.485475", "1.584963")

        // the gap log2 3 - H is the divergence from the uniform distribution
        var gap = InformationMeasures.KullbackLeibler(p, uniform).Value!;
        var both = (Num(most - h), Num(gap));   // ("0.099487", "0.099487")
        #endregion

        Assert.Equal("0", certain.ToString());
        Assert.Equal(("1.485475", "1.584963"), values);
        Assert.True(Close(most, Fn.Log2(3)));
        Assert.Equal(("0.099487", "0.099487"), both);
        Assert.True(Close(most - h, gap));
        Assert.True(gap.Evaluate(30).IsPositive);

        #region ShannonJoint
        // X: the sky in the morning, Y: rain in the afternoon
        Rational[,] joint =
        {
            { new(3, 10), new(1, 10) },
            { new(1, 5), new(2, 5) },
        };
        Rational[] x = [new(2, 5), new(3, 5)];     // row sums
        Rational[] y = [new(1, 2), new(1, 2)];     // column sums

        var hX = InformationMeasures.Entropy(x);
        var hXY = InformationMeasures.JointEntropy(joint);
        var hYgivenX = InformationMeasures.ConditionalEntropy(joint);
        // ("1.846439", "1.846439")
        var chain = (Num(hXY), Num(hX + hYgivenX));

        // H(Y|X) again: the entropy of each row, weighted by its probability
        var rows = x[0] * InformationMeasures.Entropy([new(3, 4), new(1, 4)])
            + x[1] * InformationMeasures.Entropy([new(1, 3), new(2, 3)]);
        var equal = (Num(rows), Num(hYgivenX));    // ("0.875489", "0.875489")
        #endregion

        Assert.Equal(("1.846439", "1.846439"), chain);
        Assert.True(Close(hXY, hX + hYgivenX));
        Assert.Equal(("0.875489", "0.875489"), equal);
        Assert.True(Close(rows, hYgivenX));

        #region ShannonMutual
        var mutual = InformationMeasures.MutualInformation(joint);
        var hY = InformationMeasures.Entropy(y);                // 1
        // ("0.124511", "0.124511")
        var mutualBits = (Num(mutual), Num(hY - hYgivenX));
        #endregion

        Assert.Equal("1", hY.ToString());
        Assert.Equal(("0.124511", "0.124511"), mutualBits);
        Assert.True(Close(mutual, hY - hYgivenX));
    }

    [Fact]
    public void SourceCoding()
    {
        #region ShannonHuffman
        // five reports of a weather station
        Rational[] p = [new(7, 20), new(1, 4), new(1, 5), new(3, 20), new(1, 20)];
        var code = InformationMeasures.HuffmanCode(p);
        var words = string.Join(" ", code.Words);    // 00 01 11 100 101
        var mean = code.ExpectedLength;              // 11/5 = 2.2

        var h = InformationMeasures.Entropy(p);
        var entropy = Num(h);                        // 2.121127
        #endregion

        Assert.Equal("00 01 11 100 101", words);
        Assert.Equal(new Rational(11, 5), mean);
        Assert.Equal("2.121127", entropy);
        Assert.True(h.Evaluate(30) <= mean && mean < h.Evaluate(30) + 1);

        #region ShannonKraft
        // no word is the beginning of another one
        var prefixFree = code.Words.All(a =>
            code.Words.Count(b => b.StartsWith(a, StringComparison.Ordinal)) == 1);

        var kraft = code.Words.Aggregate(
            Rational.Zero,
            (sum, w) => sum + Rational.Pow(2, -w.Length));   // 1
        #endregion

        Assert.True(prefixFree);
        Assert.Equal(1, kraft);

        #region ShannonBlocks
        // a sensor that reports "alarm" once in six readings
        Rational[] one = [new(5, 6), new(1, 6)];
        var limit = Num(InformationMeasures.Entropy(one));   // 0.650022

        Rational[] two = [.. from a in one from b in one select a * b];
        Rational[] three = [.. from a in two from b in one select a * b];

        // bits per reading
        var single = InformationMeasures.HuffmanCode(one).ExpectedLength;      // 1
        var pairs = InformationMeasures.HuffmanCode(two).ExpectedLength / 2;   // 53/72
        // 215/324
        var triples = InformationMeasures.HuffmanCode(three).ExpectedLength / 3;
        #endregion

        Assert.Equal("0.650022", limit);
        Assert.Equal(1, single);
        Assert.Equal(new Rational(53, 72), pairs);
        // lengths 1, 3, 3, 3, 5, 5, 5, 5 for 125, 25, 25, 25, 5, 5, 5, 1 (of 216): 430/216 bits per three
        Assert.Equal(new Rational(215, 324), triples);
        var h1 = InformationMeasures.Entropy(one);
        Assert.True(Close(InformationMeasures.Entropy(two), 2 * h1));
        Assert.True(triples > h1.Evaluate(30) && triples < h1.Evaluate(30) + new Rational(1, 3));
    }

    [Fact]
    public void BinarySymmetricChannel()
    {
        #region ShannonSymmetric
        Rational p = new(1, 12);               // one bit in twelve is flipped
        var r = Expression.Variable("r");      // P(X = 1), still open
        var q = r * (1 - p) + (1 - r) * p;     // P(Y = 1)

        // I(X;Y) = H(Y) - H(Y|X)
        var information = H2(q) - H2(p);
        var derivative = information.Differentiate(r);

        // the same derivative in closed form
        var slope = (1 - 2 * p) * Fn.Log2((1 - q) / q);

        // the slope is zero exactly where q = 1/2
        var best = (q - new Rational(1, 2)).Solve(r).Solutions[0];   // 1/2
        #endregion

        Assert.Equal("1/2", best.ToString());
        var curvature = -Fn.Pow(1 - 2 * p, 2) / (q * (1 - q) * Fn.Ln(2));
        var second = derivative.Differentiate(r);
        foreach (var at in new Rational[] { new(1, 10), new(1, 3), new(1, 2), new(5, 7) })
        {
            Expression value = at;
            Assert.True(Close(derivative.Substitute("r", value), slope.Substitute("r", value)));
            Assert.True(Close(second.Substitute("r", value), curvature.Substitute("r", value)));
            Assert.True(curvature.Substitute("r", value).Evaluate(30).IsNegative);
        }

        Assert.True(Close(slope.Substitute("r", best), 0));

        #region ShannonSymmetricValue
        var capacity = ChannelCapacity.BinarySymmetric(p);   // 1 - H2(1/12)
        var atBest = information.Substitute("r", best);
        var both = (Num(capacity), Num(atBest));   // ("0.586183", "0.586183")
        #endregion

        Assert.Equal(("0.586183", "0.586183"), both);
        Assert.True(Close(capacity, atBest));
        Assert.True(Close(capacity, 1 - H2(p)));
    }

    [Fact]
    public void ErasureChannel()
    {
        #region ShannonErasure
        Rational e = new(1, 5);                // one bit in five is lost
        var r = Expression.Variable("r");
        var information = (1 - e) * H2(r);
        var derivative = information.Differentiate(r);
        var slope = (1 - e) * Fn.Log2((1 - r) / r);

        // zero exactly where (1 - r)/r = 1
        var best = (1 - 2 * r).Solve(r).Solutions[0];              // 1/2
        var capacity = ChannelCapacity.BinaryErasure(e);           // 4/5
        var atBest = Num(information.Substitute("r", best));       // 0.800000
        #endregion

        Assert.Equal("1/2", best.ToString());
        Assert.Equal("4/5", capacity.ToString());
        Assert.Equal("0.800000", atBest);
        var curvature = -(1 - e) / (r * (1 - r) * Fn.Ln(2));
        var second = derivative.Differentiate(r);
        foreach (var at in new Rational[] { new(1, 10), new(1, 3), new(1, 2), new(5, 7) })
        {
            Expression value = at;
            Assert.True(Close(derivative.Substitute("r", value), slope.Substitute("r", value)));
            Assert.True(Close(second.Substitute("r", value), curvature.Substitute("r", value)));
            Assert.True(curvature.Substitute("r", value).Evaluate(30).IsNegative);

            // the formula (1 - e) H2(r) against the joint table of input and output 0, 1, "lost"
            Rational[,] joint =
            {
                { (1 - at) * (1 - e), 0, (1 - at) * e },
                { 0, at * (1 - e), at * e },
            };
            Assert.True(Close(InformationMeasures.MutualInformation(joint), information.Substitute("r", value)));
        }
    }

    [Fact]
    public void Repetition()
    {
        #region ShannonRepetition
        Rational p = new(1, 12);
        // all eight ways in which three copies can be flipped
        var error = Rational.Zero;
        for (int flips = 0; flips < 8; flips++)
        {
            int k = int.PopCount(flips);
            if (k >= 2)   // the majority is wrong
            {
                error += Rational.Pow(p, k) * Rational.Pow(1 - p, 3 - k);
            }
        }

        var formula = 3 * p * p - 2 * p * p * p;   // 17/864
        #endregion

        Assert.Equal(new Rational(17, 864), error);
        Assert.Equal(error, formula);

        #region ShannonRate
        // data bits per channel bit that arrive, at this error rate
        var repeated = (1 - H2(error)) / 3;
        var possible = ChannelCapacity.BinarySymmetric(p);
        var rates = (Num(repeated), Num(possible));   // ("0.286794", "0.586183")
        #endregion

        Assert.Equal(("0.286794", "0.586183"), rates);
        Assert.True(new Rational(1, 3) < possible.Evaluate(30));
    }

    [Fact]
    public void BandLimitedChannel()
    {
        #region ShannonBand
        Rational w = 125_000;     // bandwidth in Hz
        Rational snr = 15;        // signal power over noise power

        var c = w * Fn.Log2(1 + snr);     // 125000 log2 16
        var rate = c.Evaluate(30);        // 500000 bit/s

        // with 20 dB, that is S/N = 100
        var better = w * Fn.Log2(101);
        // 832276
        var round = better.Evaluate(30).ToString("F0", CultureInfo.InvariantCulture);
        #endregion

        Assert.Equal(500_000, rate);
        Assert.Equal("832276", round);

        #region ShannonWideband
        var band = Expression.Variable("W");
        Rational density = 15 * 125_000;   // S/N0 in Hz, stays fixed

        // the noise power N0 W grows with the band
        var capacity = band * Fn.Log2(1 + density / band);
        var limit = Limits.LimitAtInfinity(capacity, band);
        var value = limit.Symbolic!;       // 1875000 / ln 2
        var exact = limit.IsExact;         // False: limit.Value is rounded, value is the exact term
        var ceiling = Num(value);          // 2705053.201667

        var wide = Num(capacity.Substitute("W", 100 * w));   // 2520423.264621
        #endregion

        Assert.Equal("1875000 / ln(2)", value.ToString());
        Assert.False(exact);
        Assert.Equal("2705053.201667", ceiling);
        Assert.Equal("2520423.264621", wide);

        #region ShannonAnyDensity
        var k = Expression.Variable("k");     // S/N0, any positive value
        using var positive = Assumptions.That(k > 0);
        var general = Limits.LimitAtInfinity(band * Fn.Log2(1 + k / band), band);
        var formula = general.Symbolic!;      // 1 / ln(2) * k, that is k log2 e
        #endregion

        Assert.Equal("1 / ln(2) * k", formula.ToString());
    }
}
