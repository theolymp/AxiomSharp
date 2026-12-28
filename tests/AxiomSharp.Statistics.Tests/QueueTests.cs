using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Statistics;

namespace AxiomSharp.Statistics.Tests;

public class QueueTests
{
    private static Rational Q(int a, int b) => new(a, b);

    [Fact]
    public void TextbookFormulasForOneServer()
    {
        var f = Queues.MM1(2, 3);
        Assert.Equal(Q(1, 3), f.EmptyProbability);
        Assert.Equal((Rational)2, f.MeanInSystem);           // rho / (1 - rho)
        Assert.Equal(Q(4, 3), f.MeanInQueue);
        Assert.Equal(Rational.One, f.MeanTimeInSystem);      // 1 / (mu - lambda)
        Assert.Equal(Q(2, 3), f.MeanWaitingTime);
        Assert.Equal(Q(2, 3), f.WaitingProbability);
        Assert.Equal(Q(4, 27), Queues.MMcProbability(2, 3, 1, 2));
    }

    [Fact]
    public void ManyServersMatchATruncatedBirthDeathChain()
    {
        var f = Queues.MMc(5, 2, 3);
        const int size = 40;
        var births = Enumerable.Repeat((Rational)5, size).ToList();
        var deaths = Enumerable.Range(1, size).Select(k => (Rational)(2 * Math.Min(k, 3))).ToList();
        var pi = ContinuousTimeMarkovChain.BirthDeath(births, deaths).StationaryDistributions[0];
        double rho = 5.0 / 6;
        // the truncated chain is the infinite one conditioned on at most 40 customers
        double p0 = f.EmptyProbability.ToDouble(), lost = Math.Pow(rho, 38);
        Assert.Equal(p0, pi[0].ToDouble(), 2 * lost * p0);
        Assert.Equal(Queues.MMcProbability(5, 2, 3, 4) / Queues.MMcProbability(5, 2, 3, 0), pi[4] / pi[0]);
        double lq = Enumerable.Range(0, 400).Sum(n => Math.Max(0, n - 3) * Queues.MMcProbability(5, 2, 3, n).ToDouble());
        Assert.Equal(lq, f.MeanInQueue.ToDouble(), 1e-9);
        // a = 5/2: P0 = 4/89, L_q = 625/178
        Assert.Equal(Q(4, 89), f.EmptyProbability);
        Assert.Equal(Q(625, 178), f.MeanInQueue);
    }

    [Fact]
    public void FiniteCapacityMatchesTheChain()
    {
        foreach (var (lambda, mu) in new[] { (3, 4), (4, 4), (7, 2) })
        {
            var f = Queues.MM1K(lambda, mu, 4);
            var pi = ContinuousTimeMarkovChain.BirthDeath(Enumerable.Repeat((Rational)lambda, 4).ToList(), Enumerable.Repeat((Rational)mu, 4).ToList())
                .StationaryDistributions[0];
            Assert.Equal(pi[0], f.EmptyProbability);
            Assert.Equal(pi[4], f.BlockingProbability);
            Assert.Equal(Enumerable.Range(0, 5).Aggregate(Rational.Zero, (s, n) => s + n * pi[n]), f.MeanInSystem);
            Assert.Equal(Enumerable.Range(1, 4).Aggregate(Rational.Zero, (s, n) => s + (n - 1) * pi[n]), f.MeanInQueue);
        }

        Assert.Equal(Q(1, 5), Queues.MM1K(4, 4, 4).EmptyProbability);
        Assert.Equal(Rational.Zero, Queues.MM1K(1, 1, 1).MeanInQueue);
    }

    [Fact]
    public void UnstableAndInvalidInput()
    {
        Assert.Throws<InvalidOperationException>(() => Queues.MM1(3, 3));
        Assert.Throws<InvalidOperationException>(() => Queues.MMc(7, 2, 3));
        Assert.Throws<ArgumentException>(() => Queues.MM1(0, 3));
        Assert.Throws<ArgumentOutOfRangeException>(() => Queues.MMc(1, 1, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => Queues.MM1K(1, 1, 0));
    }

    [Fact]
    public void GeneratorChecksStationaryAndHittingTimes()
    {
        var chain = new ContinuousTimeMarkovChain(new Rational[,] { { -2, 2, 0 }, { 1, -4, 3 }, { 0, 0, 0 } });
        Assert.Equal([0, 0, 1], chain.StationaryDistributions[0]);
        // t0 = 1/2 + t1, t1 = 1/4 + t0/4
        Assert.Equal([Q(1, 1), Q(1, 2), 0], chain.ExpectedHittingTimes(2));
        // state 2 is absorbing, so state 0 is missed from states 1 and 2 with positive probability
        Assert.Equal([0, null, null], chain.ExpectedHittingTimes(0));
        Assert.Equal(Q(3, 4), chain.EmbeddedChain[1, 2]);
        var two = new ContinuousTimeMarkovChain(new Rational[,] { { -1, 1 }, { 2, -2 } });
        Assert.Equal([Q(2, 3), Q(1, 3)], two.StationaryDistributions[0]);
        Assert.Throws<ArgumentException>(() => new ContinuousTimeMarkovChain(new Rational[,] { { -1, 2 }, { 0, 0 } }));
        Assert.Throws<ArgumentException>(() => new ContinuousTimeMarkovChain(new Rational[,] { { 1, -1 }, { 0, 0 } }));
    }
}
