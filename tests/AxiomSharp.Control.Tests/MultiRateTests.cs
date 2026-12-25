using AxiomSharp.Control;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.LinearAlgebra;

namespace AxiomSharp.Control.Tests;

public class MultiRateTests
{
    private static Rational[] Row(Matrix m, int i) => [.. Enumerable.Range(0, m.Columns).Select(j => m[i, j].Evaluate(new Dictionary<string, Rational>()))];

    private static Rational Dot(Rational[] a, IReadOnlyList<Rational> b) => a.Zip(b, (x, y) => x * y).Aggregate(Rational.Zero, (s, v) => s + v);

    private static DiscreteStateSpace Plant => new(
        Matrix.Parse("[[1,1/2],[-1/3,1/4]]"), Matrix.Parse("[[0],[1]]"), Matrix.Parse("[[1,2]]"), Matrix.Parse("[[5]]"), new Rational(1, 10));

    [Fact]
    public void HeldInputMatchesTheFastSimulation()
    {
        var slow = Plant.Resample(3);
        Assert.Equal(new Rational(3, 10), slow.SampleTime);
        Rational[] u = [1, -2, 3, 0, 7];
        Rational[] x0 = [1, -1];
        // the fast model driven by each slow value three times, read at every third sample
        var fast = Plant.Simulate(x0, [.. u.SelectMany(v => new[] { v, v, v })]);
        Assert.Equal([.. fast.Where((_, k) => k % 3 == 0)], slow.Simulate(x0, u));
    }

    [Fact]
    public void LiftedModelMatchesTheFastSimulation()
    {
        var slow = Plant.Lift(3);
        Assert.Equal((3, 3, 2), (slow.Inputs, slow.Outputs, slow.States));
        Rational[] u = [1, -2, 3, 0, 7, 4, -1, 2, 6];
        Rational[] x = [1, -1];
        var fast = Plant.Simulate(x, u);
        for (int block = 0; block < 3; block++)
        {
            var w = u.Skip(3 * block).Take(3).ToArray();
            for (int i = 0; i < 3; i++)
            {
                Assert.Equal(fast[3 * block + i], Dot(Row(slow.C, i), x) + Dot(Row(slow.D, i), w));
            }

            x = [Dot(Row(slow.A, 0), x) + Dot(Row(slow.B, 0), w), Dot(Row(slow.A, 1), x) + Dot(Row(slow.B, 1), w)];
        }
    }

    [Fact]
    public void TwoRateLoopAtTheSlowRate()
    {
        // integrator x+ = x + u/10 sampled fast, gain K held over 5 fast steps: slow x+ = (1 - K/2) x + (K/2) r, stable for 0 < K < 4
        var plant = DiscreteTransferFunction.Of([1], [10, -10], new Rational(1, 10));
        var model = new DiscreteStateSpace(Matrix.Parse("[[1]]"), Matrix.Parse("[[1/10]]"), Matrix.Parse("[[1]]"), Matrix.Parse("[[0]]"), plant.SampleTime);
        Assert.Equal(plant, model.ToTransferFunction());
        var slow = model.Resample(5).ToTransferFunction();
        Assert.Equal(DiscreteTransferFunction.Of([1], [2, -2], new Rational(1, 2)), slow);
        var three = DiscreteTransferFunction.Of([3], [1], slow.SampleTime);
        var five = DiscreteTransferFunction.Of([5], [1], slow.SampleTime);
        Assert.True((three * slow).Feedback().IsStable);
        Assert.False((five * slow).Feedback().IsStable);
    }

    [Fact]
    public void FactorIsChecked()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Plant.Resample(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => Plant.Lift(17));
    }
}
