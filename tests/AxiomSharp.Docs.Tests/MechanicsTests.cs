using AxiomSharp.Core.Compilation;
using AxiomSharp.Physics;
using AxiomSharp.TestSupport;

namespace AxiomSharp.Docs.Tests;

/// <summary>Analytical mechanics: expected values are textbook mechanics derived in the comments.</summary>
public class MechanicsTests
{
    private static readonly VariableExpression M = Expression.Variable("m");
    private static readonly VariableExpression G = Expression.Variable("g");
    private static readonly VariableExpression K = Expression.Variable("k");

    private static double At(Expression e, params (string Name, double Value)[] at)
    {
        var f = CompiledFunction.Create<double>([e], [.. at.Select(a => (Expression)Expression.Variable(a.Name))]);
        var result = new double[1];
        f.InvokeInto([.. at.Select(a => a.Value)], result);
        return result[0];
    }

    private static Rational Exact(Expression e, params (string Name, Rational Value)[] at)
        => e.Evaluate(at.ToDictionary(v => v.Name, v => v.Value));

    private static MechanicalSystem Fall() => Mechanics.Lagrangian("y", (y, v) => M * v * v / 2 - M * G * y);

    private static MechanicalSystem Pendulum() => Mechanics.Particles(["a"],
        q => [new PointMass(1, Fn.Sin(q[0]), -Fn.Cos(q[0]))], q => -10 * Fn.Cos(q[0]));

    private static MechanicalSystem DoublePendulum() => Mechanics.Particles(["a", "b"],
        q => [new PointMass(1, Fn.Sin(q[0]), -Fn.Cos(q[0])), new PointMass(1, Fn.Sin(q[0]) + Fn.Sin(q[1]), -Fn.Cos(q[0]) - Fn.Cos(q[1]))],
        q => -10 * Fn.Cos(q[0]) - 10 * (Fn.Cos(q[0]) + Fn.Cos(q[1])));

    private static MechanicalSystem Kepler() => Mechanics.Lagrangian(["r", "phi"],
        (q, v) => (v[0] * v[0] + q[0] * q[0] * v[1] * v[1]) / 2 + 1 / q[0]);

    private static MechanicalSystem Coupled(Expression m, Expression k) => Mechanics.Lagrangian(["a", "b"],
        (q, v) => m * (v[0] * v[0] + v[1] * v[1]) / 2 - k * (q[0] * q[0] + q[1] * q[1] + (q[1] - q[0]) * (q[1] - q[0])) / 2);

    [Fact]
    public void FreeFallIsExactWithVerletInDecimal()
    {
        var fall = Fall();
        Assert.Equal(-7, Exact(Assert.Single(fall.Solve().Accelerations), ("m", 3), ("g", 7), ("y", 1), ("dy", 2)));

        // constant force: y = 100 + 5 t - 10 t^2 / 2 and v = 5 - 10 t hold exactly; t = 2
        var run = fall.Simulate(0.5m, M.Is(2), G.Is(10)).Start([100m], [5m]).Run(4);
        Assert.Equal(SymplecticMethod.StoermerVerlet, run.Method);
        Assert.Equal(90m, run.Position[0]);
        Assert.Equal(-15m, run.Velocity[0]);
        Assert.Equal(0m, run.EnergyDrift);
    }

    [Fact]
    public void PendulumEquationHamiltonianAndEnergy()
    {
        var pendulum = Pendulum();

        // a'' = -10 sin a
        Assert.Equal(-10 * Math.Sin(0.7), At(pendulum.Solve().Accelerations[0], ("a", 0.7), ("da", 3)), 1e-12);

        // H = p^2/2 - 10 cos a
        var h = pendulum.Hamiltonian();
        Assert.Equal(2 - 10 * Math.Cos(0.7), At(h.Hamiltonian, ("a", 0.7), ("p_a", 2)), 1e-12);
        Assert.True(h.IsConserved(h.Hamiltonian));
        Assert.Contains(pendulum.ConservedQuantities(), c => c.Reason.Contains("energy"));
        Assert.True(pendulum.IsConserved(pendulum.Energy));

        var run = pendulum.Simulate(0.001).Start([2.0], [0.0]).Run(20_000);
        Assert.Equal(SymplecticMethod.StoermerVerlet, run.Method);
        Assert.InRange(run.EnergyDrift, 0, 1e-4);
        Assert.InRange(pendulum.Simulate(0.01f).Start([2f], [0f]).Run(100).EnergyDrift, 0, 0.01f);
    }

    [Fact]
    public void DoublePendulumHasTheKnownEquations()
    {
        var system = DoublePendulum();

        // with m = l = 1: 2 a'' + cos(a-b) b'' + sin(a-b) b'^2 + 20 sin a = 0 and b'' + cos(a-b) a'' - sin(a-b) a'^2 + 10 sin b = 0
        (string, double)[] at = [("a", 0.4), ("b", -1.1), ("da", 1.3), ("db", -0.6), ("d2a", 0.8), ("d2b", 2.1)];
        var equations = system.EquationsOfMotion().Equations;
        double c = Math.Cos(1.5), s = Math.Sin(1.5);
        Assert.Equal(2 * 0.8 + c * 2.1 + s * 0.36 + 20 * Math.Sin(0.4), At(equations[0], at), 1e-12);
        Assert.Equal(2.1 + c * 0.8 - s * 1.69 + 10 * Math.Sin(-1.1), At(equations[1], at), 1e-12);
        var mass = system.MassMatrix;
        Assert.Equal(c, At(mass[0, 1], ("a", 0.4), ("b", -1.1)), 1e-12);

        var run = system.Simulate(0.001).Start([2.0, 2.0], [0.0, 0.0]).Run(5000);
        Assert.Equal(SymplecticMethod.ImplicitMidpoint, run.Method);
        Assert.InRange(run.EnergyDrift, 0, 1e-2);
    }

    [Fact]
    public void KeplerConservesAngularMomentumAndEnergy()
    {
        var kepler = Kepler();
        var conserved = kepler.ConservedQuantities();
        Assert.Equal(2, conserved.Length);

        // p_phi = r^2 phi' = 4 * 3
        Assert.Equal(12, Exact(conserved[0].Value, ("r", 2), ("dphi", 3)));

        // E = (r'^2 + r^2 phi'^2)/2 - 1/r = (1 + 36)/2 - 1/2
        Assert.Equal(18, Exact(conserved[1].Value, ("r", 2), ("dr", 1), ("dphi", 3)));
        var h = kepler.Hamiltonian();
        Assert.True(h.IsConserved(h.Momenta[1]));
        Assert.False(h.IsConserved(h.Momenta[0]));

        // circle of radius 1: phi = t, r = 1
        var run = kepler.Simulate(0.01).Start([1.0, 0.0], [0.0, 1.0]).Run(100);
        Assert.Equal(1.0, run.Position[0], 1e-10);
        Assert.Equal(1.0, run.Position[1], 1e-10);
    }

    [Fact]
    public void BeadOnARotatingHoop()
    {
        // g = R = m = 1, W^2 = 2: rest where sin q (2 cos q - 1) = 0; stiffness cos q - 2 cos 2q
        var hoop = Mechanics.Lagrangian((q, v) => (v * v + 2 * Fn.Sin(q) * Fn.Sin(q)) / 2 + Fn.Cos(q));
        Assert.True(hoop.IsEquilibrium(Expression.Constant(Rational.Zero)));
        Assert.True(hoop.IsEquilibrium(Fn.Pi));
        Assert.True(hoop.IsEquilibrium(Fn.Pi / 3));
        Assert.False(hoop.IsEquilibrium(Fn.Pi / 4));

        var bottom = Assert.Single(hoop.NormalModes(Expression.Constant(Rational.Zero)));
        Assert.Equal(-1, Exact(bottom.SquaredFrequency));
        Assert.Null(bottom.Frequency);
        var side = Assert.Single(hoop.NormalModes(Fn.Pi / 3));
        Assert.Equal(1.5, At(side.SquaredFrequency), 1e-12);
        Assert.Throws<ArgumentException>(() => hoop.Linearize(Fn.Pi / 4));
    }

    [Fact]
    public void CoupledOscillatorModes()
    {
        // in phase k/m with (1, 1), against each other 3k/m with (1, -1)
        var modes = Coupled(1, 1).NormalModes(0, 0);
        Assert.Equal([1, 3], modes.Select(m => Exact(m.SquaredFrequency)));
        Assert.Equal([1, 1], modes[0].Shapes[0].Select(e => Exact(e)));
        Assert.Equal([1, -1], modes[1].Shapes[0].Select(e => Exact(e)));

        var letters = Coupled(M, K).NormalModes(0, 0);
        Assert.Equal([2, 6], letters.Select(m => Exact(m.SquaredFrequency, ("m", 3), ("k", 6))).Order());
    }

    [Fact]
    public void ThreeMassChainHasRootsWithRadicals()
    {
        // tridiagonal (2, -1): omega^2 = 2 - sqrt 2, 2, 2 + sqrt 2; middle mode (1, 0, -1), the others (1, ±sqrt 2, 1)
        var chain = Mechanics.Lagrangian(["a", "b", "c"], (q, v) => (v[0] * v[0] + v[1] * v[1] + v[2] * v[2]) / 2
            - (q[0] * q[0] + (q[1] - q[0]) * (q[1] - q[0]) + (q[2] - q[1]) * (q[2] - q[1]) + q[2] * q[2]) / 2);
        var modes = chain.NormalModes(0, 0, 0).OrderBy(m => At(m.SquaredFrequency)).ToArray();
        Assert.Equal(3, modes.Length);
        Assert.Equal(2 - Math.Sqrt(2), At(modes[0].SquaredFrequency), 1e-12);
        Assert.Equal(Math.Sqrt(2), At(modes[0].Shapes[0][1]), 1e-12);
        Assert.Equal(1, At(modes[0].Shapes[0][2]), 1e-12);
        Assert.Equal(0, At(modes[1].Shapes[0][1]), 1e-12);
        Assert.Equal(-1, At(modes[1].Shapes[0][2]), 1e-12);
    }

    [Fact]
    public void PendulumAsAConstraint()
    {
        var system = Mechanics.Lagrangian(["x", "y"], (q, v) => (v[0] * v[0] + v[1] * v[1]) / 2 - 10 * q[1])
            .WithConstraint(q => q[0] * q[0] + q[1] * q[1] - 1);
        var solved = system.Solve();

        // at the lowest point with speed 2: y'' = v^2/l = 4 and y'' = -10 + 2 y lambda, so lambda = -7
        (string, Rational)[] at = [("x", 0), ("y", -1), ("dx", 2), ("dy", 0)];
        // det [[1,0,-2x],[0,1,-2y],[2x,2y,0]] = 4 (x^2 + y^2)
        Assert.Equal(4, Exact(solved.Determinant, at));
        Assert.Equal(0, Exact(solved.Accelerations[0], at));
        Assert.Equal(4, Exact(solved.Accelerations[1], at));
        Assert.Equal(-7, Exact(Assert.Single(solved.Multipliers), at));

        var run = system.Simulate(0.001).Start([0.0, -1.0], [2.0, 0.0]).Run(3000);
        Assert.InRange(run.ConstraintViolation, 0, 1e-5);
        Assert.InRange(run.EnergyDrift, 0, 1e-4);
        Assert.Throws<ArgumentException>(() => system.Simulate(0.001).Start([0.0, -2.0], [0.0, 0.0]));
    }

    [Fact]
    public void DampingAndForces()
    {
        var c = Expression.Variable("c");
        var damped = Mechanics.Lagrangian("x", (x, v) => (v * v - x * x) / 2).WithDissipation((q, v) => c * v[0] * v[0] / 2);

        // x'' = -x - c x'
        Assert.Equal(-13, Exact(damped.Solve().Accelerations[0], ("x", 3), ("dx", 5), ("c", 2)));
        Assert.Equal(2, Exact(damped.Linearize(0).Damping[0, 0], ("c", 2)));
        Assert.Throws<InvalidOperationException>(() => damped.NormalModes(0));
        Assert.Throws<InvalidOperationException>(() => damped.Hamiltonian());
        Assert.Empty(damped.ConservedQuantities());

        var driven = Mechanics.Lagrangian("x", (x, v) => v * v / 2).WithForces((q, v) => [Expression.Constant(new Rational(4))]);
        Assert.Equal(4, Exact(driven.Solve().Accelerations[0]));
    }

    [Fact]
    public void LinearSystemsAreSolvedByTheDifferentialSolver()
    {
        // x'' = -x with x(0) = 1, x'(0) = 0
        var motion = Mechanics.Lagrangian("x", (x, v) => (v * v - x * x) / 2).FirstOrder().At(0, [1, 0]);
        Assert.Equal(Math.Cos(2), motion.ValueAt(2)[0], 1e-12);
    }

    [Fact]
    public void StepsDoNotAllocate()
    {
        var oscillator = Mechanics.Hamiltonian(["q"], (q, p) => (p[0] * p[0] + q[0] * q[0]) / 2);
        var separable = oscillator.Simulate(0.01).Start([1.0], [0.0]);
        var general = DoublePendulum().Simulate(0.01).Start([1.0, 0.0], [0.0, 0.0]);
        separable.Run(100);
        general.Run(100);
        Assert.Equal(0, Allocated.Bytes(() =>
        {
            for (int i = 0; i < 1000; i++)
            {
                separable.Step();
                general.Step();
            }
        }));
        Assert.InRange(separable.EnergyDrift, 0, 1e-4);
    }

    [Fact]
    public void WrongInputIsRejected()
    {
        // b has no inertia
        var singular = Mechanics.Lagrangian(["a", "b"], (q, v) => v[0] * v[0] / 2 - q[1] * q[1]);
        Assert.Contains("singular", Assert.Throws<InvalidOperationException>(() => singular.Solve()).Message);
        var quartic = Mechanics.Lagrangian((q, v) => v * v * v * v);
        Assert.Contains("not quadratic", Assert.Throws<InvalidOperationException>(() => quartic.Hamiltonian()).Message);
        Assert.Throws<ArgumentException>(() => Mechanics.Lagrangian(["q", "dq"], (q, v) => v[0]));
        Assert.Throws<ArgumentException>(() => Fall().WithConstraint(q => Expression.Constant(Rational.One)));
        Assert.Throws<ArgumentOutOfRangeException>(() => Pendulum().Simulate(0.0));
        Assert.Throws<ArgumentException>(() => Pendulum().Simulate(0.1).Start([double.NaN], [0.0]));
    }
}
