using AxiomSharp.Calculus;
using AxiomSharp.Core.Solving;
using AxiomSharp.Dynamics;

namespace AxiomSharp.Docs.Tests;

public class DynamicsExamples
{
    [Fact]
    public void NumericalFlow()
    {
        #region NumericalFlow
        var x = Var.New();
        var y = Var.New();
        var mu = Var.New();
        var vanDerPol = new DynamicalSystem((x, y), (y, mu * (1 - x * x) * y - x)).Compile<double>((mu, 1));

        var run = vanDerPol.Trajectory(30, (x, 0.1), (y, 0));        // from near rest to the cycle
        var portrait = run.Phase(x, y, 1000);                        // points to draw

        // the maxima of x: y = x' goes from positive to negative
        var section = vanDerPol.Poincare(y, CrossingDirection.Falling, 30, 400, (x, 0.1), (y, 0));
        double amplitude = section[x][^1];                           // about 2.00862
        double period = section.ReturnTimes[^1];                     // about 6.66329

        var exponent = vanDerPol.LargestLyapunovExponent(500, 100, (x, 0.1), (y, 0));   // about 0
        #endregion

        Assert.Equal(1000, portrait.Length);
        Assert.Equal(0.1, portrait[0].X);
        Assert.Equal(SectionStatus.Complete, section.Status);
        Assert.Equal(2.00862, amplitude, 1e-5);
        Assert.Equal(6.66329, period, 1e-5);
        Assert.Equal(0, exponent.Value, 0.01);
    }

    [Fact]
    public void NumericalMap()
    {
        #region NumericalMap
        var x = Var.New();
        var r = Var.New();
        var logistic = new IteratedMap((x, r * x * (1 - x)));

        var diagram = logistic.BifurcationDiagram<double>(r, 2.8, 4, 600, 1000, 200, (x, 0.3));
        var points = diagram.Points(x);                              // (r, x) pairs to draw

        var chaos = logistic.Compile<double>((r, 4)).LargestLyapunovExponent(200_000, 100, (x, 0.3));    // about ln 2
        var cycle = logistic.Compile<double>((r, 3.2)).LargestLyapunovExponent(10_000, 1000, (x, 0.3));  // ln(0.16) / 2
        #endregion

        Assert.Equal(600 * 200, points.Length);
        Assert.Equal(Math.Log(2), chaos.Value, 0.01);
        Assert.Equal(Math.Log(0.16) / 2, cycle.Value, 1e-9);
    }

    [Fact]
    public void LotkaVolterra()
    {
        #region LotkaVolterra
        var x = Var.New();                                   // prey
        var y = Var.New();                                   // predators
        var a = Var.New(Domain.PositiveReals);
        var b = Var.New(Domain.PositiveReals);
        var c = Var.New(Domain.PositiveReals);
        var d = Var.New(Domain.PositiveReals);
        var model = new DynamicalSystem((x, a * x - b * x * y), (y, -c * y + d * x * y));

        var fixedPoints = model.FixedPoints();               // (0, 0) and (c/d, a/b)
        var coexistence = model.At((x, c / d), (y, a / b));  // LinearCentre, Undecided

        var h = d * x - c * Fn.Ln(x) + b * y - a * Fn.Ln(y);
        var check = model.Check(h);                          // Holds: h is constant along every solution
        var proved = coexistence.Decide(h);                  // Centre, Stable: h has a strict minimum there
        #endregion

        Assert.Equal(SolutionStatus.Complete, fixedPoints.Status);
        Assert.Equal(2, fixedPoints.Points.Length);
        Assert.Equal((FixedPointShape.LinearCentre, FixedPointStability.Undecided), (coexistence.Shape, coexistence.Stability));
        Assert.Equal(FlowVerdict.Holds, check.Verdict);
        Assert.Equal((FixedPointShape.Centre, FixedPointStability.Stable), (proved.Shape, proved.Stability));
    }

    [Fact]
    public void DampedPendulum()
    {
        #region DampedPendulum
        var angle = Var.New();
        var speed = Var.New();
        var pendulum = new DynamicalSystem((angle, speed), (speed, -Fn.Sin(angle) - speed / 2));

        var rest = pendulum.FixedPoints().Families[0];       // angle = k pi, speed = 0
        var hanging = rest.At(0);                            // Focus, AsymptoticallyStable
        var upright = rest.At(1);                            // Saddle, Unstable
        var period = rest.Periods[0];                        // 2: the type depends on the parity of k
        #endregion

        Assert.Equal((FixedPointShape.Focus, FixedPointStability.AsymptoticallyStable), (hanging.Shape, hanging.Stability));
        Assert.Equal((FixedPointShape.Saddle, FixedPointStability.Unstable), (upright.Shape, upright.Stability));
        Assert.Equal(2, period);
    }

    [Fact]
    public void Undamped()
    {
        #region Hamiltonian
        var q = Var.New();
        var p = Var.New();
        var pendulum = new DynamicalSystem((q, p), (p, -Fn.Sin(q)));

        var test = pendulum.Hamiltonian();                   // Holds: H = p^2/2 - cos q
        var bottom = pendulum.At((q, 0), (p, 0))
            .Decide(test.Hamiltonian!);                      // Centre, Stable
        #endregion

        Assert.Equal(FlowVerdict.Holds, test.Verdict);
        Assert.True((test.Hamiltonian! - (p * p / 2 - Fn.Cos(q))).Simplify() is ConstantExpression { Value.IsZero: true });
        Assert.Equal((FixedPointShape.Centre, FixedPointStability.Stable), (bottom.Shape, bottom.Stability));
    }

    [Fact]
    public void LogisticMap()
    {
        #region LogisticMap
        var x = Var.New();
        var r = Var.New();
        var logistic = new IteratedMap((x, r * x * (1 - x)));

        var fixedPoints = logistic.FixedPoints();            // 0 and (r - 1)/r, if r != 0
        var cycle = logistic.PeriodicOrbits(2);              // one orbit, if r^2 - 2r - 3 > 0
        var doublings = logistic.PeriodDoublings(r);         // r = -1 and r = 3, both supercritical
        var next = logistic.PeriodDoublings(r, 2);           // r = 1 - sqrt 6 and r = 1 + sqrt 6
        #endregion

        Assert.Equal(2, fixedPoints.Orbits.Length);
        Assert.Single(cycle.Orbits);
        Assert.Equal([-1, 3], doublings.Proved.Select(d => ((ConstantExpression)d.Value).Value.Numerator));
        Assert.All(doublings.Proved, d => Assert.Equal(Criticality.Supercritical, d.Criticality));
        var last = next.Proved[^1].Value.Evaluate(EvaluationContext.Empty.WithDigits(30)).ToDouble();
        Assert.Equal(1 + Math.Sqrt(6), last, 1e-12);
    }

    [Fact]
    public void MapOrbits()
    {
        #region MapOrbits
        var x = Var.New();
        var newton = new IteratedMap((x, x - (x * x - 2) / (2 * x)));

        var roots = newton.FixedPoints();                    // -sqrt 2 and sqrt 2, superstable
        var exact = newton.Orbit(3, (x, 1))[x];              // 1, 3/2, 17/12, 577/408
        var fast = newton.Compile<double>().Orbit(6, (x, 1.0))[x];
        #endregion

        Assert.All(roots.Orbits, o => Assert.True(o.IsSuperstable));
        Assert.Equal(new Rational(577, 408), exact[^1]);
        Assert.Equal(Math.Sqrt(2), fast[^1], 1e-12);
    }

    [Fact]
    public void BifurcationsOfOneState()
    {
        #region Bifurcations
        var x = Var.New();
        var r = Var.New();

        var fold = new DynamicalSystem((x, r + x * x)).Bifurcations(r).Proved[0];             // Fold at 0, points for r < 0
        var exchange = new DynamicalSystem((x, r * x - x * x)).Bifurcations(r).Proved[0];     // Transcritical at 0
        var fork = new DynamicalSystem((x, r * x - x * x * x)).Bifurcations(r).Proved[0];     // Pitchfork, supercritical
        var flat = new DynamicalSystem((x, r * x - Fn.Pow(x, 5))).Bifurcations(r);            // nothing proved: no cubic term
        #endregion

        Assert.Equal((BifurcationKind.Fold, BifurcationSide.Below), (fold.Kind, fold.Side!.Value));
        Assert.Equal(BifurcationKind.Transcritical, exchange.Kind);
        Assert.Equal((BifurcationKind.Pitchfork, Criticality.Supercritical), (fork.Kind, fork.Criticality!.Value));
        Assert.Empty(flat.Proved);
    }

    [Fact]
    public void Hopf()
    {
        #region Hopf
        var x = Var.New();
        var y = Var.New();
        var mu = Var.New();
        var oscillator = new DynamicalSystem((x, y), (y, (mu - x * x) * y - x));

        var hopf = oscillator.Bifurcations(mu).Proved[0];    // Hopf at mu = 0, frequency 1
        var l1 = hopf.Coefficient;                           // -1/8: supercritical, the orbit exists for mu > 0
        #endregion

        Assert.Equal((BifurcationKind.Hopf, Criticality.Supercritical, BifurcationSide.Above),
            (hopf.Kind, hopf.Criticality!.Value, hopf.Side!.Value));
        Assert.True((l1! + new Rational(1, 8)).Simplify() is ConstantExpression { Value.IsZero: true });
    }

    [Fact]
    public void FitzHughNagumo()
    {
        #region FitzHughNagumo
        var v = Var.New();                                   // membrane voltage
        var w = Var.New();                                   // recovery
        var current = Var.New();                             // stimulus
        Rational a = new(7, 10), b = new(4, 5), eps = new(2, 25);
        var neuron = new DynamicalSystem((v, v - v * v * v / 3 - w + current), (w, eps * (v + a - b * w)));

        var onset = neuron.Bifurcations(current).Proved;     // two subcritical Hopf points, I near 0.33 and 1.42
        #endregion

        Assert.Equal(2, onset.Length);
        Assert.All(onset, h => Assert.Equal(Criticality.Subcritical, h.Criticality));
        var values = onset.Select(h => h.Value.Evaluate(EvaluationContext.Empty.WithDigits(20)).ToDouble()).Order().ToArray();
        Assert.Equal(0.33128, values[0], 1e-4);
        Assert.Equal(1.41872, values[1], 1e-4);
    }

    [Fact]
    public void TentOrbits()
    {
        #region TentOrbits
        var x = Var.New();
        var tent = new IteratedMap((x, 2 - 2 * Fn.Abs(x - 1)));

        var cycles = tent.PeriodicOrbits(3);   // complete: two cycles of fractions
        #endregion

        Assert.Equal(SolutionStatus.Complete, cycles.Status);
        var points = cycles.Orbits.Select(o => o.Points.Select(p => p.Values.Single().ToString()).Order().ToArray()).ToList();
        Assert.Equal(2, points.Count);
        Assert.All(points, p => Assert.Equal(3, p.Length));
    }

    [Fact]
    public void TypeRegions()
    {
        #region TypeRegions
        var x = Var.New();
        var y = Var.New();
        var k = Var.New(Domain.PositiveReals);               // stiffness
        var c = Var.New(Domain.PositiveReals);               // damping
        var rest = new DynamicalSystem((x, y), (y, -k * x - c * y)).At((x, 0), (y, 0));

        var regions = rest.Regions();                        // node, degenerate node, focus: by the sign of c^2 - 4 k
        #endregion

        Assert.Equal([FixedPointShape.Node, FixedPointShape.Degenerate, FixedPointShape.Focus], regions.Select(g => g.Shape));
        Assert.True(regions[2].Condition.Holds((k.Name, 1), (c.Name, 1)));
        Assert.True(regions[0].Condition.Holds((k.Name, 1), (c.Name, 3)));
    }
}
