using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Calculus;
using AxiomSharp.Units.Quantities;

namespace AxiomSharp.Biology.Tests;

public class NerveTests
{
    private static double D(Expression e) => e.Evaluate(40).ToDouble();

    private static LeakyNeuron Neuron() => new(10.Megaohms(), 1.Nanofarads(), (-50).Millivolts(), (-65).Millivolts(), 2.Milliseconds(), (-70).Millivolts());

    [Fact]
    public void NernstAndGoldmanMatchTheFormulaInDoubles()
    {
        var k = Ion.Of(1, 400, 20);
        var na = Ion.Of(1, 50, 440);
        var cl = Ion.Of(-1, 52, 560);
        const double rt = 8.31446261815324 * 293.15 / 96485.33212331001;

        Assert.Equal(rt * Math.Log(20.0 / 400), D(MembranePotential.Nernst(k, 20.Celsius()).Value), 1e-12);
        Assert.Equal(-rt * Math.Log(560.0 / 52), D(MembranePotential.Nernst(cl, 20.Celsius()).Value), 1e-12);

        var expected = rt * Math.Log((20 + 0.04 * 440 + 0.45 * 52) / (400 + 0.04 * 50 + 0.45 * 560));
        var goldman = MembranePotential.Goldman(20.Celsius(), (k, 1), (na, new Rational(1, 25)), (cl, new Rational(9, 20)));
        Assert.Equal(expected, D(goldman.Value), 1e-12);

        // one permeating ion: Goldman is Nernst
        var only = MembranePotential.Goldman(20.Celsius(), (k, 1), (na, 0));
        Assert.Equal(D(MembranePotential.Nernst(k, 20.Celsius()).Value), D(only.Value), 1e-15);
    }

    [Fact]
    public void MembraneInputsAreChecked()
    {
        var calcium = Ion.Of(2, 1, 2);
        Assert.Throws<ArgumentOutOfRangeException>(() => Ion.Of(0, 1, 2));
        Assert.Throws<ArgumentOutOfRangeException>(() => Ion.Of(1, 0, 2));
        Assert.Contains("monovalent", Assert.Throws<ArgumentException>(() => MembranePotential.Goldman(300, (calcium, 1))).Message);
        Assert.Throws<ArgumentException>(() => MembranePotential.Goldman(300));
        Assert.Throws<ArgumentOutOfRangeException>(() => MembranePotential.Nernst(calcium, 0));
    }

    // integrates the membrane equation until the threshold: the independent route to the closed forms
    private static double Crossing(double start, double current, double duration)
    {
        var run = AdaptiveIntegrator.Integrate<double>((_, y, dy) => dy[0] = (-(y[0] + 0.070) + 1e7 * current) / 0.01, 0, [start], duration,
            new IntegrationOptions<double> { RelativeTolerance = 1e-12, AbsoluteTolerance = 1e-14 },
            new CrossingEvent<double>((_, y) => y[0] + 0.050, CrossingDirection.Rising, 1));
        return run.Events.IsEmpty ? double.PositiveInfinity : run.Events[0].Time;
    }

    [Fact]
    public void ClosedFormsMatchNumericalIntegration()
    {
        var neuron = Neuron();
        var result = neuron.Drive(3.Nanoamperes());

        Assert.Equal(FiringStatus.Fires, result.Status);
        Assert.Equal(2e-9, D(neuron.Rheobase.Value), 1e-18);
        Assert.Equal(Crossing(-0.070, 3e-9, 1), D(result.FirstSpike!.Value), 1e-9);
        Assert.Equal(0.002 + Crossing(-0.065, 3e-9, 1), D(result.Interval!.Value), 1e-9);
        Assert.Equal(1 / D(result.Interval.Value), D(result.Rate.Value), 1e-9);
        Assert.Equal(3e-9, D(neuron.CurrentFor(result.Rate.Value).Value), 1e-18);
    }

    [Fact]
    public void BelowTheRheobaseIsSilentAndLettersGiveConditions()
    {
        var neuron = Neuron();
        foreach (var current in new Rational[] { 0, new(1, 1_000_000_000), new(2, 1_000_000_000) })
        {
            var silent = neuron.Drive(current);
            Assert.Equal(FiringStatus.Silent, silent.Status);
            Assert.Null(silent.FirstSpike);
        }

        var i = Var.New();
        var symbolic = neuron.Drive(i);
        Assert.Single(symbolic.Conditions);
        Assert.Equal(D(neuron.Drive(new Rational(3, 1_000_000_000)).FirstSpike!.Value),
            symbolic.FirstSpike!.Value.Evaluate(40, ("i", new Rational(3, 1_000_000_000))).ToDouble(), 1e-12);
        Assert.Throws<ArgumentOutOfRangeException>(() => neuron.Drive(0, (-50).Millivolts()));
        Assert.Throws<ArgumentOutOfRangeException>(() => neuron.CurrentFor(500));
        Assert.Throws<ArgumentOutOfRangeException>(() => new LeakyNeuron(1, 1, 0, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new LeakyNeuron(-1, 1, 1, 0));
    }

    [Fact]
    public void SpikesUnderSteppedCurrentMatchSimulation()
    {
        var neuron = Neuron();
        (double Current, double Duration)[] steps = [(3e-9, 0.030), (0, 0.005), (1e-9, 0.010), (5e-9, 0.020)];
        var train = neuron.Spikes((3.Nanoamperes(), 30.Milliseconds()), (0, 5.Milliseconds()), (1.Nanoamperes(), 10.Milliseconds()),
            (5.Nanoamperes(), 20.Milliseconds()));

        // the same by integration: restart at every spike and at every step
        var expected = new List<double>();
        double v = -0.070, clock = 0, blocked = 0;
        var options = new IntegrationOptions<double> { RelativeTolerance = 1e-12, AbsoluteTolerance = 1e-14 };
        foreach (var (current, duration) in steps)
        {
            var now = clock;
            var end = clock + duration;
            while (now < end)
            {
                if (blocked > now)
                {
                    now = Math.Min(blocked, end);
                    continue;
                }

                var run = AdaptiveIntegrator.Integrate<double>((_, y, dy) => dy[0] = (-(y[0] + 0.070) + 1e7 * current) / 0.01, now, [v], end,
                    options, new CrossingEvent<double>((_, y) => y[0] + 0.050, CrossingDirection.Rising, 1));
                if (run.Events.IsEmpty)
                {
                    (now, v) = (end, run.States[^1][0]);
                }
                else
                {
                    now = run.Events[0].Time;
                    expected.Add(now);
                    (v, blocked) = (-0.065, now + 0.002);
                }
            }

            clock = end;
        }

        Assert.Equal(expected.Count, train.Count);
        for (int k = 0; k < expected.Count; k++)
        {
            Assert.Equal(expected[k], D(train.Times[k].Value), 1e-9);
        }

        Assert.Equal(v, D(train.FinalVoltage.Value), 1e-9);
    }

    [Fact]
    public void HopfPointsChangeTheStability()
    {
        var model = new FitzHughNagumo(new Rational(7, 10), new Rational(4, 5), new Rational(2, 25));
        var window = model.Hopf();

        Assert.Equal(HopfStatus.TwoPoints, window.Status);
        Assert.Empty(window.Conditions);

        // v^2 = 1 - 0.08*0.8 = 117/125 and I = (v + a)/b - v + v^3/3
        var v = Math.Sqrt(0.936);
        double Current(double x) => (x + 0.7) / 0.8 - x + x * x * x / 3;
        Assert.Equal(Current(-v), D(window.Onset!.Current), 1e-12);
        Assert.Equal(Current(v), D(window.Offset!.Current), 1e-12);
        Assert.Equal(Math.Sqrt(0.08 * (1 - 0.08 * 0.64)), D(window.Onset.AngularFrequency), 1e-12);

        // the amplitude of the orbit: at rest below the onset, large inside the window
        double Swing(double current)
        {
            var run = model.System(Rational.FromDouble(current)).Compile<double>().Trajectory(600, (model.V, -1.2), (model.W, -0.6));
            var late = run.Times.Select((t, k) => (t, k)).Where(p => p.t > 400).Select(p => run[model.V][p.k]).ToList();
            return late.Max() - late.Min();
        }

        Assert.True(Swing(D(window.Onset.Current) - 0.05) < 0.05);
        Assert.True(Swing(D(window.Onset.Current) + 0.1) > 2);
        Assert.True(Swing(D(window.Offset.Current) + 0.05) < 0.05);
    }

    [Fact]
    public void HopfStatusesAndLetters()
    {
        Assert.Equal(HopfStatus.NoTraceZero, new FitzHughNagumo(0, 2, 1).Hopf().Status);
        Assert.Equal(HopfStatus.Touching, new FitzHughNagumo(0, 2, new Rational(1, 2)).Hopf().Status);
        Assert.Equal(HopfStatus.NoImaginaryPair, new FitzHughNagumo(0, 4, new Rational(1, 5)).Hopf().Status);
        var e = Var.New();
        Assert.Equal(3, new FitzHughNagumo(new Rational(7, 10), new Rational(4, 5), e).Hopf().Conditions.Length);
        Assert.Throws<ArgumentOutOfRangeException>(() => new FitzHughNagumo(0, 0, 1));
        Assert.Throws<ArgumentException>(() => new FitzHughNagumo(Expression.Variable("v"), 1, 1));
    }

    [Fact]
    public void SingularRatesTakeTheirLimit()
    {
        var cell = HodgkinHuxley.SquidAxonSample;
        var opening = cell.MGate.Opening;

        Assert.Equal(1000, D(opening.At((-40).Millivolts()).Value), 1e-12);
        Assert.Equal(100, D(cell.NGate.Opening.At((-55).Millivolts()).Value), 1e-12);
        var compiled = cell.Compile<double>(0);
        var rate = new double[4];
        foreach (var offset in new[] { -1e-3, -2e-6, -1e-6, -1e-12, 0, 1e-12, 1e-6, 2e-6, 1e-3 })
        {
            // m = 0, so the rate of m is the opening rate
            compiled(0, [-0.040 + offset, 0, 0, 0], rate);
            var x = offset / 0.010;
            var exact = offset == 0 ? 1000 : D(opening.At(Rational.FromDouble(-0.040 + offset)).Value);
            Assert.Equal(exact, rate[1], 1e-6);
            Assert.Equal(1000 * (1 + x / 2), rate[1], 1000 * x * x / 10 + 1e-6);
        }
    }

    // classic Runge-Kutta with a fixed step: an integrator that shares nothing with the adaptive one
    private static List<double> SpikesByRungeKutta(double step, double seconds)
    {
        var cell = HodgkinHuxley.SquidAxonSample;
        var f = cell.Compile<double>(10.MicroamperesPerSquareCentimeter());
        var y = cell.StartState<double>().ToArray();
        var spikes = new List<double>();
        var (k1, k2, k3, k4, z) = (new double[4], new double[4], new double[4], new double[4], new double[4]);
        int count = (int)Math.Round(seconds / step);
        for (int i = 0; i < count; i++)
        {
            var before = y[0];
            f(0, y, k1);
            for (int j = 0; j < 4; j++)
            {
                z[j] = y[j] + step / 2 * k1[j];
            }

            f(0, z, k2);
            for (int j = 0; j < 4; j++)
            {
                z[j] = y[j] + step / 2 * k2[j];
            }

            f(0, z, k3);
            for (int j = 0; j < 4; j++)
            {
                z[j] = y[j] + step * k3[j];
            }

            f(0, z, k4);
            for (int j = 0; j < 4; j++)
            {
                y[j] += step / 6 * (k1[j] + 2 * k2[j] + 2 * k3[j] + k4[j]);
            }

            if (before < 0 && y[0] >= 0)
            {
                spikes.Add((i + before / (before - y[0])) * step);
            }
        }

        return spikes;
    }

    [Fact]
    public void HodgkinHuxleySpikesSurviveStepHalving()
    {
        var run = HodgkinHuxley.SquidAxonSample.Simulate(10.MicroamperesPerSquareCentimeter(), 100.Milliseconds());
        var coarse = SpikesByRungeKutta(10e-6, 0.1);
        var fine = SpikesByRungeKutta(5e-6, 0.1);

        Assert.Equal(7, run.SpikeCount);
        Assert.Equal(run.SpikeCount, coarse.Count);
        Assert.Equal(run.SpikeCount, fine.Count);
        var halving = coarse.Zip(fine, (a, b) => Math.Abs(a - b)).Max();
        var adaptive = run.SpikeTimes.Zip(fine, (a, b) => Math.Abs(a - b)).Max();

        // quoted in the module page; the crossing is interpolated linearly in the fixed-step run
        Assert.True(halving < 2e-6, $"halving {halving:E2}");
        Assert.True(adaptive < 2e-6, $"adaptive {adaptive:E2}");
    }

    [Fact]
    public void HodgkinHuxleyRestsWithoutCurrentAndEveryParameterCanBeChanged()
    {
        var cell = HodgkinHuxley.SquidAxonSample;
        var quiet = cell.Simulate(0, 30.Milliseconds());
        var blocked = (cell with { SodiumConductance = 0 }).Simulate(10.MicroamperesPerSquareCentimeter(), 30.Milliseconds());

        Assert.Equal(0, quiet.SpikeCount);
        Assert.Equal(-0.065, quiet.Voltage[^1], 1e-4);
        Assert.Equal(0, blocked.SpikeCount);
        Assert.Equal(quiet.Times.Length, quiet[cell.MGate].Length);
        Assert.Throws<KeyNotFoundException>(() => quiet[new IonGate(cell.MGate.Opening, cell.MGate.Closing)]);
        Assert.Throws<ArgumentOutOfRangeException>(() => cell with { Capacitance = 0 });
        Assert.Throws<ArgumentOutOfRangeException>(() => cell with { LeakConductance = -1 });
        Assert.Throws<ArgumentOutOfRangeException>(() => GateRate.Sigmoid(1, 0, 0));
    }

    // lambda^2 V'' = V by finite differences with V(0) = 1: independent of cosh and sinh
    private static (double[] V, double Step) Difference(double length, CableEnd end, int cells)
    {
        var h = length / cells;
        var diagonal = new double[cells + 1];
        var right = new double[cells + 1];
        var load = new double[cells + 1];
        for (int i = 1; i <= cells; i++)
        {
            diagonal[i] = -2 - h * h;
        }

        double[] lower = new double[cells + 1], upper = new double[cells + 1];
        for (int i = 1; i <= cells; i++)
        {
            (lower[i], upper[i]) = (1, 1);
        }

        if (end == CableEnd.Sealed)
        {
            lower[cells] = 2;
        }
        else
        {
            (diagonal[cells], lower[cells]) = (1, 0);
        }

        right[1] = -1;
        for (int i = 2; i <= cells; i++)
        {
            var factor = lower[i] / diagonal[i - 1];
            diagonal[i] -= factor * upper[i - 1];
            right[i] -= factor * right[i - 1];
        }

        load[0] = 1;
        load[cells] = right[cells] / diagonal[cells];
        for (int i = cells - 1; i >= 1; i--)
        {
            load[i] = (right[i] - upper[i] * load[i + 1]) / diagonal[i];
        }

        return (load, h);
    }

    [Theory]
    [InlineData(CableEnd.Sealed)]
    [InlineData(CableEnd.Clamped)]
    public void FiniteCableMatchesFiniteDifferences(CableEnd end)
    {
        var cable = new NerveCable(2.Micrometers(), 20000.OhmSquareCentimeters(), 100.OhmCentimeters(), 1.MicrofaradsPerSquareCentimeter());
        var lambda = D(cable.LengthConstant.Value);
        Assert.Equal(Math.Sqrt(2 * 2e-6 / 2), lambda * 1, 1e-12);
        Assert.Equal(0.02, D(cable.TimeConstant.Value), 1e-15);
        var length = Rational.FromDouble(1.5 * lambda);
        var (v, h) = Difference(1.5, end, 2000);

        foreach (var index in new[] { 500, 1000, 2000 })
        {
            var x = Rational.FromDouble(index * h * lambda);
            Assert.Equal(v[index], D(cable.Attenuation(x, length, end)), 1e-6);
        }

        // the current into the cable is -V'(0)/r_i
        var slope = (-3 * v[0] + 4 * v[1] - v[2]) / (2 * h * lambda);
        var axial = 1.0 / (Math.PI * 4e-12);
        Assert.Equal(1, -axial / slope / D(cable.InputResistance(length, end).Value), 1e-5);
        Assert.Equal(D(cable.SemiInfiniteInputResistance.Value), 2 * D(cable.InfiniteInputResistance.Value), 1e-6);
        Assert.Equal(Math.Exp(-1.5), D(cable.Attenuation(length)), 1e-12);
        Assert.Throws<ArgumentOutOfRangeException>(() => cable.Attenuation(length + length, length, end));
        Assert.Throws<ArgumentOutOfRangeException>(() => cable.InputResistance(length, default));
    }
}
