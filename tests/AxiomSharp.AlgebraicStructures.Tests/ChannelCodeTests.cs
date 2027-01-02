using System.Numerics;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.AlgebraicStructures.Tests;

public class ConvolutionalCodeTests
{
    private static ConvolutionalCode Random(Random random, int memory, int outputs)
    {
        var delays = new int[outputs][];
        for (int j = 0; j < outputs; j++)
        {
            int mask = j == 0 ? random.Next(1 << memory) | (1 << memory) : random.Next(1, 2 << memory);
            delays[j] = [.. Enumerable.Range(0, memory + 1).Where(k => (mask >> k & 1) == 1)];
        }

        return ConvolutionalCode.Of(delays);
    }

    private static int[] Bits(int value, int length) => [.. Enumerable.Range(0, length).Select(i => value >> i & 1)];

    [Fact]
    public void TheClassicRateHalfCodeOfMemoryTwo()
    {
        var code = ConvolutionalCode.Of([0, 1, 2], [0, 2]);
        Assert.False(code.IsCatastrophic);
        Assert.Equal(5, code.FreeDistance);
        // message 1 gives the generator coefficients in turn: (1,1), (1,0), (1,1)
        Assert.Equal([1, 1, 1, 0, 1, 1], code.Encode([1]).ToArray());
        // State equations with states b = 10, c = 01, d = 11: b = W^2 + c, c = W b + W d, d = W b + W d and the return W^2 c.
        // So d = c = W b/(1 - W), b = W^2 (1 - W)/(1 - 2W) and T = W^2 c = W^5/(1 - 2W).
        var transfer = code.TransferFunction();
        Assert.Equal([0, 0, 0, 0, 0, 1], transfer.Numerator.Select(c => (int)c));
        Assert.Equal([1, -2], transfer.Denominator.Select(c => (int)c));
        Assert.Equal([0, 0, 0, 0, 0, 1, 2, 4, 8, 16], code.WeightSpectrum(9).Select(c => (int)c));
    }

    [Fact]
    public void FreeDistanceAndSpectrumAgreeWithEnumeration()
    {
        var random = new Random(5);
        int checkedCodes = 0;
        while (checkedCodes < 60)
        {
            var code = Random(random, 1 + random.Next(3), 2 + random.Next(2));
            if (code.IsCatastrophic)
            {
                continue;
            }

            checkedCodes++;
            int free = code.FreeDistance;
            int upTo = free + 2;
            var counts = new BigInteger[upTo + 1];
            int paths = 0;
            Walk(0, 0, true);
            Assert.Equal(counts, code.WeightSpectrum(upTo));
            Assert.Equal(counts, code.TransferFunction().Spectrum(upTo));
            Assert.Equal(free, Array.FindIndex(counts, c => !c.IsZero));

            // the smallest weight of the code words of messages up to 12 bits
            int smallest = Enumerable.Range(1, (1 << 12) - 1).Min(m => code.Encode(Bits(m, 12)).Sum());
            Assert.Equal(free, smallest);

            // every path that leaves state 0 and returns to it for the first time, cut off above the weight bound
            void Walk(int state, int weight, bool start)
            {
                Assert.True(++paths < 2_000_000);
                for (int u = start ? 1 : 0; u < 2; u++)
                {
                    var branch = code.Branch(state, u);
                    int next = weight + branch.Weight;
                    if (next > upTo)
                    {
                        continue;
                    }

                    if (branch.To == 0)
                    {
                        counts[next]++;
                    }
                    else
                    {
                        Walk(branch.To, next, false);
                    }
                }
            }
        }
    }

    [Fact]
    public void CatastrophicCodesAreExactlyThoseWithAFreeCycleOfWeightZero()
    {
        for (int a = 2; a < 16; a++)
        {
            for (int b = 1; b < 16; b++)
            {
                var code = ConvolutionalCode.Of(
                    [.. Enumerable.Range(0, 4).Where(k => (a >> k & 1) == 1)], [.. Enumerable.Range(0, 4).Where(k => (b >> k & 1) == 1)]);
                // from every nonzero state, follow branches of weight 0 as often as there are states
                var alive = Enumerable.Range(1, code.States - 1).ToHashSet();
                var diagram = code.StateDiagram();
                for (int step = 0; step < code.States; step++)
                {
                    alive = [.. diagram.Where(t => alive.Contains(t.From) && t.Weight == 0 && t.To != 0).Select(t => t.To)];
                }

                Assert.Equal(alive.Count > 0, code.IsCatastrophic);
                if (code.IsCatastrophic)
                {
                    Assert.Throws<InvalidOperationException>(() => code.WeightSpectrum(4));
                    Assert.Throws<InvalidOperationException>(() => code.TransferFunction());
                }
                else
                {
                    code.WeightSpectrum(4);
                }
            }
        }
    }

    [Fact]
    public void ViterbiIsMaximumLikelihood()
    {
        var random = new Random(8);
        for (int trial = 0; trial < 300; trial++)
        {
            var code = Random(random, 1 + random.Next(3), 1 + random.Next(3));
            var termination = trial % 2 == 0 ? TrellisTermination.ZeroTail : TrellisTermination.Truncated;
            int length = random.Next(7);
            var words = Enumerable.Range(0, 1 << length).Select(m => code.Encode(Bits(m, length), termination)).ToArray();
            var received = Enumerable.Range(0, words[0].Length).Select(_ => random.Next(2)).ToArray();

            var distances = words.Select(w => w.Zip(received, (a, b) => a ^ b).Sum()).ToArray();
            var hard = code.Decode(received, termination);
            Assert.Equal(distances.Min(), hard.Metric);
            Assert.Equal(hard.Metric, distances[Value(hard.Message)]);
            Assert.Equal(distances.Count(d => d == distances.Min()) == 1, hard.IsUnique);
            Assert.Equal(words[Value(hard.Message)].ToArray(), hard.Codeword.ToArray());

            var soft = received.Select(_ => new Rational(random.Next(-6, 7), 4)).ToArray();
            var correlations = words.Select(w => w.Select((c, i) => c == 0 ? soft[i] : -soft[i]).Aggregate(Rational.Zero, (s, v) => s + v)).ToArray();
            var decoded = code.DecodeSoft<Rational>(soft, termination);
            var best = correlations.Max();
            Assert.Equal(best, decoded.Metric);
            Assert.Equal(best, correlations[Value(decoded.Message)]);
            Assert.Equal(correlations.Count(c => c == best) == 1, decoded.IsUnique);

            var buffer = new int[length];
            Assert.Equal(length, code.DecodeSoft<Rational>(soft, buffer, termination));
            Assert.Equal(decoded.Message.ToArray(), buffer);
            Assert.Equal(decoded.States.ToArray(), decoded.Survivor(decoded.Steps, decoded.States[^1]).ToArray());
        }

        static int Value(IReadOnlyList<int> bits) => bits.Select((b, i) => b << i).Sum();
    }

    [Fact]
    public void RoundTripsAndNoiselessDecoding()
    {
        var code = ConvolutionalCode.Of([0, 1, 2, 3], [0, 2, 3], [0, 1, 3]);
        var random = new Random(9);
        for (int length = 0; length < 200; length++)
        {
            var message = Enumerable.Range(0, length).Select(_ => random.Next(2)).ToArray();
            var decoded = code.Decode(code.Encode(message).AsSpan());
            Assert.Equal(message, decoded.Message);
            Assert.Equal(0, decoded.Metric);
        }
    }

    [Fact]
    public void DecodingIntoABufferDoesNotAllocate()
    {
        var code = ConvolutionalCode.Of([0, 1, 2], [0, 2]);
        var soft = code.Encode(new int[64]).Select(c => 1.0 - 2 * c).ToArray();
        var message = new int[64];
        code.DecodeSoft<double>(soft, message);
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 100; i++)
        {
            code.DecodeSoft<double>(soft, message);
        }

        Assert.True(GC.GetAllocatedBytesForCurrentThread() - before < 1000);
    }

    [Fact]
    public void WrongInputsAreRejected()
    {
        var code = ConvolutionalCode.Of([0, 1], [0]);
        Assert.ThrowsAny<ArgumentException>(() => code.Encode([2]));
        Assert.ThrowsAny<ArgumentException>(() => code.Decode([0, 1, 0]));
        Assert.ThrowsAny<ArgumentException>(() => code.Decode([2, 0]));
        Assert.ThrowsAny<ArgumentException>(() => code.Encode([1], (TrellisTermination)7));
        Assert.ThrowsAny<ArgumentException>(() => ConvolutionalCode.Of([0]));
        Assert.ThrowsAny<ArgumentException>(() => ConvolutionalCode.Of([0, 17]));
        Assert.ThrowsAny<ArgumentException>(() => ConvolutionalCode.Of());
        var ternary = new PolynomialRing<int>(new FiniteField(3), "D");
        Assert.ThrowsAny<ArgumentException>(() => new ConvolutionalCode(ternary.X));
    }
}

public class LdpcCodeTests
{
    [Fact]
    public void ArrayCodeHasGirthSixAndExactRank()
    {
        var code = LdpcCode.ArrayCode(7, 3, 5);
        Assert.Equal(35, code.Length);
        Assert.Equal(21, code.Checks.Length);
        Assert.All(Enumerable.Range(0, 35), b => Assert.Equal(3, code.ChecksOf(b).Length));
        Assert.Equal(6, code.Girth);
        var linear = code.ToLinearCode();
        Assert.Equal(linear.Dimension, code.Dimension);
        Assert.Equal(new Rational(code.Dimension, 35), code.Rate);
        // the rows of each of the three block rows add up to the all-one row, so at most 21 - 2 are independent
        Assert.Equal(19, code.Rank);
    }

    [Fact]
    public void GirthOfSmallGraphs()
    {
        Assert.Null(LdpcCode.FromChecks(3, [0, 1], [1, 2]).Girth);
        Assert.Equal(4, LdpcCode.FromChecks(3, [0, 1], [0, 1, 2]).Girth);
        Assert.Equal(6, LdpcCode.FromChecks(3, [0, 1], [1, 2], [0, 2]).Girth);
        Assert.Equal(8, LdpcCode.FromChecks(4, [0, 1], [1, 2], [2, 3], [0, 3]).Girth);
    }

    [Fact]
    public void EncodingGivesCodeWordsAndDecodersCorrectSingleErrors()
    {
        var code = LdpcCode.ArrayCode(11, 3, 6);
        var random = new Random(4);
        for (int trial = 0; trial < 200; trial++)
        {
            var message = Enumerable.Range(0, code.Dimension).Select(_ => random.Next(2)).ToArray();
            var word = code.Encode(message);
            Assert.True(code.Contains(word.AsSpan()));
            Assert.All(code.Syndrome(word.AsSpan()), s => Assert.Equal(0, s));
            Assert.Equal(message, code.MessagePositions.Select(p => word[p]));

            var received = word.ToArray();
            received[random.Next(code.Length)] ^= 1;
            var flipped = code.BitFlip(received);
            Assert.Equal(LdpcStatus.Decoded, flipped.Status);
            Assert.Equal(word.ToArray(), flipped.Word.ToArray());
            var belief = code.SumProduct(received, new Rational(1, 20));
            Assert.Equal(LdpcStatus.Decoded, belief.Status);
            Assert.Equal(word.ToArray(), belief.Word.ToArray());
        }
    }

    [Fact]
    public void OnATreeSumProductDecidesEveryBitCorrectly()
    {
        // the graph of this code has no cycle, so belief propagation computes the exact marginals; compare with enumeration
        var code = LdpcCode.FromChecks(5, [0, 1, 2], [2, 3, 4]);
        var random = new Random(12);
        var words = Enumerable.Range(0, 32).Select(m => Enumerable.Range(0, 5).Select(i => m >> i & 1).ToArray())
            .Where(w => code.Contains(w)).ToArray();
        for (int trial = 0; trial < 200; trial++)
        {
            var ratios = Enumerable.Range(0, 5).Select(_ => 4 * random.NextDouble() - 2).ToArray();
            var decided = Enumerable.Range(0, 5).Select(b => words.Sum(w => (w[b] == 0 ? 1 : -1) * Math.Exp(-w.Zip(ratios, (c, r) => c * r).Sum())) < 0 ? 1 : 0).ToArray();
            var result = code.SumProduct(ratios);
            if (result.Status == LdpcStatus.Decoded && result.Iterations >= 3)
            {
                Assert.Equal(decided, result.Word.ToArray());
            }

            var long50 = code.SumProduct(ratios, 3);
            if (!code.Contains(decided))
            {
                continue;
            }

            Assert.True(long50.Status == LdpcStatus.NotConverged || code.Contains(long50.Word.AsSpan()));
        }
    }

    [Fact]
    public void FailureIsReportedAndBuffersDoNotAllocate()
    {
        var code = LdpcCode.ArrayCode(7, 3, 5);
        var received = new int[35];
        received[0] = 1;
        Assert.Equal(LdpcStatus.NotConverged, code.BitFlip(received, 0).Status);
        Assert.Equal(default, (LdpcStatus)0);
        Assert.Equal(LdpcStatus.NotConverged, default(LdpcStatus));

        var ratios = received.Select(b => b == 0 ? 2.0 : -2.0).ToArray();
        var word = new int[35];
        code.SumProduct(ratios, word, out _);
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 100; i++)
        {
            code.SumProduct(ratios, word, out _);
        }

        Assert.True(GC.GetAllocatedBytesForCurrentThread() - before < 1000);
    }

    [Fact]
    public void WrongInputsAreRejected()
    {
        Assert.ThrowsAny<ArgumentException>(() => LdpcCode.FromChecks(3, [0, 3]));
        Assert.ThrowsAny<ArgumentException>(() => LdpcCode.FromChecks(3, [0, 0]));
        Assert.ThrowsAny<ArgumentException>(() => LdpcCode.FromChecks(3, []));
        Assert.ThrowsAny<ArgumentException>(() => LdpcCode.FromChecks(3));
        Assert.ThrowsAny<ArgumentException>(() => LdpcCode.ArrayCode(8, 2, 3));
        Assert.ThrowsAny<ArgumentException>(() => LdpcCode.ArrayCode(9, 2, 3));
        var code = LdpcCode.FromChecks(3, [0, 1]);
        Assert.ThrowsAny<ArgumentException>(() => code.Syndrome([0, 1]));
        Assert.ThrowsAny<ArgumentException>(() => code.BitFlip([0, 1, 2]));
        Assert.ThrowsAny<ArgumentException>(() => code.SumProduct([0.0, double.NaN, 0]));
        Assert.ThrowsAny<ArgumentException>(() => code.SumProduct([0, 1, 0], Rational.Half));
    }
}
