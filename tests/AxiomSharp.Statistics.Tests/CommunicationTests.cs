using System.Collections.Immutable;
using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Units.Core;

namespace AxiomSharp.Statistics.Tests;

public class SourceCodingTests
{
    private static DiscreteSource<int> RandomSource(Random random, int count)
    {
        var weights = Enumerable.Range(0, count).Select(_ => random.Next(1, 12)).ToArray();
        int total = weights.Sum();
        return DiscreteSource.Of([.. weights.Select(w => new Rational(w, total))]);
    }

    // A prefix code with word lengths l_i over r digits exists exactly if the sum of r^(-l_i) is at most 1 (Kraft),
    // so the best mean length over all prefix codes is the minimum over all such length lists.
    private static Rational BestMeanLength(DiscreteSource<int> source, int radix)
    {
        int n = source.Count, longest = Math.Max(0, n - 1);
        var lengths = new int[n];
        Rational? best = null;
        while (true)
        {
            if (CodeWordLists.KraftSum(lengths, radix) <= Rational.One)
            {
                var mean = Rational.Zero;
                for (int i = 0; i < n; i++)
                {
                    mean += source.Probabilities[i] * lengths[i];
                }

                if (best is null || mean < best.Value)
                {
                    best = mean;
                }
            }

            int k = 0;
            while (k < n && lengths[k] == longest)
            {
                lengths[k++] = 0;
            }

            if (k == n)
            {
                return best!.Value;
            }

            lengths[k]++;
        }
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void HuffmanIsAsShortAsTheBestPrefixCode(int radix)
    {
        var random = new Random(114 + radix);
        for (int trial = 0; trial < 150; trial++)
        {
            var source = RandomSource(random, 1 + trial % 6);
            var code = source.Huffman(radix);
            Assert.Equal(BestMeanLength(source, radix), code.MeanLength);
            Assert.True(CodeWordLists.IsPrefixFree(code.Words.AsSpan()));
            Assert.Equal(code.MeanLength, code.Canonical().MeanLength);
            Assert.True(CodeWordLists.IsPrefixFree(code.Canonical().Words.AsSpan()));
            if (source.Count > 1)
            {
                // the mean length is the sum of the merged weights
                Assert.Equal(code.MeanLength, code.Merges.Aggregate(Rational.Zero, (sum, m) => sum + m.Weight));
            }
        }
    }

    [Fact]
    public void EntropyAndEfficiencyOfADyadicSource()
    {
        // probabilities 1/2, 1/4, 1/4: entropy 1/2*1 + 2 * 1/4*2 = 3/2 bit, reached by the words of lengths 1, 2, 2
        var source = DiscreteSource.Of(('a', new Rational(1, 2)), ('b', new Rational(1, 4)), ('c', new Rational(1, 4)));
        var code = source.Huffman();
        Assert.Equal(new Rational(3, 2), code.MeanLength);
        Assert.Equal(new Rational(3, 2), source.EntropyValue());
        Assert.Equal(Rational.One, code.KraftSum);
        Assert.Equal(Rational.One, code.EfficiencyValue());
        Assert.Equal("abacab", string.Concat(code.Decode(code.Encode("abacab"))));
    }

    [Fact]
    public void RoundTripsOfCodesOnRandomMessages()
    {
        var random = new Random(7);
        for (int trial = 0; trial < 300; trial++)
        {
            var source = RandomSource(random, 1 + random.Next(6));
            var message = Enumerable.Range(0, trial % 25).Select(_ => random.Next(source.Count)).ToArray();

            var arithmetic = source.Arithmetic(message);
            Assert.Equal(message, source.ArithmeticDecode(arithmetic.Word, message.Length));
            Assert.Equal(message, source.ArithmeticDecode(arithmetic.Low, message.Length));
            // the dyadic interval of the word lies inside the interval of the message
            Assert.Equal(arithmetic.Width, message.Aggregate(Rational.One, (w, s) => w * source.Probabilities[s]));

            if (source.Count > 1)
            {
                var huffman = source.Huffman(2 + trial % 3);
                Assert.Equal(message, huffman.Decode(huffman.Encode(message)));
                var shannon = source.ShannonFanoElias();
                Assert.Equal(message, shannon.Decode(shannon.Encode(message)));
                // Shannon-Fano-Elias stays below entropy + 2
                Assert.True(shannon.MeanLength < source.EntropyValue(30) + 2);
                Assert.True(huffman.Radix != 2 || huffman.MeanLength < source.EntropyValue(30) + 1);
            }
        }
    }

    [Fact]
    public void UniqueDecodabilityAgreesWithASearchOverConcatenations()
    {
        var random = new Random(11);
        for (int trial = 0; trial < 600; trial++)
        {
            var words = Enumerable.Range(0, 2 + random.Next(3))
                .Select(_ => CodeWord.Of([.. Enumerable.Range(0, 1 + random.Next(3)).Select(_ => random.Next(2))]))
                .ToArray();
            var seen = new HashSet<string>();
            bool collision = false;
            var queue = new Queue<string>([""]);
            while (queue.TryDequeue(out var text) && !collision)
            {
                foreach (var word in words)
                {
                    var next = text + word;
                    if (next.Length > 14)
                    {
                        continue;
                    }

                    if (!seen.Add(next))
                    {
                        // the same text from two different sequences of words
                        collision = true;
                        break;
                    }

                    queue.Enqueue(next);
                }
            }

            var result = CodeWordLists.UniquelyDecodable(words);
            if (collision)
            {
                Assert.Equal(Decodability.Ambiguous, result.Status);
            }

            if (result.Status == Decodability.Ambiguous)
            {
                var first = string.Concat(result.First.Select(i => words[i].ToString()));
                var second = string.Concat(result.Second.Select(i => words[i].ToString()));
                Assert.Equal(result.Counterexample!.Value.ToString(), first);
                Assert.Equal(first, second);
                Assert.NotEqual(result.First.ToArray(), result.Second.ToArray());
            }
            else
            {
                Assert.Equal(Decodability.UniquelyDecodable, result.Status);
            }
        }
    }

    [Fact]
    public void DictionaryRoundTripsOnRandomBytesAndText()
    {
        var random = new Random(3);
        for (int trial = 0; trial < 300; trial++)
        {
            int symbols = 1 + random.Next(trial % 2 == 0 ? 3 : 250);
            var data = new byte[trial < 3 ? trial : random.Next(200)];
            for (int i = 0; i < data.Length; i++)
            {
                data[i] = (byte)random.Next(symbols);
            }

            int window = 1 + random.Next(64), longest = 1 + random.Next(20);
            Assert.Equal(data, Lz77.Decompress<byte>(Lz77.Compress<byte>(data, window, longest).AsSpan()));
            Assert.Equal(data, Lz78.Decompress<byte>(Lz78.Compress<byte>(data).AsSpan()));
            Assert.Equal(data, Lzw.Decompress(Lzw.Compress(data).AsSpan()));

            var text = string.Concat(data.Select(b => (char)('a' + b % 26)));
            Assert.Equal(text, string.Concat(Lz77.Decompress<char>(Lz77.Compress(text).AsSpan())));
            Assert.Equal(text, string.Concat(Lz78.Decompress<char>(Lz78.Compress(text).AsSpan())));
        }
    }

    [Fact]
    public void KnownTokens()
    {
        // "aaaa": one literal a, then three more copied from distance 1 (the copy overlaps itself)
        var tokens = Lz77.Compress("aaaa");
        Assert.Equal(2, tokens.Length);
        Assert.Equal(1, tokens[1].Distance);
        Assert.Equal(3, tokens[1].Length);
        Assert.False(tokens[1].HasNext);
        // LZW of "ababab" over the alphabet ab: a, b, ab (code 2), ab
        Assert.Equal([0, 1, 2, 2], Lzw.Compress("ababab", "ab").ToArray());
        Assert.Throws<ArgumentException>(() => Lzw.Compress("abc", "ab"));
        Assert.ThrowsAny<ArgumentException>(() => Lzw.Decompress([0, 999], "ab".AsSpan()));
    }

    [Fact]
    public void WrongSourcesAreRejected()
    {
        Assert.ThrowsAny<ArgumentException>(() => DiscreteSource.Of(new Rational(1, 2), new Rational(1, 3)));
        Assert.ThrowsAny<ArgumentException>(() => DiscreteSource.Of(Rational.One, Rational.Zero));
        Assert.ThrowsAny<ArgumentException>(() => DiscreteSource.Of(('a', new Rational(1, 2)), ('a', new Rational(1, 2))));
        var source = DiscreteSource.Of(new Rational(1, 2), new Rational(1, 2));
        Assert.ThrowsAny<ArgumentException>(() => source.Huffman(1));
        Assert.ThrowsAny<ArgumentException>(() => source.Arithmetic([2]));
        Assert.ThrowsAny<ArgumentException>(() => source.ArithmeticDecode(Rational.One, 1));
        Assert.ThrowsAny<ArgumentException>(() => source.EntropyValue(1_000_000));
        Assert.True(source.EntropyValue(1000).IsOne);
    }
}

public class ModulationTests
{
    [Theory]
    [InlineData(2)]
    [InlineData(4)]
    [InlineData(8)]
    [InlineData(16)]
    public void PhaseShiftAndSquarePointsAreGrayLabelled(int order)
    {
        Assert.Equal(LabellingStatus.Gray, Constellation.PhaseShift(order).Labelling);
        Assert.Equal(LabellingStatus.Gray, Constellation.SquareQam(order is 2 or 8 ? 64 : order).Labelling);
    }

    [Fact]
    public void GeometryIsExact()
    {
        // 16-QAM on -3,-1,1,3: mean energy 10, minimum distance 2
        var qam = Constellation.SquareQam(16);
        Assert.Equal("10", qam.MeanEnergy.Simplify().ToString());
        Assert.Equal("4", qam.MinimumDistanceSquared.Simplify().ToString());
        var own = Constellation.Of((0, 0), (1, 0), (2, 0), (3, 0));
        Assert.Equal(LabellingStatus.NotGray, own.Labelling);
        Assert.Equal(LabellingStatus.NoBitLabels, Constellation.Of((0, 0), (1, 0), (0, 1)).Labelling);
        Assert.Equal(1, own.Detect(new Rational(5, 4), Rational.Zero));
    }

    [Fact]
    public void BinaryPhaseShiftTail()
    {
        // Eb/N0 = 50 gives Q(10) = 7.6198530241605260...e-24, the tail of the normal distribution ten deviations out
        var rate = Constellation.Bpsk.BitErrorRate(SignalToNoise.PerBit(50));
        Assert.Equal(ErrorRateKind.Exact, rate.Kind);
        Assert.Equal(1, rate.Value.ToDouble() / 7.619853024160526e-24, 1e-12);
    }

    [Theory]
    [InlineData(2, false)]
    [InlineData(4, true)]
    [InlineData(16, true)]
    [InlineData(64, true)]
    [InlineData(8, false)]
    [InlineData(16, false)]
    public void ErrorRatesAgreeWithASimulation(int order, bool square)
    {
        var constellation = square ? Constellation.SquareQam(order) : Constellation.PhaseShift(order);
        var ratio = SignalToNoise.PerBit(4);
        var symbol = constellation.SymbolErrorRate(ratio);
        var bit = constellation.BitErrorRate(ratio);

        var context = EvaluationContext.Empty.WithDigits(20);
        var points = constellation.Points.Select(p => (I: p.I.Evaluate(context).ToDouble(), Q: p.Q.Evaluate(context).ToDouble())).ToArray();
        int bits = BitOperations.Log2((uint)order);
        double sigma = Math.Sqrt(constellation.MeanEnergy.Evaluate(context).ToDouble() / (2 * 4 * bits));
        var random = new Random(2027);
        const int Trials = 400_000;
        int symbolErrors = 0, bitErrors = 0;
        for (int t = 0; t < Trials; t++)
        {
            int sent = random.Next(order);
            double radius = sigma * Math.Sqrt(-2 * Math.Log(1 - random.NextDouble())), angle = 2 * Math.PI * random.NextDouble();
            int received = constellation.Detect(points[sent].I + radius * Math.Cos(angle), points[sent].Q + radius * Math.Sin(angle));
            symbolErrors += received == sent ? 0 : 1;
            bitErrors += BitOperations.PopCount((uint)(received ^ sent));
        }

        // five standard deviations of a binomial proportion; bit errors of one symbol are not independent, hence no divisor
        double Tolerance(double p) => 5 * Math.Sqrt(Math.Max(p, 1e-5) / Trials);
        double symbolRate = (double)symbolErrors / Trials, bitRate = (double)bitErrors / (Trials * bits);
        if (symbol.Kind == ErrorRateKind.Exact)
        {
            Assert.Equal(symbol.Value.ToDouble(), symbolRate, Tolerance(symbol.Value.ToDouble()));
            Assert.Equal(bit.Value.ToDouble(), bitRate, Tolerance(bit.Value.ToDouble()));
        }
        else
        {
            Assert.Equal(ErrorRateKind.UpperBound, symbol.Kind);
            Assert.Equal(ErrorRateKind.Approximation, bit.Kind);
            Assert.True(symbolRate <= symbol.Value.ToDouble() + Tolerance(symbol.Value.ToDouble()));
        }
    }

    [Fact]
    public void LinkBudgetAndCapacities()
    {
        // kTB with k = 1.380649e-23 J/K, 290 K and 1 MHz is 4.0038821e-15 W
        var budget = LinkBudget.Of(1, 1_000_000, 290, PowerRatio.Decibels(-100), PowerRatio.Linear(2));
        Assert.Equal(Rational.Parse("40038821") / Rational.Pow(10, 22), budget.NoisePower);
        // received 2e-10 W over that noise: about 49951.5
        var context = EvaluationContext.Empty.WithDigits(20);
        Assert.Equal(2e-10 / 4.0038821e-15, budget.SignalToNoiseRatio.Evaluate(context).ToDouble(), 1e-6);
        Assert.Equal(1e6 * Math.Log2(1 + 2e-10 / 4.0038821e-15), budget.Capacity.Evaluate(context).ToDouble(), 1e-3);
        // 1/2 log2(1 + 3) = 1 bit per use
        Assert.Equal(1, ChannelCapacity.Gaussian(3).Evaluate(context).ToDouble(), 1e-15);
        Assert.ThrowsAny<ArgumentException>(() => LinkBudget.Of(-1, 1, 1));
        Assert.ThrowsAny<ArgumentException>(() => LinkBudget.Of(1, 1, 0));
    }

    [Fact]
    public void RaisedCosineHasNoInterferenceAtTheSymbolInstants()
    {
        var pulse = new RaisedCosine(1, new Rational(1, 2));
        var context = EvaluationContext.Empty.WithDigits(30);
        Assert.Equal(1, pulse.At(0).Evaluate(context).ToDouble(), 1e-15);
        for (int k = 1; k < 5; k++)
        {
            Assert.Equal(0, pulse.At(k).Evaluate(context).ToDouble(), 1e-15);
        }

        // at t = T/(2 beta) = T the formula is 0/0; with beta = 1/4 the point is t = 2T
        var other = new RaisedCosine(1, new Rational(1, 4));
        double near = other.At(new Rational(2_000_001, 1_000_000)).Evaluate(context).ToDouble();
        Assert.Equal(near, other.At(2).Evaluate(context).ToDouble(), 1e-5);
        Assert.Equal(new Rational(3, 4), pulse.Bandwidth);

        var symbols = Enumerable.Range(0, 40).Select(i => (Rational)(i * 7 % 3 == 0 ? 1 : -1)).ToArray();
        var eye = EyeDiagram.Of(pulse, symbols);
        // at the sampling instant every trace is the symbol itself
        Assert.Equal(2, eye.Opening(), 1e-9);
        Assert.True(eye.Opening(eye.SamplesPerSymbol / 4) < 2);
    }

    [Fact]
    public void WrongRatiosAreRejected()
    {
        Assert.Throws<InvalidOperationException>(() => Constellation.Bpsk.BitErrorRate(default));
        Assert.ThrowsAny<ArgumentException>(() => SignalToNoise.PerBit(0));
        Assert.ThrowsAny<ArgumentException>(() => Constellation.Bpsk.BitErrorRate(SignalToNoise.PerBit(1), 101));
        Assert.ThrowsAny<ArgumentException>(() => Constellation.Bpsk.BitErrorRate(SignalToNoise.PerBit(1), 0));
        Assert.Equal(ErrorRateKind.Exact, Constellation.Bpsk.BitErrorRate(SignalToNoise.PerBit(1), 100).Kind);
        Assert.ThrowsAny<ArgumentException>(() => Constellation.SquareQam(8));
        Assert.ThrowsAny<ArgumentException>(() => Constellation.PhaseShift(1));
        Assert.ThrowsAny<ArgumentException>(() => Constellation.Of((0, 0), (0, 0)));
        Assert.ThrowsAny<ArgumentException>(() => new RaisedCosine(0, Rational.Zero));
        Assert.ThrowsAny<ArgumentException>(() => new RaisedCosine(1, 2));
        Assert.ThrowsAny<ArgumentException>(() => Constellation.Bpsk.Detect(double.NaN, 0));
    }
}
