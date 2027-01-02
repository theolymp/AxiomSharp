using AxiomSharp.Visualization;

namespace AxiomSharp.Circuits;

/// <summary>Resistance and leakage reactance of one phase of the stator winding, at the rated frequency.</summary>
public readonly record struct StatorWinding(Si<ElectricResistance> Resistance, Si<ElectricResistance> LeakageReactance);

/// <summary>Resistance and leakage reactance of one phase of the rotor, referred to the stator, at the rated frequency.</summary>
public readonly record struct RotorWinding(Si<ElectricResistance> Resistance, Si<ElectricResistance> LeakageReactance);

/// <summary>Whether an operating point is held after a small disturbance of the speed.</summary>
public enum RunningStability
{
    /// <summary>Not determined (the default value).</summary>
    Undetermined,

    /// <summary>The speed returns.</summary>
    Stable,

    /// <summary>The speed runs away from the point.</summary>
    Unstable,
}

/// <summary>A load torque as a polynomial of the angular speed: constant, linear (a line) or a fan.</summary>
public sealed class LoadLine
{
    private LoadLine(Rational constant, Rational linear, Rational quadratic) => (C0, C1, C2) = (constant, linear, quadratic);

    internal Rational C0 { get; }

    internal Rational C1 { get; }

    internal Rational C2 { get; }

    /// <summary>The same torque at every speed.</summary>
    public static LoadLine Constant(Si<Torque> torque) => new(PowerNumbers.Number(torque, "load torque"), 0, 0);

    /// <summary>The line from the torque at standstill to the torque at a speed.</summary>
    public static LoadLine Through(Si<Torque> atStandstill, Si<Torque> torque, Si<AngularFrequency> speed)
    {
        var start = PowerNumbers.Number(atStandstill, "torque at standstill");
        return new(start, (PowerNumbers.Number(torque, "load torque") - start) / PowerNumbers.Positive(speed, "speed"), 0);
    }

    /// <summary>
    /// A fan or pump turning forward: the torque grows with the square of the speed and has the given value at the given speed.
    /// The model holds for $\omega \ge 0$ only: operating points with a slip above 1 are left out and the curve ends at standstill.
    /// </summary>
    public static LoadLine Fan(Si<Torque> torque, Si<AngularFrequency> speed)
    {
        var w = PowerNumbers.Positive(speed, "speed");
        return new(0, 0, PowerNumbers.NotNegative(torque, "load torque") / (w * w));
    }

    /// <summary>The load torque at a speed.</summary>
    public SiResult<Torque> At(Si<AngularFrequency> speed)
    {
        var w = PowerNumbers.Number(speed, "speed");
        return new(PowerNumbers.E(C0 + (C1 + C2 * w) * w));
    }
}

/// <summary>An operating point of an induction machine at a given slip.</summary>
/// <param name="Mode">Motor ($0 &lt; s \le 1$), generator ($s &lt; 0$), brake ($s &gt; 1$) or idle ($s = 0$).</param>
/// <param name="Slip">$s = (\omega_s - \omega)/\omega_s$.</param>
/// <param name="Speed">The angular speed of the shaft.</param>
/// <param name="Torque">The electromagnetic torque.</param>
/// <param name="StatorCurrent">The RMS current of one stator phase.</param>
/// <param name="PowerFactor">Active over apparent input power (negative in generator operation).</param>
/// <param name="InputPower">Active electrical power of the three phases.</param>
/// <param name="AirGapPower">Power crossing the air gap, $T \omega_s$.</param>
/// <param name="MechanicalPower">$T \omega$.</param>
/// <param name="CopperLosses">Stator and rotor losses.</param>
/// <param name="Efficiency">Mechanical over electrical for a motor, the inverse for a generator; null otherwise.</param>
public sealed record InductionPoint(
    MachineMode Mode,
    Rational Slip,
    SiResult<AngularFrequency> Speed,
    SiResult<Torque> Torque,
    SiResult<ElectricCurrent> StatorCurrent,
    Expression PowerFactor,
    SiResult<Power> InputPower,
    SiResult<Power> AirGapPower,
    SiResult<Power> MechanicalPower,
    SiResult<Power> CopperLosses,
    Expression? Efficiency);

/// <summary>The largest torque and the slip where it appears.</summary>
public sealed record BreakdownPoint(MachineMode Mode, SiResult<Torque> Torque, Expression Slip);

/// <summary>An intersection of the torque curve with a load line; the slip is rounded.</summary>
public sealed record LoadPoint(InductionPoint Point, RunningStability Stability);

/// <summary>
/// A three-phase induction machine as the single-phase equivalent circuit: $R_1 + jX_1$ in series with the magnetising reactance
/// $jX_m$ in parallel to $R_2'/s + jX_2'$. Ideal: sinusoidal steady state at the rated frequency, constant parameters (no skin
/// effect, no saturation), no iron, friction or windage losses.
/// </summary>
public sealed class InductionMachine
{
    private readonly Rational _u, _f, _r1, _x1, _xm, _r2, _x2, _rth, _xth, _v2;
    private readonly int _pairs;

    /// <summary>A machine; plain numbers are volts (RMS of one phase), hertz and ohms.</summary>
    /// <param name="phaseVoltage">RMS voltage across one phase of the stator (star: line voltage over $\sqrt 3$).</param>
    /// <param name="frequency">Supply frequency, at which the reactances hold.</param>
    /// <param name="polePairs">Number of pole pairs.</param>
    /// <param name="stator">Stator winding.</param>
    /// <param name="magnetizingReactance">$X_m$.</param>
    /// <param name="rotor">Rotor winding, referred to the stator.</param>
    public InductionMachine(Si<ElectricPotential> phaseVoltage, Si<Frequency> frequency, int polePairs, StatorWinding stator,
        Si<ElectricResistance> magnetizingReactance, RotorWinding rotor)
    {
        _u = PowerNumbers.Positive(phaseVoltage, "phase voltage");
        _f = PowerNumbers.Positive(frequency, "frequency");
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(polePairs);
        _pairs = polePairs;
        _r1 = PowerNumbers.NotNegative(stator.Resistance, "stator resistance");
        _x1 = PowerNumbers.NotNegative(stator.LeakageReactance, "stator leakage reactance");
        _xm = PowerNumbers.Positive(magnetizingReactance, "magnetising reactance");
        _r2 = PowerNumbers.Positive(rotor.Resistance, "rotor resistance");
        _x2 = PowerNumbers.NotNegative(rotor.LeakageReactance, "rotor leakage reactance");

        // Thevenin source seen by the rotor branch: jXm (R1 + jX1) / (R1 + j (X1 + Xm))
        var x = _x1 + _xm;
        var norm = _r1 * _r1 + x * x;
        _rth = _xm * _xm * _r1 / norm;
        _xth = _xm * (_r1 * _r1 + _x1 * x) / norm;
        _v2 = _u * _u * _xm * _xm / norm;
    }

    private static Expression E(Rational value) => PowerNumbers.E(value);

    /// <summary>The speed of the rotating field, $\omega_s = 2\pi f / p$.</summary>
    public SiResult<AngularFrequency> SynchronousSpeed => new(E(2 * _f / _pairs) * Expression.Pi);

    // torque = Scale(s) / pi, with Scale rational for a rational slip
    private Rational TorqueTimesPi(Rational s)
    {
        if (s.IsZero)
        {
            return Rational.Zero;
        }

        Rational a = _rth * s + _r2, b = (_xth + _x2) * s;
        return 3 * _v2 * _r2 * s / (a * a + b * b) * _pairs / (2 * _f);
    }

    /// <summary>The torque at a slip, $T = \frac{3 |V_{th}|^2 R_2'/s}{\omega_s ((R_{th} + R_2'/s)^2 + X^2)}$.</summary>
    public SiResult<Torque> Torque(Rational slip) => new((E(TorqueTimesPi(slip)) / Expression.Pi).Simplify());

    /// <summary>The torque as a formula of the slip.</summary>
    public Expression TorqueExpression(VariableExpression slip)
    {
        ArgumentNullException.ThrowIfNull(slip);
        var a = E(_rth) * slip + E(_r2);
        var b = E(_xth + _x2) * slip;
        return E(3 * _v2 * _r2 * _pairs / (2 * _f)) * slip / (Expression.Pow(a, E(2)) + Expression.Pow(b, E(2))) / Expression.Pi;
    }

    /// <summary>The torque at standstill.</summary>
    public SiResult<Torque> StartingTorque => Torque(1);

    /// <summary>The operating point at a slip: 0 is synchronous speed, 1 standstill.</summary>
    public InductionPoint At(Rational slip) => Point(slip, Torque(slip), approximate: null);

    private InductionPoint Point(Rational s, SiResult<Torque> torque, int? approximate)
    {
        // rotor branch R2/s + jX2 as admittance, then in parallel with jXm, then in series with the stator
        Rational gr = 0, br = 0;
        if (!s.IsZero)
        {
            var re = _r2 / s;
            var n = re * re + _x2 * _x2;
            gr = re / n;
            br = -_x2 / n;
        }

        Rational g = gr, b = br - 1 / _xm;
        var y2 = g * g + b * b;
        Rational rz = _r1 + g / y2, xz = _x1 - b / y2;
        var z2 = rz * rz + xz * xz;
        var input = 3 * _u * _u * rz / z2;
        var current2 = _u * _u / z2;

        // voltage across the parallel branches is I1 / Y, the rotor current that voltage times the rotor admittance
        var rotor2 = current2 / y2 * (gr * gr + br * br);
        var copper = 3 * (_r1 * current2 + _r2 * rotor2);
        var airGap = s.IsZero ? Rational.Zero : 3 * rotor2 * _r2 / s;
        var mechanical = airGap * (1 - s);
        var mode = s.IsZero ? MachineMode.Idle : s.IsNegative ? MachineMode.Generator : s > 1 ? MachineMode.Brake : MachineMode.Motor;
        Expression? efficiency = mode switch
        {
            MachineMode.Motor => E(mechanical / input),
            MachineMode.Generator when input.IsNegative => E(input / mechanical),
            _ => null,
        };
        var speed = (E(2 * _f / _pairs * (1 - s)) * Expression.Pi).Simplify();
        Expression R(Expression e) => approximate is { } digits ? PowerNumbers.Rounded(PowerNumbers.Value(e, digits + 6), digits) : e;
        return new(mode, s, new(R(speed)), new(R(torque.Value)), new(R(PowerNumbers.Sqrt(current2))),
            R((E(rz) * PowerNumbers.Sqrt(1 / z2)).Simplify()), new(R(E(input))), new(R(E(airGap))), new(R(E(mechanical))), new(R(E(copper))),
            efficiency is null ? null : R(efficiency));
    }

    /// <summary>The breakdown point: the largest torque as motor or as generator.</summary>
    /// <param name="mode"><see cref="MachineMode.Motor"/> or <see cref="MachineMode.Generator"/>.</param>
    public BreakdownPoint Breakdown(MachineMode mode = MachineMode.Motor)
    {
        if (mode is not (MachineMode.Motor or MachineMode.Generator))
        {
            throw new ArgumentOutOfRangeException(nameof(mode), mode, "A breakdown point exists as motor and as generator.");
        }

        var x = _xth + _x2;
        var z = PowerNumbers.Sqrt(_rth * _rth + x * x);
        var sign = mode == MachineMode.Motor ? 1 : -1;
        var slip = (E(sign * _r2) / z).Simplify();
        var torque = (E(sign * 3 * _v2 * _pairs / (4 * _f)) / (E(sign * _rth) + z) / Expression.Pi).Simplify();
        if (Steps.IsRecording)
        {
            Steps.AddFormula("Breakdown where R2'/s matches the Thevenin impedance",
                $"s_b = \\pm\\frac{{R_2'}}{{\\sqrt{{R_{{th}}^2 + (X_{{th}} + X_2')^2}}}} = {slip.ToLatex()}");
        }

        return new(mode, new(torque), slip);
    }

    /// <summary>
    /// The slips that give a torque, from $y^2 + (2 R_{th} - \frac{3|V_{th}|^2}{T\omega_s}) y + R_{th}^2 + X^2 = 0$ with $y = R_2'/s$;
    /// empty beyond breakdown, ordered by the distance of the slip from zero. Motor torques are positive.
    /// </summary>
    public ImmutableArray<Expression> SlipsFor(Si<Torque> torque)
    {
        var t = PowerNumbers.Number(torque, "torque");
        if (t.IsZero)
        {
            return [E(0)];
        }

        // b = 2 Rth - k pi^-1 ... with omega_s = 2 pi f / p
        var k = 3 * _v2 * _pairs / (2 * _f * t);
        var b = E(2 * _rth) - E(k) / Expression.Pi;
        var x = _xth + _x2;
        var constant = _rth * _rth + x * x;
        var discriminant = Expression.Pow(b, E(2)) - E(4 * constant);
        var sign = discriminant.Evaluate(60);
        if (sign.IsNegative)
        {
            return [];
        }

        // the two roots y have the product R^2 + X^2 > 0, so both have the sign of -b
        var root = Expression.Pow(discriminant, E(new Rational(1, 2)));
        var direction = t.IsPositive ? 1 : -1;
        var middle = b.Evaluate(30);
        if (direction > 0 ? !middle.IsNegative : middle.IsNegative)
        {
            return [];
        }

        var large = (-b + E(direction) * root) / E(2);
        var small = (-b - E(direction) * root) / E(2);
        return [E(_r2) / large, E(_r2) / small];
    }

    /// <summary>
    /// All points where the machine torque equals the load torque, with their stability. The slips are rounded to
    /// <paramref name="digits"/> decimal places (1 to 200).
    /// </summary>
    public ImmutableArray<LoadPoint> OperatingPoints(LoadLine load, int digits = 12)
    {
        ArgumentNullException.ThrowIfNull(load);
        PowerNumbers.CheckDigits(digits);
        int work = digits + 20;
        var pi = RationalMath.Pi(work);
        var ws = 2 * pi * _f / _pairs;

        // T_load(ws (1 - s)) as a polynomial in s, times the denominator of the torque
        var q0 = load.C0 + (load.C1 + load.C2 * ws) * ws;
        var q1 = -(load.C1 + 2 * load.C2 * ws) * ws;
        var q2 = load.C2 * ws * ws;
        var x = _xth + _x2;
        Rational d0 = _r2 * _r2, d1 = 2 * _rth * _r2, d2 = _rth * _rth + x * x;
        var scale = 3 * _v2 * _r2 * _pairs / (2 * _f) / pi;
        Rational[] polynomial =
        [
            -q0 * d0,
            scale - q0 * d1 - q1 * d0,
            -q0 * d2 - q1 * d1 - q2 * d0,
            -q1 * d2 - q2 * d1,
            -q2 * d2,
        ];
        for (int i = 0; i < polynomial.Length; i++)
        {
            polynomial[i] = RationalMath.Round(polynomial[i], work);
        }

        var points = new List<LoadPoint>();
        foreach (var root in PowerNumbers.Roots(polynomial, digits + 4))
        {
            var s = RationalMath.Round(root, digits);
            if (!load.C2.IsZero && s > 1)
            {
                continue;
            }

            var h = new Rational(1, System.Numerics.BigInteger.Pow(10, Math.Max(2, digits / 2 + 2)));
            var slope = Difference(s + h) - Difference(s - h);
            var stability = slope.IsPositive ? RunningStability.Stable : slope.IsNegative ? RunningStability.Unstable : RunningStability.Undetermined;
            var torque = new SiResult<Torque>(PowerNumbers.Rounded(TorqueTimesPi(s) / pi, digits));
            points.Add(new(Point(s, torque, digits), stability));
        }

        Rational Difference(Rational s)
        {
            var w = ws * (1 - s);
            return TorqueTimesPi(s) / pi - (load.C0 + (load.C1 + load.C2 * w) * w);
        }

        return [.. points];
    }

    /// <summary>The torque over the slip from <paramref name="from"/> to <paramref name="to"/>, with a load line if given.</summary>
    public SvgPlot TorquePlot(Rational from, Rational to, LoadLine? load = null)
    {
        if (to <= from)
        {
            throw new ArgumentException("The range of the slip is empty.", nameof(to));
        }

        var machine = new List<PlotPoint>();
        var line = new List<PlotPoint>();
        var ws = 2 * Math.PI * _f.ToDouble() / _pairs;
        for (int k = 0; k <= 400; k++)
        {
            var s = from + (to - from) * k / 400;
            machine.Add(new(s.ToDouble(), TorqueTimesPi(s).ToDouble() / Math.PI));
            if (load is not null && (load.C2.IsZero || s <= 1))
            {
                var w = ws * (1 - s.ToDouble());
                line.Add(new(s.ToDouble(), load.C0.ToDouble() + (load.C1.ToDouble() + load.C2.ToDouble() * w) * w));
            }
        }

        double min = Math.Min(machine.Min(p => p.Y), line.Count > 0 ? line.Min(p => p.Y) : 0);
        double max = Math.Max(machine.Max(p => p.Y), line.Count > 0 ? line.Max(p => p.Y) : 0);
        var bounds = new PlotRect(from.ToDouble(), to.ToDouble(), min - (max - min) / 12, max + (max - min) / 12);
        var plot = new SvgPlot(390, 280) { Title = "Torque over slip", XLabel = "slip s", YLabel = "T in N·m", Id = "induction", NiceBounds = true };
        plot.AddLines([new Polyline([.. machine])], bounds, new SeriesStyle { Width = 2, Label = "machine" });
        if (load is not null)
        {
            plot.AddLines([new Polyline([.. line])], bounds, new SeriesStyle { Width = 2, Dash = 6, Label = "load" });
        }

        return plot;
    }
}
