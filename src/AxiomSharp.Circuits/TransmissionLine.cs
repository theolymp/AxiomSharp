using System.Text;
using AxiomSharp.Calculus;
using AxiomSharp.Units.Core;
using AxiomSharp.Units.Quantities;

namespace AxiomSharp.Circuits;

/// <summary>What is connected at the far end of a line: <see cref="Open"/>, <see cref="Shorted"/>, <see cref="Matched"/> or a resistance.</summary>
public sealed record LineEnd
{
    private readonly int _kind;    // 0 resistor, 1 open, 2 short, 3 matched

    private LineEnd(int kind, Expression? resistance) => (_kind, Resistance) = (kind, resistance);

    /// <summary>Nothing connected: the wave comes back unchanged.</summary>
    public static LineEnd Open { get; } = new(1, null);

    /// <summary>A short circuit: the wave comes back inverted.</summary>
    public static LineEnd Shorted { get; } = new(2, null);

    /// <summary>A resistance equal to the impedance of the line: nothing comes back.</summary>
    public static LineEnd Matched { get; } = new(3, null);

    /// <summary>The resistance, when a resistor is connected.</summary>
    public Expression? Resistance { get; }

    /// <summary>A resistor.</summary>
    public static LineEnd Resistor(Si<ElectricResistance> resistance) => Ohms(resistance.Value);

    private static LineEnd Ohms(Expression resistance)
    {
        return resistance is ConstantExpression { Value.IsNegative: true }
            ? throw new ArgumentException("A resistance is not negative.", nameof(resistance))
            : new(0, resistance);
    }

    internal bool IsOpen => _kind == 1;

    internal Expression? Value(Expression impedance) => _kind switch
    {
        1 => null,
        2 => Expression.Constant(Rational.Zero),
        3 => impedance,
        _ => Resistance,
    };

    /// <summary>A resistor.</summary>
    public static implicit operator LineEnd(Expression resistance) => Resistor(resistance);

    /// <summary>A resistor at the end of the line.</summary>
    public static implicit operator LineEnd(Quantity resistance) => Resistor(resistance);

    /// <summary>A resistor at the end of the line.</summary>
    public static implicit operator LineEnd(ElectricResistance<double> resistance) => Resistor(resistance);

    /// <summary>A resistor at the end of the line.</summary>
    public static implicit operator LineEnd(ElectricResistance<decimal> resistance) => Resistor(resistance);

    /// <summary>A resistor at the end of the line.</summary>
    public static implicit operator LineEnd(ElectricResistance<Rational> resistance) => Resistor(resistance);

    /// <summary>A resistor.</summary>
    public static implicit operator LineEnd(int resistance) => Resistor(Expression.Constant(new Rational(resistance)));

    /// <inheritdoc/>
    public override string ToString() => _kind switch { 1 => "open", 2 => "short", 3 => "matched", _ => $"{Resistance}" };
}

/// <summary>An ideal lossless line with the impedance $Z_0$ and the delay $t_d$ of one pass.</summary>
public sealed record TransmissionLine
{
    /// <summary>The line with the given impedance and delay.</summary>
    public TransmissionLine(Si<ElectricResistance> impedance, TimeValue delay)
    {
        (Impedance, Delay) = (Positive(impedance.Value, nameof(impedance)), Positive(delay.Seconds, nameof(delay)));
        LinearTime.Parse(Delay, "The delay of a line");
    }

    /// <summary>$Z_0 = \sqrt{L'/C'}$ and $t_d = l \sqrt{L' C'}$ from inductance and capacitance per length.</summary>
    public static TransmissionLine FromPerLength(Si<InductancePerLength> inductance, Si<CapacitancePerLength> capacitance, Si<Length> length)
    {
        var (l, c) = (Positive(inductance.Value, nameof(inductance)), Positive(capacitance.Value, nameof(capacitance)));
        return new(Expression.Sqrt(l / c).Tidy(), (length.Value * Expression.Sqrt(l * c)).Tidy());
    }

    private static Expression Positive(Expression value, string name)
    {
        ArgumentNullException.ThrowIfNull(value, name);
        return value is ConstantExpression { Value: var v } && v <= Rational.Zero
            ? throw new ArgumentException($"A positive value is needed, not {value}.", name)
            : value;
    }

    /// <summary>The characteristic impedance.</summary>
    public Expression Impedance { get; }

    /// <summary>The time of one pass.</summary>
    public Expression Delay { get; }

    /// <summary>$\Gamma = (R - Z_0)/(R + Z_0)$: 1 for an open end, −1 for a short, 0 when matched.</summary>
    public Expression Reflection(LineEnd end)
    {
        ArgumentNullException.ThrowIfNull(end);
        var r = end.Value(Impedance);
        return r is null ? Expression.Constant(Rational.One) : ((r - Impedance) / (r + Impedance)).Tidy();
    }

    /// <summary>
    /// Sinusoidal steady state: $\Gamma = (Z - Z_0)/(Z + Z_0)$ for the complex load $Z = R + jX$, $R \ge 0$.
    /// </summary>
    public ComplexExpression Reflection(ComplexExpression load)
    {
        var (r, x) = Passive(load);
        var z = Impedance;
        var denominator = (((r + z) * (r + z)) + (x * x)).Tidy();
        return new(((((r - z) * (r + z)) + (x * x)) / denominator).Tidy(), (2 * x * z / denominator).Tidy());
    }

    /// <summary>The fraction $1 - |\Gamma|^2 = 4 R Z_0/((R+Z_0)^2 + X^2)$ of the incident power which the load accepts.</summary>
    public Expression AcceptedPowerFraction(ComplexExpression load)
    {
        var (r, x) = Passive(load);
        var z = Impedance;
        return (4 * r * z / (((r + z) * (r + z)) + (x * x))).Tidy();
    }

    /// <summary>The standing wave ratio $(1+|\Gamma|)/(1-|\Gamma|)$.</summary>
    /// <exception cref="InvalidOperationException">The load takes no power ($R = 0$): the ratio is infinite.</exception>
    public Expression StandingWaveRatio(ComplexExpression load)
    {
        if (Passive(load).Resistance.Tidy() is ConstantExpression { Value.IsZero: true })
        {
            throw new InvalidOperationException("A load without resistance reflects everything: the ratio is infinite.");
        }

        var g = Reflection(load);
        var magnitude = Expression.Sqrt(((g.Real * g.Real) + (g.Imaginary * g.Imaginary)).Tidy()).Tidy();
        return ((1 + magnitude) / (1 - magnitude)).Tidy();
    }

    /// <summary>
    /// The impedance seen at the input of the lossless line of the electrical length $\ell$ (in wavelengths):
    /// $Z_{in} = Z_0 (Z c + j Z_0 s)/(Z_0 c + j Z s)$ with $c = \cos 2\pi\ell$, $s = \sin 2\pi\ell$.
    /// </summary>
    /// <exception cref="InvalidOperationException">The input is an open circuit.</exception>
    public ComplexExpression InputImpedance(ComplexExpression load, Expression wavelengths)
    {
        ArgumentNullException.ThrowIfNull(wavelengths);
        var (r, x) = Passive(load);
        var z = Impedance;
        var (c, s) = CosSin(wavelengths);

        // numerator a + jb, denominator d + je
        var a = (r * c).Tidy();
        var b = ((x * c) + (z * s)).Tidy();
        var d = ((z * c) - (x * s)).Tidy();
        var e = (r * s).Tidy();
        var norm = ((d * d) + (e * e)).Tidy();
        if (norm is ConstantExpression { Value.IsZero: true })
        {
            throw new InvalidOperationException("The input of the line is an open circuit.");
        }

        return new((z * ((a * d) + (b * e)) / norm).Tidy(), (z * ((b * d) - (a * e)) / norm).Tidy());
    }

    // exact at multiples of a quarter wave, so that the poles are recognised
    private static (Expression Cos, Expression Sin) CosSin(Expression wavelengths)
    {
        if (wavelengths.Tidy() is ConstantExpression { Value: var l } && (4 * l).Denominator.IsOne)
        {
            var quarter = (int)((((4 * l).Numerator % 4) + 4) % 4);
            int c = quarter == 0 ? 1 : quarter == 2 ? -1 : 0;
            int s = quarter == 1 ? 1 : quarter == 3 ? -1 : 0;
            return (Expression.Constant(new Rational(c)), Expression.Constant(new Rational(s)));
        }

        var angle = (2 * Fn.Pi * wavelengths).Tidy();
        return (Fn.Cos(angle).Tidy(), Fn.Sin(angle).Tidy());
    }

    private static (Expression Resistance, Expression Reactance) Passive(ComplexExpression load)
    {
        ArgumentNullException.ThrowIfNull(load);
        var r = load.Real.Tidy();
        if (r is ConstantExpression { Value.IsNegative: true })
        {
            throw new ArgumentOutOfRangeException(nameof(load), "A passive load has a resistance >= 0.");
        }

        return (r, load.Imaginary.Tidy());
    }

    /// <summary>The series resistor $Z_0 - R_{out}$ that matches a source with the output resistance $R_{out}$.</summary>
    public Expression SeriesTermination(Si<ElectricResistance> outputResistance)
    {
        var value = (Impedance - outputResistance.Value).Tidy();
        return value is ConstantExpression { Value.IsNegative: true }
            ? throw new InvalidOperationException($"The output resistance {outputResistance.Value} already exceeds the impedance {Impedance}.")
            : value;
    }

    /// <summary>The resistor in parallel with a receiver of resistance $R$ that matches the end: $Z_0 R/(R - Z_0)$.</summary>
    public Expression ParallelTermination(Si<ElectricResistance> receiver)
    {
        var excess = (receiver.Value - Impedance).Tidy();
        return excess is ConstantExpression { Value: var e } && e <= Rational.Zero
            ? throw new InvalidOperationException($"A parallel resistor cannot raise {receiver.Value} to the impedance {Impedance}.")
            : (Impedance * receiver.Value / excess).Tidy();
    }

    /// <summary>
    /// The response to a voltage step at time 0: a source with its resistance (output plus series termination) at the near end,
    /// <paramref name="load"/> at the far end.
    /// </summary>
    public LineResponse Drive(Si<ElectricPotential> voltage, Si<ElectricResistance> sourceResistance, LineEnd load)
    {
        var volts = voltage.Value;
        ArgumentNullException.ThrowIfNull(load);
        var source = LineEnd.Resistor(sourceResistance);
        return new(this, volts, source, load);
    }

    /// <inheritdoc/>
    public override string ToString() => $"Z0 = {Impedance}, td = {Delay}";
}

/// <summary>One arrival of a wave at an end of the line.</summary>
/// <param name="Bounce">1 for the first arrival at the load, 2 for the first return to the source, ...</param>
/// <param name="Time">When it arrives.</param>
/// <param name="AtLoad">At the far end or back at the source.</param>
/// <param name="Wave">The arriving voltage wave.</param>
/// <param name="Reflected">The wave sent back.</param>
/// <param name="SourceVoltage">The voltage at the near end from this time on.</param>
/// <param name="LoadVoltage">The voltage at the far end from this time on.</param>
public sealed record LineStep(int Bounce, Expression Time, bool AtLoad, Expression Wave, Expression Reflected,
    Expression SourceVoltage, Expression LoadVoltage);

/// <summary>The bounce (lattice) diagram of a line after a voltage step: exact staircases at both ends.</summary>
public sealed class LineResponse
{
    private const int MaxBounces = 10_000;

    private readonly LineEnd _source, _load;

    internal LineResponse(TransmissionLine line, Expression voltage, LineEnd source, LineEnd load)
    {
        (Line, _source, _load) = (line, source, load);
        SourceReflection = line.Reflection(source);
        LoadReflection = line.Reflection(load);
        FirstWave = (voltage * line.Impedance / (source.Resistance! + line.Impedance)).Tidy();

        var rs = source.Resistance!;
        var rl = load.Value(line.Impedance);
        bool rings = SourceReflection is ConstantExpression { Value: var a } && LoadReflection is ConstantExpression { Value: var b }
            && (a * b == Rational.One || a * b == -Rational.One);
        FinalVoltage = rings ? null
            : load.IsOpen ? voltage
            : (voltage * rl! / (rs + rl!)).Tidy();
    }

    /// <summary>The line.</summary>
    public TransmissionLine Line { get; }

    /// <summary>The reflection factor at the source.</summary>
    public Expression SourceReflection { get; }

    /// <summary>The reflection factor at the load.</summary>
    public Expression LoadReflection { get; }

    /// <summary>The wave that starts at time 0, $U Z_0 / (R_s + Z_0)$: the voltage divider of source and line.</summary>
    public Expression FirstWave { get; }

    /// <summary>
    /// The limit at both ends, the DC voltage divider $U R_L/(R_s + R_L)$; <see langword="null"/> when nothing damps the waves
    /// ($\lvert\Gamma_s \Gamma_L\rvert = 1$).
    /// </summary>
    public Expression? FinalVoltage { get; }

    /// <summary>The first <paramref name="bounces"/> arrivals.</summary>
    public ImmutableArray<LineStep> Table(int bounces)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(bounces);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(bounces, MaxBounces);
        var steps = ImmutableArray.CreateBuilder<LineStep>(bounces);
        var wave = FirstWave;
        Expression source = FirstWave, load = Expression.Constant(Rational.Zero);
        for (int k = 1; k <= bounces; k++)
        {
            bool atLoad = k % 2 == 1;
            var reflected = (wave * (atLoad ? LoadReflection : SourceReflection)).Tidy();
            if (atLoad)
            {
                load = (load + wave + reflected).Tidy();
            }
            else
            {
                source = (source + wave + reflected).Tidy();
            }

            steps.Add(new(k, (Expression.Constant(new Rational(k)) * Line.Delay).Tidy(), atLoad, wave, reflected, source, load));
            wave = reflected;
        }

        var table = steps.ToImmutable();
        if (Steps.IsRecording)
        {
            Steps.AddFormula("Reflection factors", $"\\Gamma_s = {SourceReflection.ToLatex()},\\ \\Gamma_L = {LoadReflection.ToLatex()}");
            Steps.AddFormula("First wave", $"v_1 = {FirstWave.ToLatex()}");
            foreach (var s in table)
            {
                Steps.AddFormula($"Arrival {s.Bounce} at the {(s.AtLoad ? "load" : "source")}",
                    $"t = {s.Time.ToLatex()}:\\ v = {(s.AtLoad ? s.LoadVoltage : s.SourceVoltage).ToLatex()}");
            }
        }

        return table;
    }

    // the number of arrivals up to and including t
    private int Arrivals(Expression t)
    {
        var at = LinearTime.Parse(t, "A time");
        var delay = LinearTime.Parse(Line.Delay, "The delay of a line");
        var next = delay;
        int k = 0;
        while (LinearTime.Compare(next, at) <= 0)
        {
            next += delay;
            if (++k > MaxBounces)
            {
                throw new NotSupportedException($"More than {MaxBounces} passes before {t}.");
            }
        }

        return k;
    }

    /// <summary>The voltage at the near end at a time (0 before time 0, at a step the new value).</summary>
    public Expression SourceVoltage(TimeValue time) => At(time.Seconds, atLoad: false);

    /// <summary>The voltage at the far end at a time.</summary>
    public Expression LoadVoltage(TimeValue time) => At(time.Seconds, atLoad: true);

    private Expression At(Expression time, bool atLoad)
    {
        if (LinearTime.Parse(time, "A time") is var at && !at.IsZero && LinearTime.AtMost(at, LinearTime.Zero))
        {
            return Expression.Constant(Rational.Zero);
        }

        int k = Arrivals(time);
        return k == 0 ? atLoad ? Expression.Constant(Rational.Zero) : FirstWave
            : atLoad ? Table(k)[^1].LoadVoltage : Table(k)[^1].SourceVoltage;
    }

    /// <summary>Both staircases as a timing diagram in SVG, one voltage lane per end; only for numbers.</summary>
    /// <param name="bounces">The number of arrivals drawn.</param>
    public string ToSvg(int bounces = 8)
    {
        static Rational Number(Expression e) => e is ConstantExpression { Value: var v } ? v
            : throw new InvalidOperationException($"A diagram needs numbers, not {e}.");

        var table = Table(bounces);
        var first = Number(FirstWave);
        var source = table.Where(s => !s.AtLoad).Select(s => (Number(s.Time), Number(s.SourceVoltage))).ToList();
        var load = table.Where(s => s.AtLoad).Select(s => (Number(s.Time), Number(s.LoadVoltage))).ToList();
        return TimingDiagram.Svg([("source", first, source), ("load", Rational.Zero, load)],
            Number(Line.Delay) * new Rational(bounces + 1), digital: false);
    }

    /// <summary>The table with 8 arrivals.</summary>
    public override string ToString()
    {
        var text = new StringBuilder($"{Line}; source {_source}, load {_load}; t = 0: source {FirstWave}, load 0");
        foreach (var s in Table(8))
        {
            text.AppendLine().Append($"t = {s.Time}: source {s.SourceVoltage}, load {s.LoadVoltage}");
        }

        return text.ToString();
    }

    /// <summary>The bounce table in LaTeX.</summary>
    public string ToLatex(int bounces = 8)
    {
        var text = new StringBuilder("\\begin{array}{r|c|c} t & v_{\\text{source}} & v_{\\text{load}} \\\\ \\hline 0 & ");
        text.Append(FirstWave.ToLatex()).Append(" & 0");
        foreach (var s in Table(bounces))
        {
            text.Append(" \\\\ ").Append(s.Time.ToLatex()).Append(" & ").Append(s.SourceVoltage.ToLatex())
                .Append(" & ").Append(s.LoadVoltage.ToLatex());
        }

        return text.Append(" \\end{array}").ToString();
    }
}
