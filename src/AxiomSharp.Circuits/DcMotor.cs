using AxiomSharp.Control;
using AxiomSharp.LinearAlgebra;
using AxiomSharp.Visualization;

namespace AxiomSharp.Circuits;

/// <summary>What an electrical machine does at an operating point.</summary>
public enum MachineMode
{
    /// <summary>Not determined (the default value).</summary>
    Undetermined,

    /// <summary>Electrical power in, mechanical power out.</summary>
    Motor,

    /// <summary>Mechanical power in, electrical power out.</summary>
    Generator,

    /// <summary>Turning against the driving torque: power goes in from both sides.</summary>
    Brake,

    /// <summary>No exchange of mechanical power: standstill, no load or synchronous speed.</summary>
    Idle,
}

/// <summary>How the start of a direct current motor settles.</summary>
public enum DampingKind
{
    /// <summary>Not determined (the default value).</summary>
    Undetermined,

    /// <summary>Two real exponentials, no overshoot from the poles.</summary>
    Overdamped,

    /// <summary>A double exponent.</summary>
    Critical,

    /// <summary>A damped oscillation.</summary>
    Underdamped,
}

/// <summary>How a load torque acts.</summary>
public enum LoadKind
{
    /// <summary>
    /// A passive load such as a brake, a press or a conveyor (the default): it acts against the motion, holds at standstill at
    /// most what is applied, and never drives the rotor. Its torque is not negative.
    /// </summary>
    Resisting,

    /// <summary>
    /// An active load such as a hoist: its torque keeps its direction, against forward rotation, also at standstill, so it can
    /// turn the machine backwards. A negative torque pushes forward.
    /// </summary>
    Driving,
}

/// <summary>What the rotor does during a part of the start.</summary>
public enum RotorState
{
    /// <summary>Not determined (the default value).</summary>
    Undetermined,

    /// <summary>The rotor stands: friction (and a resisting load) holds it.</summary>
    AtRest,

    /// <summary>The rotor turns forward.</summary>
    Forward,

    /// <summary>The rotor turns backwards.</summary>
    Backward,
}

/// <summary>How a start ends.</summary>
public enum StartStatus
{
    /// <summary>Not determined (the default value).</summary>
    Undetermined,

    /// <summary>The motor tends to a forward speed.</summary>
    Runs,

    /// <summary>The torques never overcome friction and load in the end: the speed stays at zero.</summary>
    StaysAtRest,

    /// <summary>A driving load turns the machine backwards in the end.</summary>
    RunsBackward,
}

/// <summary>A steady operating point of a direct current motor.</summary>
/// <param name="Mode">Motor, generator, brake or idle.</param>
/// <param name="Speed">The angular speed in rad/s.</param>
/// <param name="Current">The armature current.</param>
/// <param name="Torque">The torque at the shaft that the load takes.</param>
/// <param name="InputPower">$U I$, negative when power returns to the source.</param>
/// <param name="OutputPower">$T \omega$.</param>
/// <param name="CopperLosses">$R I^2$.</param>
/// <param name="Efficiency">Output over input for a motor, the inverse for a generator; null otherwise.</param>
public sealed record DcOperation(
    MachineMode Mode,
    SiResult<AngularFrequency> Speed,
    SiResult<ElectricCurrent> Current,
    SiResult<Torque> Torque,
    SiResult<Power> InputPower,
    SiResult<Power> OutputPower,
    SiResult<Power> CopperLosses,
    Expression? Efficiency);

/// <summary>
/// A direct current motor with constant field (permanent magnet or separately excited): $U = R i + L\,di/dt + k\omega$,
/// $J\,d\omega/dt = k i - T - T_f \operatorname{sgn}\omega$. Ideal: linear magnetics, no armature reaction, no brush drop, no
/// iron losses. The friction torque $T_f$ is constant, acts against the motion and holds the standing rotor as long as the
/// other torques do not exceed it (static and sliding friction are equal). The supply voltage of a start or a load point is not
/// negative.
/// </summary>
public sealed class DcMotor
{
    private readonly Rational _r, _k, _friction;
    private readonly Rational? _l, _j;

    private DcMotor(Rational r, Rational k, Rational? l, Rational? j, Rational friction) => (_r, _k, _l, _j, _friction) = (r, k, l, j, friction);

    /// <summary>A permanent magnet motor; plain numbers are ohms, webers (= N·m/A = V·s/rad), henries, kg·m² and N·m.</summary>
    /// <param name="resistance">Armature resistance.</param>
    /// <param name="constant">The flux constant $k$.</param>
    /// <param name="inductance">Armature inductance, needed for the start.</param>
    /// <param name="inertia">Moment of inertia, needed for the start.</param>
    /// <param name="friction">Constant friction torque, zero when omitted.</param>
    public static DcMotor PermanentMagnet(Si<ElectricResistance> resistance, Si<MagneticFlux> constant, Si<Inductance> inductance = default,
        Si<RotationalInertia> inertia = default, Si<Torque> friction = default) =>
        new(PowerNumbers.Positive(resistance, "armature resistance"), PowerNumbers.Positive(constant, "motor constant"),
            inductance.ValueOrNull is null ? null : PowerNumbers.Positive(inductance, "armature inductance"),
            inertia.ValueOrNull is null ? null : PowerNumbers.Positive(inertia, "moment of inertia"),
            friction.ValueOrNull is null ? Rational.Zero : PowerNumbers.NotNegative(friction, "friction torque"));

    /// <summary>A separately excited motor with constant field current: $k = M_{af} I_f$.</summary>
    /// <param name="resistance">Armature resistance.</param>
    /// <param name="mutual">Mutual inductance between field and armature, $M_{af}$.</param>
    /// <param name="fieldCurrent">The field current.</param>
    /// <param name="inductance">Armature inductance, needed for the start.</param>
    /// <param name="inertia">Moment of inertia, needed for the start.</param>
    /// <param name="friction">Constant friction torque, zero when omitted.</param>
    public static DcMotor SeparatelyExcited(Si<ElectricResistance> resistance, Si<Inductance> mutual, Si<ElectricCurrent> fieldCurrent,
        Si<Inductance> inductance = default, Si<RotationalInertia> inertia = default, Si<Torque> friction = default) =>
        PermanentMagnet(resistance, PowerNumbers.E(PowerNumbers.Positive(mutual, "mutual inductance") * PowerNumbers.Positive(fieldCurrent, "field current")),
            inductance, inertia, friction);

    /// <summary>The same machine with another field, for field weakening.</summary>
    public DcMotor WithConstant(Si<MagneticFlux> constant) => new(_r, PowerNumbers.Positive(constant, "motor constant"), _l, _j, _friction);

    private static Expression E(Rational value) => PowerNumbers.E(value);

    private DcOperation Point(Rational u, Rational speed, Rational current, Rational torque)
    {
        Rational input = u * current, output = torque * speed;
        var mode = speed.IsZero || torque.IsZero ? MachineMode.Idle
            : output.IsPositive ? MachineMode.Motor
            : input.IsNegative ? MachineMode.Generator
            : MachineMode.Brake;
        Expression? efficiency = mode switch
        {
            MachineMode.Motor when input.IsPositive => E(output / input),
            MachineMode.Generator => E(input / output),
            _ => null,
        };
        return new(mode, new(E(speed)), new(E(current)), new(E(torque)), new(E(input)), new(E(output)), new(E(_r * current * current)), efficiency);
    }

    private static Rational Supply(Si<ElectricPotential> voltage) => PowerNumbers.NotNegative(voltage, "voltage");

    // the torque that holds against any motion (friction and a resisting load) and the torque that keeps its direction
    private (Rational Holding, Rational Active) Torques(Rational load, LoadKind kind) => kind switch
    {
        LoadKind.Resisting when load.IsNegative => throw new ArgumentOutOfRangeException(nameof(load),
            $"A resisting load torque is not negative ({load}): a load that drives the machine is LoadKind.Driving."),
        LoadKind.Resisting => (_friction + load, Rational.Zero),
        LoadKind.Driving => (_friction, load),
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown kind of load."),
    };

    /// <summary>
    /// The steady state at a supply voltage and a load torque. The motor stands, with the current $U/R$, when friction and load
    /// hold it; a driving load can turn it backwards.
    /// </summary>
    public DcOperation At(Si<ElectricPotential> voltage, Si<Torque> load, LoadKind kind = LoadKind.Resisting)
    {
        var u = Supply(voltage);
        var t = PowerNumbers.Number(load, "load torque");
        var (holding, active) = Torques(t, kind);
        var drive = _k * u / _r - active;
        bool stands = Rational.Abs(drive) <= holding;
        var current = stands ? u / _r : (drive.IsPositive ? active + holding : active - holding) / _k;
        var speed = stands ? Rational.Zero : (u - _r * current) / _k;

        // a standing resisting load takes only what is left of the motor torque after friction
        var shaft = !stands || kind == LoadKind.Driving ? t
            : _k * current > _friction ? _k * current - _friction
            : Rational.Zero;
        if (Steps.IsRecording)
        {
            Steps.AddFormula(stands ? "The rotor stands: friction and load hold it" : "Torque balance",
                $"I = {E(current).ToLatex()}\\,\\mathrm A");
            Steps.AddFormula("Armature circuit", $"\\omega = {E(speed).ToLatex()}\\,\\mathrm{{rad/s}}");
        }

        return Point(u, speed, current, shaft);
    }

    /// <summary>The steady state at a supply voltage and a given speed.</summary>
    public DcOperation AtSpeed(Si<ElectricPotential> voltage, Si<AngularFrequency> speed)
    {
        var u = PowerNumbers.Number(voltage, "voltage");
        var w = PowerNumbers.Number(speed, "speed");
        var current = (u - _k * w) / _r;
        var motor = _k * current;
        var torque = w.IsPositive ? motor - _friction
            : w.IsNegative ? motor + _friction
            : Rational.Abs(motor) <= _friction ? Rational.Zero
            : motor.IsPositive ? motor - _friction : motor + _friction;
        return Point(u, w, current, torque);
    }

    /// <summary>The speed without load; zero when the motor cannot overcome its friction.</summary>
    public SiResult<AngularFrequency> NoLoadSpeed(Si<ElectricPotential> voltage) => At(voltage, 0).Speed;

    /// <summary>The largest resisting load torque at standstill, zero when friction takes all of the motor torque.</summary>
    public SiResult<Torque> StallTorque(Si<ElectricPotential> voltage)
    {
        var torque = _k * Supply(voltage) / _r - _friction;
        return new(E(torque.IsPositive ? torque : Rational.Zero));
    }

    /// <summary>The voltage that turns the load torque (signed, against forward rotation) at the wanted speed.</summary>
    public SiResult<ElectricPotential> VoltageFor(Si<AngularFrequency> speed, Si<Torque> load)
    {
        var w = PowerNumbers.Number(speed, "speed");
        var torque = PowerNumbers.Number(load, "load torque") + (w.IsNegative ? -_friction : _friction);
        return new(E(_k * w + _r * torque / _k));
    }

    /// <summary>Speed over load torque at a voltage, from no load to standstill.</summary>
    public SvgPlot SpeedTorquePlot(Si<ElectricPotential> voltage)
    {
        var u = PowerNumbers.Number(voltage, "voltage");
        var stall = StallTorque(voltage).Value.Evaluate();
        var free = At(voltage, 0).Speed.Value.Evaluate();
        if (!stall.IsPositive || !u.IsPositive)
        {
            throw new InvalidOperationException("The motor does not turn forward at this voltage.");
        }

        double top = stall.ToDouble(), speed = free.ToDouble();
        var plot = new SvgPlot(390, 280) { Title = "Speed over load torque", XLabel = "T in N·m", YLabel = "ω in rad/s", Id = "dc-speed", NiceBounds = true };
        plot.AddLines([new Polyline([new(0, speed), new(top, 0)])], new PlotRect(0, top, 0, speed), new SeriesStyle { Width = 2 });
        return plot;
    }

    /// <summary>
    /// The start from standstill without current when the voltage is switched on: first the rotor stands while the current rises,
    /// then, once the motor torque overcomes friction and load, the exact solution of the linear system from there. A driving
    /// load above the friction turns the machine backwards first; every change of direction begins a new phase.
    /// </summary>
    /// <param name="voltage">The supply voltage, not negative.</param>
    /// <param name="load">The load torque, zero when omitted.</param>
    /// <param name="kind">Whether the load resists (the default) or drives.</param>
    /// <exception cref="InvalidOperationException">The motor was given without inductance or inertia.</exception>
    public DcStart StartUp(Si<ElectricPotential> voltage, Si<Torque> load = default, LoadKind kind = LoadKind.Resisting)
    {
        var (l, j) = Dynamics();
        var u = Supply(voltage);
        var torque = load.ValueOrNull is null ? Rational.Zero : PowerNumbers.Number(load, "load torque");
        var (holding, active) = Torques(torque, kind);
        return DcStart.Solve(_r, _k, l, j, u, holding, active);
    }

    /// <summary>
    /// The linear model with the inputs voltage and load torque and the outputs current and speed, for the simulators. It holds
    /// while the rotor turns forward, with the friction torque added to the load input; it knows neither the standing rotor nor
    /// the reversal of friction.
    /// </summary>
    public StateSpace ToStateSpace()
    {
        var (l, j) = Dynamics();
        var zero = E(0);
        var one = E(1);
        return new StateSpace(
            new Matrix(new[,] { { E(-_r / l), E(-_k / l) }, { E(_k / j), zero } }),
            new Matrix(new[,] { { E(1 / l), zero }, { zero, E(-1 / j) } }),
            new Matrix(new[,] { { one, zero }, { zero, one } }));
    }

    private (Rational L, Rational J) Dynamics() => _l is { } l && _j is { } j
        ? (l, j)
        : throw new InvalidOperationException("The start needs the armature inductance and the moment of inertia of the motor.");
}
