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

public class SlowControllerLoopTests
{
    private static Matrix M(string s) => Matrix.Parse(s);

    [Fact]
    public void DynamicControllerHeldOverThreeFastPeriodsMatchesTheSignals()
    {
        // fast plant with feed-through, Ts = 1: x+ = x/2 + u, y = x + u; slow controller, Ts = 3: w+ = w/3 + y, v = w + y/4
        var plant = new DiscreteStateSpace(M("[[1/2]]"), M("[[1]]"), M("[[1]]"), M("[[1]]"), 1);
        var controller = new DiscreteStateSpace(M("[[1/3]]"), M("[[1]]"), M("[[1]]"), M("[[1/4]]"), 3);
        var loop = plant.LiftedFeedback(controller);
        Assert.Equal((2, 3, 3), (loop.States, loop.Inputs, loop.Outputs));
        Assert.Equal(3, loop.SampleTime);

        Rational[] r = [1, 0, 2, -1, 3, 0, 4, 1, 1];
        var lifted = loop.Simulate([0, 0], [.. r.Chunk(3).Select(c => (IReadOnlyList<Rational>)c)]);

        // by hand: the controller reads y at the first fast instant of a period and holds u = r - v for three of them
        Rational x = 0, w = 0;
        var expected = new List<Rational>();
        for (int j = 0; j < 3; j++)
        {
            // at that instant y = x + r - v and v = w + y/4, so y = (x + r - w) / (1 + 1/4)
            Rational y0 = (x + r[3 * j] - w) * new Rational(4, 5);
            Rational v = w + y0 / 4;
            for (int i = 0; i < 3; i++)
            {
                Rational u = r[3 * j + i] - v;
                expected.Add(x + u);
                x = x / 2 + u;
            }

            w = w / 3 + y0;
        }

        Assert.Equal(expected, lifted.SelectMany(block => block));
    }

    [Fact]
    public void StaticGainHeldAgreesWithResampleAtTheSlowInstants()
    {
        // integrator x+ = x + u/10, gain 3 held over 5 periods: the first output of a period follows Resample(5) with feedback 3
        var plant = new DiscreteStateSpace(M("[[1]]"), M("[[1/10]]"), M("[[1]]"), M("[[0]]"), 1);
        var loop = plant.LiftedFeedback(M("[[3]]"), 5);
        var slow = plant.Resample(5).Feedback(M("[[3]]"));
        Assert.Equal(slow.A.ToString(), loop.A.ToString());
        Assert.Equal(5, loop.SampleTime);
        Assert.True(loop.IsStable);
        Assert.False(plant.LiftedFeedback(M("[[5]]"), 5).IsStable);   // 1 - 5/2 lies outside the unit circle
    }

    [Fact]
    public void RatesAndShapesAreChecked()
    {
        var plant = new DiscreteStateSpace(M("[[1]]"), M("[[1]]"), M("[[1]]"), M("[[0]]"), 2);
        var odd = new DiscreteStateSpace(M("[[0]]"), M("[[1]]"), M("[[1]]"), M("[[0]]"), 3);
        var wide = new DiscreteStateSpace(M("[[0]]"), M("[[1,1]]"), M("[[1]]"), M("[[0,0]]"), 4);
        // T = lcm(2, 3) = 6 holds three instants of the plant
        Assert.Equal((3, 3), (plant.LiftedFeedback(odd).Inputs, (int)plant.LiftedFeedback(odd).SampleTime.Numerator / 2));
        Assert.Throws<ArgumentOutOfRangeException>(() => plant.LiftedFeedback(odd, 2));
        Assert.Throws<ArgumentOutOfRangeException>(() => plant.LiftedFeedback(odd, 0, -1));
        Assert.Throws<ArgumentException>(() => plant.LiftedFeedback(wide));
        Assert.Throws<ArgumentException>(() => plant.LiftedFeedback(M("[[1,1]]"), 2));
        Assert.Throws<ArgumentOutOfRangeException>(() => plant.LiftedFeedback(M("[[1]]"), 17));
    }
}

public class GeneralRateLoopTests
{
    private static Matrix M(string s) => Matrix.Parse(s);

    // the original loop of two scalar first-order blocks, walked instant by instant on the grid 'step'
    private static List<Rational> Walk(
        (Rational A, Rational B, Rational C, Rational D, Rational Period, Rational Offset) g,
        (Rational A, Rational B, Rational C, Rational D, Rational Period, Rational Offset) h,
        Rational step, Rational[] reference, int sigma)
    {
        Rational x = 0, xh = 0, y = 0, v = 0;
        var outputs = new List<Rational>();
        int used = 0;
        for (int t = 0; used < reference.Length; t++)
        {
            var time = t * step;
            bool own = time >= g.Offset && ((time - g.Offset) / g.Period).IsInteger;
            bool other = time >= h.Offset && ((time - h.Offset) / h.Period).IsInteger;
            if (own && other)
            {
                // y = C x + D (r + s (C_H x_H + D_H y)), solved for y
                y = (g.C * x + g.D * (reference[used] + sigma * h.C * xh)) / (1 - sigma * g.D * h.D);
                v = h.C * xh + h.D * y;
                x = g.A * x + g.B * (reference[used] + sigma * v);
                xh = h.A * xh + h.B * y;
            }
            else if (own)
            {
                var u = reference[used] + sigma * v;
                y = g.C * x + g.D * u;
                x = g.A * x + g.B * u;
            }
            else if (other)
            {
                v = h.C * xh + h.D * y;
                xh = h.A * xh + h.B * y;
            }

            if (own)
            {
                outputs.Add(y);
                used++;
            }
        }

        return outputs;
    }

    private static DiscreteStateSpace Block((Rational A, Rational B, Rational C, Rational D, Rational Period, Rational Offset) s) =>
        new(M($"[[{s.A}]]"), M($"[[{s.B}]]"), M($"[[{s.C}]]"), M($"[[{s.D}]]"), s.Period);

    private static void Check(
        (Rational A, Rational B, Rational C, Rational D, Rational Period, Rational Offset) g,
        (Rational A, Rational B, Rational C, Rational D, Rational Period, Rational Offset) h,
        Rational step, int samples, bool positive = false)
    {
        var loop = Block(g).LiftedFeedback(Block(h), g.Offset, h.Offset, positive);
        int block = loop.Inputs, periods = 4;
        Rational[] r = [.. Enumerable.Range(0, block * periods).Select(k => (Rational)((k * 7 % 5) - 2 + (k % 3)))];
        var lifted = loop.Simulate([.. Enumerable.Repeat(Rational.Zero, loop.States)], [.. r.Chunk(block).Select(c => (IReadOnlyList<Rational>)c)]);
        Assert.Equal(samples, block);
        Assert.Equal(Walk(g, h, step, r, positive ? 1 : -1), lifted.SelectMany(o => o));
    }

    private static Rational Q(int n, int d) => new(n, d);

    [Fact]
    public void FastBlockInTheFeedbackPathOfASlowOne() =>
        // the forward block has period 3, the feedback block period 1: one sample of the forward block per common period
        Check((Q(1, 2), 1, 1, Q(1, 3), 3, 0), (Q(1, 4), 1, 2, Q(1, 5), 1, 0), 1, samples: 1);

    [Fact]
    public void RationalRatioIsLiftedToTheCommonPeriod() =>
        // periods 2 and 3 meet every 6: three samples of the first block, two of the second
        Check((Q(1, 2), 1, 1, Q(1, 3), 2, 0), (Q(1, 4), 1, 2, Q(1, 5), 3, 0), 1, samples: 3);

    [Fact]
    public void FractionalRatioWithPositiveFeedback() =>
        // periods 3/4 and 1/2 meet every 3/2
        Check((Q(1, 2), 1, 1, Q(1, 3), Q(3, 4), 0), (Q(1, 4), 1, 1, Q(1, 5), Q(1, 2), 0), Q(1, 4), samples: 2, positive: true);

    [Fact]
    public void OffsetsBetweenTheSamplers()
    {
        // both offsets positive: both held outputs cross the period boundary
        Check((Q(1, 2), 1, 1, Q(1, 3), 2, Q(1, 2)), (Q(1, 4), 1, 2, Q(1, 5), 3, 1), Q(1, 2), samples: 3);
        // only the feedback block is shifted; the instants never coincide
        Check((Q(1, 2), 1, 1, 1, 2, 0), (Q(1, 4), 1, 2, 1, 2, 1), 1, samples: 1);
        // only the forward block is shifted
        Check((Q(1, 2), 1, 1, Q(1, 3), 3, 2), (Q(1, 4), 1, 2, Q(1, 5), 1, 0), 1, samples: 1);
    }

    [Fact]
    public void HeldOutputsBecomeStates()
    {
        var g = Block((Q(1, 2), 1, 1, 0, 2, 0));
        var h = Block((Q(1, 4), 1, 2, 0, 3, 0));
        Assert.Equal(2, g.LiftedFeedback(h).States);
        Assert.Equal(3, g.LiftedFeedback(h, 1).States);
        Assert.Equal(4, g.LiftedFeedback(h, 1, 1).States);
    }

    [Fact]
    public void PeriodsAreChecked()
    {
        var g = Block((1, 1, 1, 0, 1, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => g.LiftedFeedback(Block((1, 1, 1, 0, 17, 0))));
        Assert.Throws<ArgumentOutOfRangeException>(() => g.LiftedFeedback(Block((1, 1, 1, 0, 2, 0)), Q(1, 1009)));
        // D D_H = -1 with negative feedback leaves y = ... - y * (-1): no solution
        Assert.Throws<InvalidOperationException>(() => Block((1, 1, 1, 1, 1, 0)).LiftedFeedback(Block((1, 1, 1, -1, 2, 0))));
    }
}
