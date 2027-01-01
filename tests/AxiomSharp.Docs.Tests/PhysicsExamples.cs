using AxiomSharp.Physics;
using AxiomSharp.Units.Core;
using AxiomSharp.Units.Quantities;
using AxiomSharp.Units.Solving;

namespace AxiomSharp.Docs.Tests;

/// <summary>Samples for docs/modules/physics.md (exact physical formulas with units).</summary>
public class PhysicsExamples
{
    [Fact]
    public void TypedSolve()
    {
        #region TypedSolve
        PhysicalFormula ohm = PhysicsFormulas.Electricity.Ohm;               // U = R I
        var (u, r, i) = (PhysicsVariables.Voltage, PhysicsVariables.Resistance, PhysicsVariables.Current);

        var voltage = ohm.Solve(u, r.Is(5.Ohms()), i.Is(3.Amperes()));       // SiResult<ElectricPotential>: 15 V
        var current = ohm.Solve(i, u.Is(230), r.Is(46.Ohms()));              // a plain number is in volts: 5 A
        Expression rearranged = ohm.SolveFor(r);                             // U / I

        // a letter stays a letter: U = 3 R
        var general = ohm.Solve(u, r.Is(Expression.Variable("x")), i.Is(3));

        // u.Is(3.Amperes()) does not compile.
        #endregion

        Assert.Equal(new Rational(15), voltage.Evaluate());
        Assert.Equal(new Rational(5), current.Evaluate());
        Assert.Equal(@"\frac{U}{I}", rearranged.ToLatex());
        Assert.Equal(new Rational(12), general.Evaluate(("x", 4)));
    }

    [Fact]
    public void TypedRoots()
    {
        #region TypedRoots
        var motion = PhysicsFormulas.Kinematics.Displacement;                // s = v0 t + a t^2 / 2

        // thrown upwards with 15 m/s (a = -10 m/s^2): at a height of 10 m after 1 s and after 2 s
        var times = motion.SolveAll(PhysicsVariables.Time, PhysicsVariables.Displacement.Is(10.Meters()),
            PhysicsVariables.InitialVelocity.Is(15), PhysicsVariables.Acceleration.Is(-10));

        // an irrational result stays exact: the period of a 1 m pendulum is 2 pi sqrt(1 / g)
        var period = PhysicsFormulas.Oscillations.PendulumPeriod.Solve(PhysicsVariables.Period,
            PhysicsVariables.PendulumLength.Is(1.Meters()));                 // g is inserted: 9.80665 m/s^2
        #endregion

        Assert.Equal([Rational.One, new Rational(2)], times.Select(t => t.Evaluate()));
        Assert.True(Rational.Abs(period.Evaluate(30) - new Rational(2006409, 1000000)) < new Rational(1, 100000));
    }

    [Fact]
    public void SolveForUnknown()
    {
        #region SolveForUnknown
        // v = v0 + a t: a car accelerates from 5 m/s with 3/2 m/s^2 for 4 s.
        PhysicalFormula law = PhysicsFormulas.Kinematics.VelocityTime;

        Rational v = law.Solve("v", ("v0", 5), ("a", 3.Over(2)), ("t", 4));   // 11 m/s, exactly

        // The same law rearranged for the time needed to reach 20 m/s:
        Expression tExpr = law.SolveFor("t");                                          // (v - v0) / a
        Rational t = law.Solve("t", ("v", 20), ("v0", 5), ("a", 3.Over(2)));  // 10 s

        // s = v0 t + a t^2/2 has no rearrangement for t: SolveAll returns every real root of the quadratic.
        // A stone thrown up with 15 m/s (a = -g, g = 10 m/s^2) is 10 m high at t = 1 s and t = 2 s:
        IReadOnlyList<Rational> times = PhysicsFormulas.Kinematics.Displacement
            .SolveAll("t", ("s", 10), ("v0", 15), ("a", -10));                        // 1, 2
        #endregion

        Assert.Equal(new Rational(11), v);
        Assert.Equal(new Rational(10), t);
        Assert.Equal([Rational.One, new Rational(2)], times);
        Assert.Equal("\\frac{v - v_{0}}{a}", tExpr.ToLatex());
    }

    [Fact]
    public void SolveUnderRoots()
    {
        #region SolveUnderRoots
        // A law entered without any rearrangement: free-fall speed v = sqrt(2 g h).
        Expression vExpr = Expression.Sqrt(2 * Expression.Variable("g") * Expression.Variable("h"));
        var freeFall = new PhysicalFormula("Free-fall speed", "Kinematics", Expression.Variable("v"), vExpr,
            [new PhysicalVariable("v", "v", "speed", "m/s"),
             new PhysicalVariable("g", "g", "gravitational acceleration", "m/s^2"),
             new PhysicalVariable("h", "h", "height", "m")]);

        Expression hExpr = freeFall.SolveFor("h");                     // isolated: h = v^2 / (2 g)
        IReadOnlyList<Rational> h = freeFall.SolveAll("h", ("v", 14), ("g", 49.Over(5)));   // [10], exactly
        IReadOnlyList<Rational> none = freeFall.SolveAll("h", ("v", -14), ("g", 49.Over(5))); // []: h = 10 is spurious
        #endregion

        Assert.Equal([new Rational(10)], h);
        Assert.Empty(none);
        Assert.Equal(new Rational(10), hExpr.Evaluate(EvaluationContext.Of(("v", 14), ("g", new Rational(49, 5)))));
    }

    [Fact]
    public void NewtonWithSteps()
    {
        #region NewtonWithSteps
        // A 1200 kg car is accelerated by 3000 N: a = F / m. Capture the derivation:
        var solution = Steps.Capture(() =>
            PhysicsFormulas.Dynamics.NewtonSecondLaw.Solve("a", ("F", 3000), ("m", 1200)));

        Rational a = solution.Value;                // 5/2 m/s^2
        string text = solution.Steps.ToString();    // law, rearrangement, substitution, result with unit
        #endregion

        Assert.Equal(new Rational(5, 2), a);
        Assert.Equal(4, solution.Steps.Count);
        Assert.Contains("a = \\frac{5}{2}", solution.Steps[3].Formula);
        Assert.Contains("m/s^2", solution.Steps[3].Formula);
        Assert.NotEmpty(text);
    }

    [Fact]
    public void IdealGasExact()
    {
        #region IdealGasExact
        // One mole at standard pressure in 22.4 L: T = p V / (n R) with the exact R = N_A k_B.
        Rational p = PhysicalConstants.StandardAtmosphere;          // 101325 Pa
        Rational volume = 224.Over(10000);                 // 0.0224 m^3
        Rational n = 1;

        Rational temperature = PhysicsFormulas.Thermodynamics.IdealGas.Solve("T", ("p", p), ("V", volume), ("n", n));

        bool exact = n * PhysicalConstants.GasConstant * temperature == p * volume;   // true: no rounding anywhere
        #endregion

        Assert.True(exact);
        Assert.Equal(new Rational(831446261815324, 100000000000000), PhysicalConstants.GasConstant);
        Assert.InRange(temperature.ToDouble(), 272.9, 273.1);
    }

    [Fact]
    public void OscillationApproximate()
    {
        #region OscillationApproximate
        // Pendulum period T = 2 pi sqrt(L / g) is irrational; the context sets the accuracy (here 15 digits).
        EvaluationContext context = EvaluationContext.Empty.WithDigits(15).With("L", 1);   // 1 m, g = 9.80665 m/s^2 by default

        Rational period = PhysicsFormulas.Oscillations.PendulumPeriod.Solve("T", context);        // about 2.00640927 s
        #endregion

        Assert.InRange(period.ToDouble(), 2.0064, 2.0065);
    }

    [Fact]
    public void ThinLensAndCircuits()
    {
        #region ThinLensAndCircuits
        // Thin lens: object 30 cm in front of a lens with f = 10 cm gives the image distance 15 cm.
        Rational image = PhysicsFormulas.Optics.ThinLens.Solve("d_i", ("f", 1.Over(10)), ("d_o", 3.Over(10)));

        // Two resistors in parallel: 6 ohm || 3 ohm = 2 ohm; then Ohm's law for 12 V.
        Rational r = PhysicsFormulas.Electricity.ParallelResistance.Solve("R", ("R1", 6), ("R2", 3));
        Rational current = PhysicsFormulas.Electricity.Ohm.Solve("I", ("U", 12), ("R", r));
        #endregion

        Assert.Equal(new Rational(3, 20), image);
        Assert.Equal(new Rational(2), r);
        Assert.Equal(new Rational(6), current);
    }

    [Fact]
    public void DimensionCheck()
    {
        #region DimensionCheck
        PhysicalFormula kinetic = PhysicsFormulas.WorkEnergy.KineticEnergy;

        bool consistent = kinetic.IsDimensionallyConsistent();          // both sides are kg m^2 s^-2
        Dimensions? rhs = kinetic.DimensionOf(kinetic.Right);           // M L^2 T^-2, that of an energy
        PhysicalUnit unit = kinetic.Variable("E").Unit;                 // the joule, J
        #endregion

        Assert.True(consistent);
        Assert.Equal(Dimensions.EnergyDimension, rhs);
        Assert.Equal("J", unit.Symbol);
    }

    [Fact]
    public void FormulaVariablesCarryUnits()
    {
        #region FormulaVariablesCarryUnits
        // v = v0 + a t: each variable of a formula carries its unit, so values in any compatible unit are converted
        PhysicalFormula law = PhysicsFormulas.Kinematics.VelocityTime;
        var (v0, a, t) = (law.Variable("v0").Variable, law.Variable("a").Variable, law.Variable("t").Variable);

        Quantity v = law.Right.Evaluate(v0.Is(Quantity.Parse("18 km/h")), a.Is(Quantity.Parse("2 m/s^2")), t.Is(Quantity.Parse("1 min")));
        // 5 m/s + 2 m/s^2 * 60 s = 125 m/s
        #endregion

        Assert.Equal(new Rational(125), v.ConvertTo("m/s").Value);
        // a time where a speed belongs is rejected: "v0 is declared in m/s, so it cannot be 3 s."
        Assert.Throws<DimensionalAnalysisException>(() => law.Right.Evaluate(v0.Is(Quantity.Parse("3 s")), a.Is(Quantity.Parse("2 m/s^2")), t.Is(Quantity.Parse("1 s"))));
    }

    [Fact]
    public void AnalyticalMechanics()
    {
        #region AnalyticalMechanics
        var a = Var.New();
        var b = Var.New();
        var g = Var.New();

        // two masses of 1 kg on two rods of 1 m; the angles are the coordinates
        var pendulum = Mechanics.Particles([a, b],
            [new PointMass(1.Kilograms(), Fn.Sin(a), -Fn.Cos(a)),
             new PointMass(1.Kilograms(), Fn.Sin(a) + Fn.Sin(b), -Fn.Cos(a) - Fn.Cos(b))],
            -g * Fn.Cos(a) - g * (Fn.Cos(a) + Fn.Cos(b)));

        var mass = pendulum.MassMatrix;                  // [[2, cos(a - b)], [cos(a - b), 1]]
        var equations = pendulum.EquationsOfMotion();
        var modes = pendulum.NormalModes((a, 0), (b, 0)); // omega^2 = (2 -+ sqrt 2) g
        var ratio = modes[0].Amplitude(b);               // sqrt 2 times the first angle

        var run = pendulum.Simulate(1.Milliseconds(), g.Is(10)).Start((a, 2.0), (b, 2.0)).Run(1000);
        var angle = run[a];                              // after run.Time = 1 s
        var speed = run[pendulum.Velocity(a)];
        #endregion

        Assert.Equal(Math.Sqrt(2), ratio.Evaluate(g.Is(1)).ToDouble(), 1e-9);
        Assert.Equal(0.001, run.StepSize, 1e-15);
        Assert.Equal(run.Position[0], angle);
        Assert.Equal(run.Velocity[0], speed);

        // the same motion from the form with names
        var named = Mechanics.Particles(["a", "b"],
            q => [new PointMass(1, Fn.Sin(q[0]), -Fn.Cos(q[0])), new PointMass(1, Fn.Sin(q[0]) + Fn.Sin(q[1]), -Fn.Cos(q[0]) - Fn.Cos(q[1]))],
            q => -g * Fn.Cos(q[0]) - g * (Fn.Cos(q[0]) + Fn.Cos(q[1])));
        var other = named.Simulate(0.001, g.Is(10)).Start([2.0, 2.0], [0.0, 0.0]).Run(1000);
        Assert.Equal(other.Position[0], angle, 1e-9);
        Assert.Equal(2, equations.Equations.Length);
        Assert.Equal(new Rational(2), mass[0, 0].Evaluate(new Dictionary<string, Rational>()));
        var squared = modes.Select(m => m.SquaredFrequency.Evaluate(g.Is(1)).ToDouble()).ToArray();
        Assert.Equal(2 - Math.Sqrt(2), squared[0], 1e-9);
        Assert.Equal(2 + Math.Sqrt(2), squared[1], 1e-9);
        Assert.InRange(run.EnergyDrift, 0, 1e-2);
    }

    [Fact]
    public void NumbersTimesVariables()
    {
        #region NumbersTimesVariables
        var (g, h) = (PhysicsVariables.Acceleration, PhysicsVariables.Height);
        Expression speed = Fn.Sqrt(2 * g * h);            // free fall: v = sqrt(2 g h)
        Expression time = Fn.Sqrt(2 * h / g);

        var v = speed.Evaluate(g.Variable.Is(10), h.Variable.Is(5));       // 10, in m/s
        var t = time.Evaluate(g.Variable.Is(10), h.Variable.Is(5));        // 1, in s
        #endregion

        Assert.Equal(new Rational(10), v);
        Assert.Equal(Rational.One, t);
        // every number type, on either side of the operator
        var at = g.Variable.Is(10);
        Assert.Equal(new Rational(5), (g / 2).Evaluate(at));
        Assert.Equal(new Rational(2), (20 / g).Evaluate(at));
        Assert.Equal(new Rational(25, 2), (1.25m * g).Evaluate(at));
        Assert.Equal(new Rational(25, 2), (g * 1.25m).Evaluate(at));
        Assert.Equal(new Rational(5), (new Rational(1, 2) * g).Evaluate(at));
        Assert.Equal(new Rational(20), (g / new Rational(1, 2)).Evaluate(at));
        // the unit stays declared: a time where an acceleration belongs is rejected
        Assert.Throws<DimensionalAnalysisException>(() => (2 * g).Evaluate(g.Variable.Is(Quantity.Parse("3 s"))));
    }
}
