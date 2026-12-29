using System.Numerics;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Statistics;
using Xunit;

namespace AxiomSharp.Statistics.Tests;

public class HiddenMarkovModelTests
{
    private static Rational R(long n, long d) => new(n, d);

    private static readonly Rational[] Pi = [R(3, 5), R(2, 5)];
    private static readonly Rational[,] A = { { R(7, 10), R(3, 10) }, { R(2, 5), R(3, 5) } };
    private static readonly Rational[,] B = { { R(1, 2), R(2, 5), R(1, 10) }, { R(1, 10), R(3, 10), R(3, 5) } };
    private static readonly int[] Observed = [0, 1, 2, 2, 0];

    // second route: sum over all state paths
    private static List<(int[] Path, Rational P)> Paths()
    {
        var list = new List<(int[], Rational)>();
        for (int code = 0; code < 1 << Observed.Length; code++)
        {
            var path = Enumerable.Range(0, Observed.Length).Select(t => (code >> t) & 1).ToArray();
            var p = Pi[path[0]] * B[path[0], Observed[0]];
            for (int t = 1; t < path.Length; t++)
            {
                p *= A[path[t - 1], path[t]] * B[path[t], Observed[t]];
            }

            list.Add((path, p));
        }

        return list;
    }

    private static Rational Total(IEnumerable<(int[] Path, Rational P)> paths) => paths.Aggregate(Rational.Zero, (s, x) => s + x.P);

    [Fact]
    public void ForwardBackwardViterbiAndSmoothingMatchEnumeration()
    {
        var model = new HiddenMarkovModel(Pi, A, B);
        var paths = Paths();
        var likelihood = Total(paths);
        Assert.Equal(likelihood, model.Likelihood(Observed));
        var beta = model.Backward(Observed);
        Assert.Equal(likelihood, (Pi[0] * B[0, 0] * beta[0][0]) + (Pi[1] * B[1, 0] * beta[0][1]));
        var best = paths.MaxBy(x => x.P);
        var viterbi = model.Viterbi(Observed);
        Assert.Equal(best.P, viterbi.Probability);
        Assert.Equal(best.Path, viterbi.Path);
        Assert.True(viterbi.IsUnique);
        var gamma = model.Smooth(Observed);
        for (int t = 0; t < Observed.Length; t++)
        {
            Assert.Equal(Total(paths.Where(x => x.Path[t] == 0)) / likelihood, gamma[t][0]);
        }
    }

    [Fact]
    public void BaumWelchStepUsesExpectedCountsAndRaisesTheLikelihood()
    {
        var model = new HiddenMarkovModel(Pi, A, B);
        var next = model.BaumWelchStep(Observed);
        var paths = Paths();
        Rational from = Rational.Zero, both = Rational.Zero;
        foreach (var (path, p) in paths)
        {
            for (int t = 0; t + 1 < path.Length; t++)
            {
                from += path[t] == 0 ? p : 0;
                both += path[t] == 0 && path[t + 1] == 1 ? p : 0;
            }
        }

        Assert.Equal(both / from, next.Transition[0, 1]);
        Assert.True(next.Likelihood(Observed) >= model.Likelihood(Observed));
    }

    [Fact]
    public void TiesAreCountedAndImpossibleObservationsRejected()
    {
        var half = R(1, 2);
        var model = new HiddenMarkovModel([half, half], new[,] { { half, half }, { half, half } }, new Rational[,] { { 1, 0 }, { 1, 0 } });
        var viterbi = model.Viterbi([0, 0, 0]);
        Assert.Equal(new BigInteger(8), viterbi.PathCount);
        Assert.False(viterbi.IsUnique);
        Assert.Equal(Rational.Zero, model.Likelihood([1]));
        Assert.Throws<InvalidOperationException>(() => model.Viterbi([1]));
        Assert.Throws<InvalidOperationException>(() => model.Smooth([1]));
        Assert.Throws<ArgumentException>(() => model.Forward([2]));
    }
}
