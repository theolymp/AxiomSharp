
namespace AxiomSharp.Circuits;

/// <summary>The three basic switched DC converters.</summary>
public enum ConverterTopology
{
    /// <summary>Step down: $0 &lt; V &lt; V_{in}$.</summary>
    Buck,

    /// <summary>Step up: $V &gt; V_{in}$.</summary>
    Boost,

    /// <summary>Inverting buck-boost; voltages are magnitudes of the reversed output.</summary>
    BuckBoost,
}

/// <summary>Whether the inductor current stays above zero.</summary>
public enum ConductionMode
{
    /// <summary>Not determined (the default value).</summary>
    Undetermined,

    /// <summary>The inductor current never reaches zero.</summary>
    Continuous,

    /// <summary>The inductor current just touches zero once per period.</summary>
    Boundary,

    /// <summary>The inductor current is zero during a part of each period.</summary>
    Discontinuous,
}

/// <summary>
/// The operating point with a constant output voltage over the period (small ripple), all values exact. Voltages in volts,
/// currents in amperes; $K = 2Lf/R$ against $K_{crit}$ decides the mode.
/// </summary>
public sealed record ConverterAnalysis(
    ConductionMode Mode,
    SiResult<ElectricPotential> OutputVoltage,
    Expression ConversionRatio,
    SiResult<Inductance> CriticalInductance,
    SiResult<ElectricResistance> CriticalLoad,
    Expression SecondInterval,
    SiResult<ElectricCurrent> InductorCurrent,
    SiResult<ElectricCurrent> PeakCurrent,
    SiResult<ElectricCurrent> CurrentRipple,
    SiResult<ElectricPotential> VoltageRipple);

/// <summary>A duty cycle for a wanted output voltage and the mode the converter runs in with it.</summary>
public sealed record DutyDesign(Expression Duty, ConductionMode Mode);

/// <summary>
/// A buck, boost or inverting buck-boost converter with a resistive load, ideal switches (no voltage drop, no switching time),
/// a lossless inductor and capacitor, a stiff source and a fixed duty cycle (no control loop). All values are exact rational numbers.
/// </summary>
public sealed partial class SwitchedConverter
{
    private SwitchedConverter(ConverterTopology topology, Rational input, Rational duty, Rational frequency, Rational inductance, Rational capacitance, Rational load)
    {
        if (!duty.IsPositive || duty >= Rational.One)
        {
            throw new ArgumentOutOfRangeException(nameof(duty), $"The duty cycle lies between 0 and 1, not {duty}.");
        }

        (Topology, Input, Duty, Rate, L, C, R) = (topology, input, duty, frequency, inductance, capacitance, load);
    }

    /// <summary>Which converter.</summary>
    public ConverterTopology Topology { get; }

    /// <summary>The share of the period the switch is on.</summary>
    public Rational Duty { get; }

    internal Rational Input { get; }

    internal Rational Rate { get; }

    internal Rational L { get; }

    internal Rational C { get; }

    internal Rational R { get; }

    private static SwitchedConverter Of(ConverterTopology topology, Si<ElectricPotential> input, Rational duty, Si<Frequency> frequency,
        Si<Inductance> inductance, Si<Capacitance> capacitance, Si<ElectricResistance> load) =>
        new(topology, PowerNumbers.Positive(input, "input voltage"), duty, PowerNumbers.Positive(frequency, "switching frequency"),
            PowerNumbers.Positive(inductance, "inductance"), PowerNumbers.Positive(capacitance, "capacitance"),
            PowerNumbers.Positive(load, "load resistance"));

    /// <summary>A step-down converter; plain numbers are volts, hertz, henries, farads and ohms.</summary>
    public static SwitchedConverter Buck(Si<ElectricPotential> input, Rational duty, Si<Frequency> frequency, Si<Inductance> inductance,
        Si<Capacitance> capacitance, Si<ElectricResistance> load) =>
        Of(ConverterTopology.Buck, input, duty, frequency, inductance, capacitance, load);

    /// <summary>A step-up converter; plain numbers are volts, hertz, henries, farads and ohms.</summary>
    public static SwitchedConverter Boost(Si<ElectricPotential> input, Rational duty, Si<Frequency> frequency, Si<Inductance> inductance,
        Si<Capacitance> capacitance, Si<ElectricResistance> load) =>
        Of(ConverterTopology.Boost, input, duty, frequency, inductance, capacitance, load);

    /// <summary>An inverting buck-boost converter; plain numbers are volts, hertz, henries, farads and ohms.</summary>
    public static SwitchedConverter BuckBoost(Si<ElectricPotential> input, Rational duty, Si<Frequency> frequency, Si<Inductance> inductance,
        Si<Capacitance> capacitance, Si<ElectricResistance> load) =>
        Of(ConverterTopology.BuckBoost, input, duty, frequency, inductance, capacitance, load);

    /// <summary>The same converter with another duty cycle.</summary>
    public SwitchedConverter WithDuty(Rational duty) => new(Topology, Input, duty, Rate, L, C, R);

    /// <summary>The same converter with another inductance.</summary>
    public SwitchedConverter WithInductance(Si<Inductance> inductance) =>
        new(Topology, Input, Duty, Rate, PowerNumbers.Positive(inductance, "inductance"), C, R);

    /// <summary>The same converter with another capacitance.</summary>
    public SwitchedConverter WithCapacitance(Si<Capacitance> capacitance) =>
        new(Topology, Input, Duty, Rate, L, PowerNumbers.Positive(capacitance, "capacitance"), R);

    /// <summary>The same converter with another load.</summary>
    public SwitchedConverter WithLoad(Si<ElectricResistance> load) =>
        new(Topology, Input, Duty, Rate, L, C, PowerNumbers.Positive(load, "load resistance"));

    private Rational K => 2 * L * Rate / R;

    private Rational CriticalK(Rational duty) => Topology switch
    {
        ConverterTopology.Buck => 1 - duty,
        ConverterTopology.Boost => duty * (1 - duty) * (1 - duty),
        _ => (1 - duty) * (1 - duty),
    };

    private Rational ContinuousRatio(Rational duty) => Topology switch
    {
        ConverterTopology.Buck => duty,
        ConverterTopology.Boost => 1 / (1 - duty),
        _ => duty / (1 - duty),
    };

    private static Expression E(Rational value) => PowerNumbers.E(value);

    /// <summary>The operating point with constant output voltage, with the worked steps.</summary>
    public ConverterAnalysis Analyze()
    {
        Rational d = Duty, k = K, critical = CriticalK(d), period = 1 / Rate;
        var mode = k > critical ? ConductionMode.Continuous : k == critical ? ConductionMode.Boundary : ConductionMode.Discontinuous;
        bool discontinuous = mode == ConductionMode.Discontinuous;
        Expression ratio = !discontinuous ? E(ContinuousRatio(d)) : Topology switch
        {
            ConverterTopology.Buck => E(2) / (E(1) + PowerNumbers.Sqrt(1 + 4 * k / (d * d))),
            ConverterTopology.Boost => (E(1) + PowerNumbers.Sqrt(1 + 4 * d * d / k)) / E(2),
            _ => E(d) * PowerNumbers.Sqrt(1 / k),
        };
        var output = (E(Input) * ratio).Simplify();
        var load = (output / E(R)).Simplify();
        Expression second, average, peak, ripple, charge;
        if (!discontinuous)
        {
            second = E(1 - d);
            average = Topology == ConverterTopology.Buck ? load : (load / E(1 - d)).Simplify();
            var onVoltage = Topology == ConverterTopology.Buck ? Input - Input * d : Input;
            var swing = onVoltage * d / (L * Rate);
            ripple = E(swing);
            peak = (average + E(swing / 2)).Simplify();
            if (Topology == ConverterTopology.Buck)
            {
                charge = E(swing * period / 8);
            }
            else
            {
                // boost and buck-boost: the capacitor charges only while the switch is off
                var i = PowerNumbers.Value(load, 40);
                var mean = PowerNumbers.Value(average, 40);
                charge = mean - swing / 2 >= i
                    ? load * E(d * period)
                    : Expression.Pow(peak - load, E(2)) * E((1 - d) * period / (2 * swing));
            }
        }
        else
        {
            var high = Topology == ConverterTopology.Buck ? E(Input) - output : E(Input);
            peak = (high * E(d / (L * Rate))).Simplify();
            second = (Topology switch
            {
                ConverterTopology.Buck => E(d) * (E(Input) - output) / output,
                ConverterTopology.Boost => E(d * Input) / (output - E(Input)),
                _ => E(d * Input) / output,
            }).Simplify();
            ripple = peak;
            average = (peak * (E(d) + second) / E(2)).Simplify();
            var conducting = Topology == ConverterTopology.Buck ? E(d) + second : second;
            charge = Expression.Pow(peak - load, E(2)) * conducting * E(period) / (E(2) * peak);
        }

        var voltageRipple = (charge / E(C)).Simplify();
        var criticalL = critical * R / (2 * Rate);
        var criticalR = 2 * L * Rate / critical;
        if (Steps.IsRecording)
        {
            Steps.AddFormula($"{Topology}: load factor against its limit",
                $"K = 2Lf/R = {E(k).ToLatex()},\\ K_{{crit}} = {E(critical).ToLatex()}\\Rightarrow\\text{{{mode}}}");
            Steps.AddFormula("Volt-second balance of the inductor", $"V = {output.ToLatex()}\\,\\mathrm V");
            Steps.AddFormula("Ripple of the capacitor from its charge", $"\\Delta v = \\Delta Q / C = {voltageRipple.ToLatex()}\\,\\mathrm V");
        }

        return new(mode, new(output), ratio, new(E(criticalL)), new(E(criticalR)), second, new(average), new(peak), new(ripple), new(voltageRipple));
    }

    /// <summary>
    /// The duty cycle that gives the wanted output voltage (constant-voltage analysis) with this inductance and load. The voltage
    /// may be an exact expression without letters, such as the radical of <see cref="Analyze"/> in discontinuous conduction.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The converter cannot reach the voltage.</exception>
    public DutyDesign DutyFor(Si<ElectricPotential> output)
    {
        var e = output.ValueOrNull ?? throw new ArgumentException("No output voltage was given.", nameof(output));
        e = e is ConstantExpression ? e : e.Simplify();
        if (e is ConstantExpression { IsApproximate: true })
        {
            throw new ArgumentException($"The output voltage must be exact, not the rounded value {e}.", nameof(output));
        }

        // the exact number where there is one, otherwise 40 digits to choose the case
        var exact = e is ConstantExpression;
        var v = PowerNumbers.Value(e, 40);
        if (!v.IsPositive || (Topology == ConverterTopology.Buck && v >= Input) || (Topology == ConverterTopology.Boost && v <= Input))
        {
            throw new ArgumentOutOfRangeException(nameof(output), $"A {Topology} converter fed with {Input} V cannot give {e} V.");
        }

        var m = v / Input;
        var duty = Topology switch
        {
            ConverterTopology.Buck => m,
            ConverterTopology.Boost => 1 - 1 / m,
            _ => m / (1 + m),
        };
        var ratio = (e / E(Input)).Simplify();
        var k = K;
        var critical = CriticalK(duty);
        if (k >= critical)
        {
            var continuous = exact ? E(duty) : (Topology switch
            {
                ConverterTopology.Buck => ratio,
                ConverterTopology.Boost => E(1) - E(1) / ratio,
                _ => ratio / (E(1) + ratio),
            }).Simplify();
            return new(continuous, k == critical ? ConductionMode.Boundary : ConductionMode.Continuous);
        }

        Expression discontinuous;
        if (exact)
        {
            discontinuous = Topology switch
            {
                ConverterTopology.Buck => PowerNumbers.Sqrt(k * m * m / (1 - m)),
                ConverterTopology.Boost => PowerNumbers.Sqrt(k * m * (m - 1)),
                _ => (E(m) * PowerNumbers.Sqrt(k)).Simplify(),
            };
        }
        else
        {
            discontinuous = (Topology switch
            {
                ConverterTopology.Buck => ratio * Expression.Sqrt(E(k) / (E(1) - ratio)),
                ConverterTopology.Boost => Expression.Sqrt(E(k) * ratio * (ratio - E(1))),
                _ => ratio * PowerNumbers.Sqrt(k),
            }).Simplify();
        }

        return new(discontinuous, ConductionMode.Discontinuous);
    }

    /// <summary>The inductance for a wanted peak-to-peak current ripple in continuous conduction.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The ripple is so large that the converter would leave continuous conduction.</exception>
    public SiResult<Inductance> InductanceFor(Si<ElectricCurrent> ripple)
    {
        var wanted = PowerNumbers.Positive(ripple, "current ripple");
        var onVoltage = Topology == ConverterTopology.Buck ? Input - Input * Duty : Input;
        var l = onVoltage * Duty / (wanted * Rate);
        var k = 2 * l * Rate / R;
        return k >= CriticalK(Duty)
            ? new(E(l))
            : throw new ArgumentOutOfRangeException(nameof(ripple),
                $"A ripple of {wanted} A is more than twice the mean inductor current: conduction would be discontinuous.");
    }

    /// <summary>The capacitance for a wanted peak-to-peak voltage ripple (constant-voltage analysis).</summary>
    public SiResult<Capacitance> CapacitanceFor(Si<ElectricPotential> ripple)
    {
        var wanted = PowerNumbers.Positive(ripple, "voltage ripple");
        var charge = Analyze().VoltageRipple.Value * E(C);
        return new((charge / E(wanted)).Simplify());
    }
}

/// <summary>
/// A pulse width modulated voltage: <c>High</c> for the share <c>Duty</c> of each period, starting at $t = 0$, then <c>Low</c>;
/// ideal edges. Its Fourier coefficients $u(t) = \sum_n c_n e^{2\pi i n f t}$ are exact.
/// </summary>
public sealed class PulseWidthModulation
{
    private readonly Rational _high, _low, _duty, _frequency;

    /// <summary>A switched voltage; plain numbers are volts and hertz.</summary>
    public PulseWidthModulation(Si<ElectricPotential> high, Rational duty, Si<Frequency> frequency, Si<ElectricPotential> low = default)
    {
        _high = PowerNumbers.Number(high, "high level");
        _low = low.ValueOrNull is null ? Rational.Zero : PowerNumbers.Number(low, "low level");
        _frequency = PowerNumbers.Positive(frequency, "frequency");
        _duty = !duty.IsNegative && duty <= Rational.One
            ? duty
            : throw new ArgumentOutOfRangeException(nameof(duty), $"The duty cycle lies between 0 and 1, not {duty}.");
    }

    /// <summary>The mean value $c_0$.</summary>
    public SiResult<ElectricPotential> Mean => new(PowerNumbers.E(_low + (_high - _low) * _duty));

    /// <summary>The root of the mean square.</summary>
    public SiResult<ElectricPotential> RootMeanSquare => new(PowerNumbers.Sqrt(_low * _low + (_high * _high - _low * _low) * _duty));

    /// <summary>The frequency $n f$ of harmonic <paramref name="harmonic"/> in hertz.</summary>
    public SiResult<Frequency> FrequencyOf(int harmonic) => new(PowerNumbers.E(_frequency * harmonic));

    /// <summary>The Fourier coefficient $c_n$ in volts.</summary>
    public ComplexExpression Coefficient(int harmonic)
    {
        if (harmonic == 0)
        {
            return ComplexExpression.FromReal(Mean.Value);
        }

        var angle = PowerNumbers.E(2 * harmonic * _duty) * Expression.Pi;
        var scale = PowerNumbers.E((_high - _low) / (2 * harmonic)) / Expression.Pi;
        return new((scale * Expression.Sin(angle)).Simplify(),
            (scale * (Expression.Cos(angle) - PowerNumbers.E(1))).Simplify());
    }

    /// <summary>The amplitude $2|c_n| = \frac{2 (U_h - U_l)}{\pi n} |\sin(\pi n D)|$ of harmonic $n \ge 1$.</summary>
    public SiResult<ElectricPotential> Amplitude(int harmonic)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(harmonic);
        var sine = Expression.Sin(PowerNumbers.E(harmonic * _duty) * Expression.Pi);
        return new((PowerNumbers.E(2 * Rational.Abs(_high - _low) / harmonic) * Expression.Abs(sine) / Expression.Pi).Simplify());
    }
}
