using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Units.Quantities;

namespace AxiomSharp.Circuits.Tests;

/// <summary>Direct current and induction machines against independent calculations.</summary>
public class MachineTests
{
    private static double D(Expression value) => value.Evaluate(20).ToDouble();

    [Fact]
    public void SteadyStateOfTheDirectCurrentMotor()
    {
        // I = (T + Tf)/k = 2.5/0.5 = 5 A; omega = (24 - 1*5)/0.5 = 38 rad/s
        var motor = DcMotor.PermanentMagnet(1, 0.5, friction: 0.5);
        var point = motor.At(24, 2);

        Assert.Equal(MachineMode.Motor, point.Mode);
        Assert.Equal(Expression.Constant(new Rational(5)), point.Current.Value);
        Assert.Equal(Expression.Constant(new Rational(38)), point.Speed.Value);
        Assert.Equal(Expression.Constant(new Rational(19, 30)), point.Efficiency);

        // balance: input = copper losses + k omega I, the latter shaft power plus friction
        Assert.Equal(D(point.InputPower.Value), D(point.CopperLosses.Value) + D(point.OutputPower.Value) + 0.5 * 38, 1e-12);
        Assert.Equal(Expression.Constant(new Rational(24)), motor.VoltageFor(38, 2).Value);
        Assert.Equal(MachineMode.Generator, motor.At(24, -4, LoadKind.Driving).Mode);
    }

    // classical Runge-Kutta with stick and slip: while the rotor stands and the torques do not exceed the holding torque, it
    // stays; a change of sign of the speed stops it for one step
    private static (double Current, double Speed, double Lowest) Integrate(double r, double l, double j, double u, double holding,
        double active, double until)
    {
        const double K = 0.5, Dt = 2e-6;
        double i = 0, w = 0, lowest = 0;
        int count = (int)Math.Round(until / Dt);
        for (int n = 0; n < count; n++)
        {
            var drive = K * i - active;
            if (w == 0 && Math.Abs(drive) <= holding)
            {
                i += (u - r * (i + (u - r * i) / l * Dt / 2)) / l * Dt;
                continue;
            }

            var friction = holding * (w != 0 ? Math.Sign(w) : Math.Sign(drive));
            (double, double) F(double ci, double cw) => ((u - r * ci - K * cw) / l, (K * ci - active - friction) / j);
            var (a1, b1) = F(i, w);
            var (a2, b2) = F(i + a1 * Dt / 2, w + b1 * Dt / 2);
            var (a3, b3) = F(i + a2 * Dt / 2, w + b2 * Dt / 2);
            var (a4, b4) = F(i + a3 * Dt, w + b3 * Dt);
            var next = w + (b1 + 2 * b2 + 2 * b3 + b4) * Dt / 6;
            i += (a1 + 2 * a2 + 2 * a3 + a4) * Dt / 6;
            w = w != 0 && Math.Sign(next) != Math.Sign(w) ? 0 : next;
            lowest = Math.Min(lowest, w);
        }

        return (i, w, lowest);
    }

    [Theory]
    [InlineData(1, 0.05, 0.002, 24, 0, 1, LoadKind.Resisting)]
    [InlineData(2, 0.5, 0.5, 24, 0, 1, LoadKind.Resisting)]
    [InlineData(1, 0.01, 0.02, 24, 0.5, 2, LoadKind.Resisting)]
    [InlineData(1, 0.05, 0.002, 24, 0.5, 0, LoadKind.Resisting)]
    [InlineData(1, 0.05, 0.01, 24, 1, 5, LoadKind.Driving)]
    [InlineData(1, 0.05, 0.002, 24, 0.5, 6, LoadKind.Driving)]
    [InlineData(1, 0.01, 0.02, 24, 3, 2, LoadKind.Driving)]
    [InlineData(1, 0.01, 0.02, 4, 0.5, 5, LoadKind.Driving)]
    [InlineData(1, 0.01, 0.02, 4, 0.5, -3, LoadKind.Driving)]
    public void TheStartFollowsTheDifferentialEquationsWithStaticFriction(double r, double l, double j, int u, double friction,
        int load, LoadKind kind)
    {
        var start = DcMotor.PermanentMagnet(r, 0.5, l, j, friction).StartUp(u, load, kind);
        bool resisting = kind == LoadKind.Resisting;
        double holding = resisting ? friction + load : friction, active = resisting ? 0 : load;
        foreach (var time in new[] { new Rational(1, 100), new Rational(1, 20), new Rational(1, 2) })
        {
            var (i, w, lowest) = Integrate(r, l, j, u, holding, active, time.ToDouble());
            var (current, speed) = start.At(time);
            Assert.Equal(i, current.ToDouble(), 2e-3);
            Assert.Equal(w, speed.ToDouble(), 1e-2);
            if (resisting)
            {
                Assert.True(lowest >= 0 && !speed.IsNegative);
            }
        }
    }

    [Fact]
    public void BreakawayIsExactAndTheRotorWaitsForIt()
    {
        // I_b = (0.5 + 1.5)/0.5 = 4 A of U/R = 24 A: t = -(L/R) ln(5/6)
        var start = DcMotor.PermanentMagnet(1, 0.5, 0.01, 0.02, 0.5).StartUp(24, 1.5);
        Assert.Equal(StartStatus.Runs, start.Status);
        Assert.Equal([RotorState.AtRest, RotorState.Forward], start.Phases.Select(p => p.State));
        Assert.Equal(-0.01 * Math.Log(5.0 / 6), D(start.BreakawayTime!.Value), 1e-15);
        var t = Var.New();
        Assert.Equal(4, D(start.Phases[1].Current(t).Substitute(t, Expression.Constant(Rational.Zero))), 1e-15);
        Assert.Equal(Rational.Zero, start.At(new Rational(1, 1000)).Speed);
    }

    [Fact]
    public void ATorqueEqualToTheStartingTorqueKeepsTheMotorStanding()
    {
        // k U/R = 0.5 * 24 = 12 N m = friction 2 + load 10
        var motor = DcMotor.PermanentMagnet(1, 0.5, 0.01, 0.02, 2);
        var start = motor.StartUp(24, 10);
        Assert.Equal(StartStatus.StaysAtRest, start.Status);
        Assert.Null(start.BreakawayTime);
        Assert.Equal(Expression.Constant(Rational.Zero), start.FinalSpeed.Value);
        Assert.Equal(Expression.Constant(new Rational(24)), start.FinalCurrent.Value);
        foreach (var load in new[] { 10, 11 })
        {
            var point = motor.At(24, load);
            Assert.Equal(MachineMode.Idle, point.Mode);
            Assert.Equal(Expression.Constant(Rational.Zero), point.Speed.Value);
            Assert.Equal(Expression.Constant(new Rational(24)), point.Current.Value);
            Assert.Equal(Expression.Constant(new Rational(10)), point.Torque.Value);
        }

        Assert.Equal(StartStatus.Runs, motor.StartUp(24, new Rational(999, 100)).Status);
        Assert.Equal(StartStatus.RunsBackward, motor.StartUp(0, 10, LoadKind.Driving).Status);

        // friction of 2 N m against 0.5 N m of motor torque: no motion
        Assert.Equal(Expression.Constant(Rational.Zero), motor.NoLoadSpeed(1).Value);
        Assert.Throws<ArgumentOutOfRangeException>(() => motor.At(24, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => motor.StartUp(24, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => motor.StartUp(-24));
        Assert.Throws<ArgumentOutOfRangeException>(() => motor.At(-24, 0));
    }

    private static InductionMachine Machine() => new(230, 50.Hertz(), 2,
        new StatorWinding(1.5, 2), 60, new RotorWinding(1, 2.5));

    [Theory]
    [InlineData(1, 25)]
    [InlineData(1, 1)]
    [InlineData(-1, 25)]
    [InlineData(8, 5)]
    public void AnOperatingPointSolvesTheEquivalentCircuit(int numerator, int denominator)
    {
        var slip = new Rational(numerator, denominator);
        double s = (double)numerator / denominator;
        var point = Machine().At(slip);
        Complex rotor = new(1 / s, 2.5), magnet = new(0, 60), stator = new(1.5, 2);
        var current = 230 / (stator + rotor * magnet / (rotor + magnet));
        var rotorCurrent = current * magnet / (rotor + magnet);
        var torque = 3 * rotorCurrent.Magnitude * rotorCurrent.Magnitude / s / (2 * Math.PI * 50 / 2);

        Assert.Equal(torque, D(point.Torque.Value), 1e-9);
        Assert.Equal(current.Magnitude, D(point.StatorCurrent.Value), 1e-9);
        Assert.Equal(current.Real / current.Magnitude, D(point.PowerFactor), 1e-9);
        Assert.Equal(3 * 230 * current.Real, D(point.InputPower.Value), 1e-8);
        Assert.Equal(D(point.InputPower.Value), D(point.CopperLosses.Value) + D(point.MechanicalPower.Value), 1e-8);
        Assert.Equal(s < 0 ? MachineMode.Generator : s > 1 ? MachineMode.Brake : MachineMode.Motor, point.Mode);
    }

    [Theory]
    [InlineData(MachineMode.Motor, 1)]
    [InlineData(MachineMode.Generator, -1)]
    public void TheBreakdownPointIsTheExtremum(MachineMode mode, int sign)
    {
        var machine = Machine();
        var breakdown = machine.Breakdown(mode);
        var s = D(breakdown.Slip);
        var t = D(breakdown.Torque.Value);
        var x = Var.New();
        var curve = machine.TorqueExpression(x);
        double At(double slip) => D(curve.Substitute(x, Expression.Constant(new Rational((long)Math.Round(slip * 1e9), 1_000_000_000))));

        Assert.Equal(t, At(s), 1e-7);
        Assert.True(sign * At(s * 1.01) < sign * t);
        Assert.True(sign * At(s * 0.99) < sign * t);
        Assert.Equal(sign, Math.Sign(s));
    }

    [Fact]
    public void SlipsForATorqueGiveThatTorque()
    {
        var machine = Machine();
        var slips = machine.SlipsFor(10);
        Assert.Equal(2, slips.Length);
        var x = Var.New();
        foreach (var slip in slips)
        {
            var back = machine.TorqueExpression(x).Substitute(x, slip);
            Assert.Equal(10, D(back), 1e-9);
        }

        Assert.True(D(slips[0]) < D(slips[1]));
        Assert.Empty(machine.SlipsFor(1000));
        Assert.True(D(machine.SlipsFor(-10)[0]) < 0);
    }

    [Fact]
    public void OperatingPointsBalanceTheLoad()
    {
        var machine = Machine();
        var load = LoadLine.Fan(20, 150);
        var points = machine.OperatingPoints(load);
        var stable = Assert.Single(points, p => p.Stability == RunningStability.Stable);
        var w = D(stable.Point.Speed.Value);
        Assert.Equal(20 * w * w / 22500, D(stable.Point.Torque.Value), 1e-6);
        Assert.InRange(D(Expression.Constant(stable.Point.Slip)), 0, D(machine.Breakdown().Slip));
    }

    [Fact]
    public void MisuseThrows()
    {
        Assert.ThrowsAny<ArgumentException>(() => DcMotor.PermanentMagnet(0, 1));
        Assert.Throws<InvalidOperationException>(() => DcMotor.PermanentMagnet(1, 1).StartUp(12));
        Assert.Throws<ArgumentOutOfRangeException>(() => Machine().Breakdown(MachineMode.Brake));
        Assert.ThrowsAny<ArgumentException>(() => new InductionMachine(230, 50, 0, new(1, 1), 60, new(1, 1)));
        Assert.ThrowsAny<Exception>(() => new InductionMachine(230, 50, 1, default, 60, default));
    }
}
