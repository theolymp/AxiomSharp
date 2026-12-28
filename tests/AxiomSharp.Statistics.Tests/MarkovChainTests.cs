using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Statistics;

namespace AxiomSharp.Statistics.Tests;

public class MarkovChainTests
{
    private static Rational Q(int a, int b) => new(a, b);

    // 0 transient, {1,2} periodic with period 2, {3} absorbing, 4 transient without a way back
    private static MarkovChain Mixed() => new(new Rational[,]
    {
        { Q(1, 4), Q(1, 4), 0, Q(1, 2), 0 },
        { 0, 0, 1, 0, 0 },
        { 0, 1, 0, 0, 0 },
        { 0, 0, 0, 1, 0 },
        { 1, 0, 0, 0, 0 },
    });

    [Fact]
    public void ClassesPeriodsAndStationaryDistributions()
    {
        var chain = Mixed();
        Assert.Equal(4, chain.Classes.Count);
        Assert.Equal([1, 2, 3], chain.RecurrentStates);
        Assert.Equal([0, 4], chain.TransientStates);
        Assert.Equal(2, chain.ClassOf(1).Period);
        Assert.Equal(1, chain.ClassOf(3).Period);
        Assert.Equal(1, chain.ClassOf(0).Period);
        Assert.Null(chain.ClassOf(4).Period);
        var pi = chain.StationaryDistributions;
        Assert.Equal(2, pi.Count);
        Assert.Equal([0, Q(1, 2), Q(1, 2), 0, 0], pi[0]);
        Assert.Equal([0, 0, 0, 1, 0], pi[1]);
        Assert.Equal((Rational)2, chain.MeanReturnTime(1));
        Assert.Equal(Rational.One, chain.MeanReturnTime(3));
        Assert.Null(chain.MeanReturnTime(0));
    }

    [Fact]
    public void AbsorptionAgreesWithHighPowers()
    {
        var chain = Mixed();
        var absorption = chain.AbsorptionProbabilities();
        Assert.Equal(Q(1, 3), absorption.Probabilities[0, 0]);
        Assert.Equal(Q(2, 3), absorption.Probabilities[0, 1]);
        Assert.Equal(Q(1, 3), absorption.Probabilities[1, 0]);
        var p = chain.TransitionProbabilities(80);
        Assert.True(Rational.Abs(p[0, 3] - Q(2, 3)) < Q(1, 1_000_000_000));
        Assert.Equal([Q(4, 3), 0, 0, 0, Q(7, 3)], chain.ExpectedAbsorptionTimes());
        Assert.Equal([Q(1, 3), 1, 1, 0, Q(1, 3)], chain.HittingProbabilities(1));
        Assert.Equal([null, 0, 1, null, null], chain.ExpectedHittingTimes(1));
    }

    [Fact]
    public void GamblersRuinAndNStepProbabilities()
    {
        var chain = new MarkovChain(new Rational[,]
        {
            { 1, 0, 0, 0, 0 },
            { Q(1, 2), 0, Q(1, 2), 0, 0 },
            { 0, Q(1, 2), 0, Q(1, 2), 0 },
            { 0, 0, Q(1, 2), 0, Q(1, 2) },
            { 0, 0, 0, 0, 1 },
        });
        Assert.Equal([0, Q(1, 4), Q(1, 2), Q(3, 4), 1], chain.HittingProbabilities(4));
        Assert.Equal([0, 3, 4, 3, 0], chain.ExpectedAbsorptionTimes());
        var direct = chain.TransitionProbabilities(1);
        for (int step = 1; step < 6; step++)
        {
            var next = new Rational[5, 5];
            for (int i = 0; i < 5; i++)
            {
                for (int j = 0; j < 5; j++)
                {
                    for (int k = 0; k < 5; k++)
                    {
                        next[i, j] += direct[i, k] * chain[k, j];
                    }
                }
            }

            direct = next;
        }

        Assert.Equal(direct, chain.TransitionProbabilities(6));
        Assert.Equal(Rational.One, chain.TransitionProbabilities(0)[2, 2]);
        Assert.Equal([Q(1, 2), 0, Q(1, 2), 0, 0], chain.DistributionAfter([0, 1, 0, 0, 0], 1));
    }

    [Fact]
    public void BoundaryAndInvalidInput()
    {
        var single = new MarkovChain(new Rational[,] { { 1 } });
        Assert.True(single.IsIrreducible);
        Assert.Equal([Rational.One], single.StationaryDistributions[0]);
        Assert.Empty(single.TransientStates);
        Assert.Empty(single.AbsorptionProbabilities().TransientStates);
        var cycle = new MarkovChain(new Rational[,] { { 0, 1, 0 }, { 0, 0, 1 }, { 1, 0, 0 } });
        Assert.Equal(3, cycle.ClassOf(0).Period);
        Assert.Equal([Q(1, 3), Q(1, 3), Q(1, 3)], cycle.StationaryDistributions[0]);
        Assert.Throws<ArgumentException>(() => new MarkovChain(new Rational[0, 0]));
        Assert.Throws<ArgumentException>(() => new MarkovChain(new Rational[,] { { Q(1, 2) } }));
        Assert.Throws<ArgumentException>(() => new MarkovChain(new Rational[,] { { 2, -1 }, { 0, 1 } }));
        Assert.Throws<ArgumentException>(() => new MarkovChain(new Rational[1, 2]));
        Assert.Throws<ArgumentOutOfRangeException>(() => single.TransitionProbabilities(-1));
        Assert.Throws<ArgumentException>(() => single.HittingProbabilities());
        Assert.Throws<ArgumentOutOfRangeException>(() => single.HittingProbabilities(1));
    }
}
