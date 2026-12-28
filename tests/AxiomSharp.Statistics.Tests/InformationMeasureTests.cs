using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Statistics;

namespace AxiomSharp.Statistics.Tests;

public class InformationMeasureTests
{
    private static Rational Q(int a, int b) => new(a, b);

    private static Rational Exact(AxiomSharp.Core.Expressions.Expression e) => e.Evaluate(EvaluationContext.Empty);

    private static double Value(AxiomSharp.Core.Expressions.Expression e) => Exact(e).ToDouble();

    [Fact]
    public void DyadicEntropyIsRationalAndHuffmanReachesIt()
    {
        Rational[] p = [Q(1, 2), Q(1, 4), Q(1, 8), Q(1, 8), 0];
        Assert.Equal(Q(7, 4), Exact(InformationMeasures.Entropy(p)));
        Assert.Equal(Q(7, 8), Exact(InformationMeasures.Entropy(p, AxiomSharp.Core.Expressions.Expression.Constant(4))));
        Assert.Equal(Rational.Zero, Exact(InformationMeasures.Entropy([1, 0])));
        var code = InformationMeasures.HuffmanCode([Q(1, 2), Q(1, 4), Q(1, 8), Q(1, 8)]);
        Assert.Equal(Q(7, 4), code.ExpectedLength);
        Assert.Equal([1, 2, 3, 3], code.Words.Select(w => w.Length));
        foreach (var word in code.Words)
        {
            Assert.Single(code.Words, other => other.StartsWith(word, StringComparison.Ordinal));
        }
    }

    [Fact]
    public void HuffmanIsOptimalAmongAllKraftLengths()
    {
        Rational[] p = [Q(5, 16), Q(1, 4), Q(3, 16), Q(1, 8), Q(1, 8)];
        var best = (Rational)100;
        for (int mask = 0; mask < 1024 * 4; mask++)
        {
            var lengths = Enumerable.Range(0, 5).Select(i => 1 + (mask >> (2 * i)) % 4).ToArray();
            if (lengths.Sum(l => 16 >> l) <= 16)
            {
                var expected = Enumerable.Range(0, 5).Aggregate(Rational.Zero, (s, i) => s + p[i] * lengths[i]);
                best = expected < best ? expected : best;
            }
        }

        Assert.Equal(best, InformationMeasures.HuffmanCode(p).ExpectedLength);
        Assert.Equal([""], InformationMeasures.HuffmanCode([1]).Words);
        Assert.Equal(2, InformationMeasures.HuffmanCode([1, 0]).Words.Distinct().Count());
    }

    [Fact]
    public void JointConditionalAndMutualInformation()
    {
        Rational[,] independent = { { Q(1, 12), Q(1, 4) }, { Q(1, 6), Q(1, 2) } };
        Assert.Equal(Rational.Zero, Exact(InformationMeasures.MutualInformation(independent)));
        Rational[,] joint = { { Q(1, 2), Q(1, 6) }, { 0, Q(1, 3) } };
        double H(params double[] p) => -p.Where(x => x > 0).Sum(x => x * Math.Log2(x));
        double hxy = H(0.5, 1.0 / 6, 1.0 / 3), hx = H(2.0 / 3, 1.0 / 3), hy = H(0.5, 0.5);
        Assert.Equal(hxy, Value(InformationMeasures.JointEntropy(joint)), 1e-12);
        Assert.Equal(hxy - hx, Value(InformationMeasures.ConditionalEntropy(joint)), 1e-12);
        Assert.Equal(hx + hy - hxy, Value(InformationMeasures.MutualInformation(joint)), 1e-12);
        var ten = AxiomSharp.Core.Expressions.Expression.Constant(10);
        Assert.Equal(hxy * Math.Log10(2), Value(InformationMeasures.JointEntropy(joint, ten)), 1e-12);
    }

    [Fact]
    public void KullbackLeiblerAndInvalidInput()
    {
        var d = InformationMeasures.KullbackLeibler([Q(1, 2), Q(1, 2), 0], [Q(1, 4), Q(1, 4), Q(1, 2)]);
        Assert.False(d.IsInfinite);
        Assert.Equal(Rational.One, Exact(d.Value!));
        var infinite = InformationMeasures.KullbackLeibler([Q(1, 2), Q(1, 2)], [1, 0]);
        Assert.True(infinite.IsInfinite);
        Assert.Null(infinite.Value);
        Assert.Throws<ArgumentException>(() => InformationMeasures.Entropy([]));
        Assert.Throws<ArgumentException>(() => InformationMeasures.Entropy([Q(1, 2)]));
        Assert.Throws<ArgumentException>(() => InformationMeasures.Entropy([1], AxiomSharp.Core.Expressions.Expression.Constant(1)));
        Assert.Throws<ArgumentException>(() => InformationMeasures.KullbackLeibler([1], [1, 0]));
    }
}
