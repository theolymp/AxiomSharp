using AxiomSharp.Physics;
using AxiomSharp.TestSupport;
using AxiomSharp.Units.Quantities;

namespace AxiomSharp.Docs.Tests;

/// <summary>Mechanics with variables as coordinates: the same results as with names, read by object.</summary>
public class MechanicsObjectTests
{
    [Fact]
    public void FreeFallWithOneCoordinate()
    {
        var y = Var.New();
        var g = Var.New();
        var free = Mechanics.Lagrangian(y, v => v * v / 2 - g * y);
        var solved = free.Solve();

        // y'' = -g
        Assert.Equal(-7, solved[y].Evaluate(g.Is(7)));

        // exact with Verlet: y = 100 + 5 t - 5 t^2 and v = 5 - 10 t at t = 2
        var run = free.Simulate(0.5m, g.Is(10)).Start((y, 100m), (free.Velocity(y), 5m)).Run(4);
        Assert.Equal(90m, run[y]);
        Assert.Equal(-15m, run[free.Velocity(y)]);
        Assert.Equal(0.5m, run.StepSize);
    }

    [Fact]
    public void KeplerByObjectHasMomentaAndAHamiltonian()
    {
        var r = Var.New();
        var phi = Var.New();
        var kepler = Mechanics.Lagrangian([r, phi], v => (v[r] * v[r] + r * r * v[phi] * v[phi]) / 2 + 1 / r);

        // p_phi = r^2 phi' = 4 * 3
        Assert.Equal(12, kepler.Momentum(phi).Evaluate(r.Is(2), kepler.Velocity(phi).Is(3)));
        var h = kepler.Hamiltonian();
        Assert.True(h.IsConserved(h.Momentum(phi)));
        Assert.False(h.IsConserved(h.Momentum(r)));

        // circle of radius 1: phi = t, r = 1, p_phi = 1
        var run = h.Simulate(0.01).Start((r, 1.0), (phi, 0.0), (h.Momentum(phi), 1.0)).Run(100);
        Assert.Equal(1.0, run[r], 1e-10);
        Assert.Equal(1.0, run[phi], 1e-10);
        Assert.Equal(1.0, run[h.Momentum(phi)], 1e-10);
    }

    [Fact]
    public void HamiltonianFromVariables()
    {
        var x = Var.New();
        var y = Var.New();
        var one = Mechanics.Hamiltonian(x, p => (p * p + x * x) / 2);

        // x = cos t
        var run = one.Simulate(0.001).Start((x, 1.0)).Run(1000);
        Assert.Equal(Math.Cos(1), run[x], 1e-6);
        Assert.Equal(-Math.Sin(1), run[one.Momentum(x)], 1e-6);
        var two = Mechanics.Hamiltonian([x, y], p => (p[x] * p[x] + p[y] * p[y]) / 2 + y);
        Assert.Contains(two.ConservedQuantities(), c => c.Value == two.Momentum(x));
    }

    [Fact]
    public void ForcesDampingAndConstraintsByObject()
    {
        var x = Var.New();
        var y = Var.New();
        var c = Var.New();
        var damped = Mechanics.Lagrangian(x, v => (v * v - x * x) / 2).WithDissipation(v => c * v[x] * v[x] / 2);

        // x'' = -x - c x'
        Assert.Equal(-13, damped.Solve()[x].Evaluate(x.Is(3), damped.Velocity(x).Is(5), c.Is(2)));

        var forced = Mechanics.Lagrangian(x, v => v * v / 2).WithForce(x, 4).WithForce(x, v => -c * v[x]);
        Assert.Equal(-2, forced.Solve()[x].Evaluate(forced.Velocity(x).Is(3), c.Is(2)));

        // at the lowest point of a pendulum of 1 m with 2 m/s: y'' = v^2 / l = 4
        var rod = Mechanics.Lagrangian([x, y], v => (v[x] * v[x] + v[y] * v[y]) / 2 - 10 * y).WithConstraint(x * x + y * y - 1);
        Assert.Equal(4, rod.Solve()[y].Evaluate(x.Is(0), y.Is(-1), rod.Velocity(x).Is(2), rod.Velocity(y).Is(0)));
        var run = rod.Simulate(0.001).Start((x, 0.0), (y, -1.0), (rod.Velocity(x), 2.0)).Run(100);
        Assert.InRange(run.ConstraintViolation, 0, 1e-5);
    }

    [Fact]
    public void ExplicitTimeIsAVariable()
    {
        var x = Var.New();
        var t = Var.New();
        var driven = Mechanics.Lagrangian(x, v => v * v / 2 + t * x, time: t);

        // x'' = t, x = t^3/6
        Assert.Equal(5, driven.Solve()[x].Evaluate(t.Is(5)));
        Assert.Equal(1.0 / 6, driven.Simulate(0.001).Start((x, 0.0)).Run(1000)[x], 1e-6);
    }

    [Fact]
    public void ALetterNamedTIsNotTheTime()
    {
        var x = Var.New();
        var t = Var.New();

        // t is a constant force here (a tension): x = t s^2 / 2
        var pulled = Mechanics.Lagrangian(x, v => v * v / 2 + t * x);
        Assert.Equal(3.0, pulled.Simulate(0.001, t.Is(6)).Start((x, 0.0)).Run(1000)[x], 1e-6);
        Assert.Contains("time:", Assert.Throws<InvalidOperationException>(() => pulled.FirstOrder()).Message);
    }

    [Fact]
    public void UnitsForMassAndStep()
    {
        var a = Var.New();
        var mass = new PointMass(500.Grams(), Fn.Sin(a), -Fn.Cos(a));
        Assert.Equal(new Rational(1, 2), mass.Mass.Evaluate());
        Assert.Equal(new Rational(1, 3), new PointMass(new Rational(1, 3).Kilograms(), a).Mass.Evaluate());
        Assert.Equal(new Rational(1, 4), new PointMass(0.25m.Kilograms(), a).Mass.Evaluate());
        Assert.Contains("negative", Assert.Throws<ArgumentOutOfRangeException>(() => new PointMass((-1).Kilograms(), a)).Message);

        var pendulum = Mechanics.Particles([a], [mass], -5 * Fn.Cos(a));
        Assert.Equal(0.01, pendulum.Simulate(10.Milliseconds()).StepSize, 1e-15);
        Assert.Equal(0.01, pendulum.Hamiltonian().Simulate(10.Milliseconds()).StepSize, 1e-15);
        Assert.Throws<ArgumentOutOfRangeException>(() => pendulum.Simulate((-1).Milliseconds()));
    }

    [Fact]
    public void TwoVariablesOfOneNameAreRefused()
    {
        var first = Var.New("q");
        var second = Var.New("q");
        Assert.Contains("'q'", Assert.Throws<ArgumentException>(
            () => Mechanics.Lagrangian([first, second], v => v[first] * v[first] + v[second] * v[second])).Message);
        Assert.Contains("'q'", Assert.Throws<ArgumentException>(() => Mechanics.Lagrangian(first, v => v * v / 2 - second * first)).Message);
        Assert.Throws<ArgumentException>(() => Mechanics.Particles([first], [new PointMass(1, first)], second));
        Assert.Contains("twice", Assert.Throws<ArgumentException>(() => Mechanics.Lagrangian([first, first], v => v[first])).Message);

        var fine = Mechanics.Lagrangian(first, v => v * v / 2);
        Assert.Throws<ArgumentException>(() => fine.WithForce(first, second));
        Assert.Throws<ArgumentException>(() => fine.WithConstraint(first - second));
        Assert.Throws<ArgumentException>(() => fine.IsConserved(second));
    }

    [Fact]
    public void ForeignVariablesAndMissingValuesAreNamed()
    {
        var a = Var.New();
        var b = Var.New();
        var other = Var.New();
        var two = Mechanics.Lagrangian([a, b], v => (v[a] * v[a] + v[b] * v[b]) / 2);
        Assert.Contains("'other'", Assert.Throws<ArgumentException>(() => two.Momentum(other)).Message);
        Assert.Contains("another variable", Assert.Throws<ArgumentException>(() => two.Velocity(Var.New("a"))).Message);
        var run = two.Simulate(0.1);
        Assert.Contains("b has no initial value", Assert.Throws<ArgumentException>(() => run.Start((a, 1.0))).Message);
        Assert.Contains("two initial values", Assert.Throws<ArgumentException>(() => run.Start((a, 1.0), (a, 2.0), (b, 0.0))).Message);
        Assert.Contains("'other'", Assert.Throws<ArgumentException>(() => run.Start((a, 1.0), (b, 0.0), (other, 1.0))).Message);
        Assert.Contains("'other'", Assert.Throws<ArgumentException>(() => run.Start((a, 1.0), (b, 0.0))[other]).Message);
        Assert.Throws<ArgumentException>(() => two.IsEquilibrium((a, 0)));
    }

    [Fact]
    public void ReadingByObjectAndSteppingDoNotAllocate()
    {
        var a = Var.New();
        var b = Var.New();
        var system = Mechanics.Particles([a, b],
            [new PointMass(1, Fn.Sin(a), -Fn.Cos(a)), new PointMass(1, Fn.Sin(a) + Fn.Sin(b), -Fn.Cos(a) - Fn.Cos(b))], 0);
        var velocity = system.Velocity(b);
        var run = system.Simulate(0.01).Start((a, 1.0), (b, 0.0)).Run(100);
        double sum = 0;
        Assert.Equal(0, Allocated.Bytes(() =>
        {
            for (int i = 0; i < 1000; i++)
            {
                run.Step();
                sum += run[a] + run[velocity];
            }
        }));
        Assert.True(double.IsFinite(sum));
    }

    [Fact]
    public void UnnamedVariablesWorkToo()
    {
        var q = Enumerable.Range(0, 2).Select(_ => Var.New()).ToArray();
        var system = Mechanics.Lagrangian(q, v => (v[q[0]] * v[q[0]] + v[q[1]] * v[q[1]]) / 2 - q[1]);
        var run = system.Simulate(0.5).Start((q[0], 0.0), (q[1], 0.0), (system.Velocity(q[0]), 1.0)).Run(2);
        Assert.Equal(1.0, run[q[0]], 1e-12);
        Assert.Equal(-0.5, run[q[1]], 1e-12);
        Assert.True(system.Hamiltonian().IsConserved(system.Hamiltonian().Momentum(q[0])));
    }
}
