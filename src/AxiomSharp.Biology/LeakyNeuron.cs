using AxiomSharp.Units.Quantities;

namespace AxiomSharp.Biology;

/// <summary>Whether a neuron fires under a constant current.</summary>
public enum FiringStatus
{
    /// <summary>The current is not above the rheobase: the threshold is never reached.</summary>
    Silent,

    /// <summary>The neuron fires periodically.</summary>
    Fires,
}

/// <summary>What a leaky integrate-and-fire neuron does under a constant current.</summary>
/// <param name="Status">Whether it fires.</param>
/// <param name="SteadyVoltage">The voltage $E + RI$ that would be approached without a threshold.</param>
/// <param name="FirstSpike">The time of the first spike; null if silent.</param>
/// <param name="Interval">The time from spike to spike; null if silent.</param>
/// <param name="Rate">The firing rate $1/\text{interval}$, 0 if silent.</param>
/// <param name="Conditions">What the letters must satisfy.</param>
public sealed record FiringResult(FiringStatus Status, SiResult<ElectricPotential> SteadyVoltage, SiResult<Duration>? FirstSpike,
    SiResult<Duration>? Interval, SiResult<Frequency> Rate, ImmutableArray<Condition> Conditions)
{
    /// <summary>A short text of the result.</summary>
    public override string ToString() => $"{Status}, rate {Rate.Value}";
}

/// <summary>The spikes under a piecewise constant current.</summary>
/// <param name="Times">The times of the spikes, counted from the start.</param>
/// <param name="FinalVoltage">The voltage at the end of the last step.</param>
public sealed record SpikeTrain(ImmutableArray<SiResult<Duration>> Times, SiResult<ElectricPotential> FinalVoltage)
{
    /// <summary>A short text of the result.</summary>
    public override string ToString() => $"{Count} spikes";

    /// <summary>The number of spikes.</summary>
    public int Count => Times.Length;
}

/// <summary>
/// A leaky integrate-and-fire neuron: $\tau V' = -(V - E) + R I$ with $\tau = RC$. Reaching the threshold is a spike; the
/// voltage jumps to the reset value and stays there for the refractory time.
/// </summary>
public sealed class LeakyNeuron
{
    private const int CompareDigits = 40;
    private const int MostSpikes = 100_000;

    /// <summary>The neuron.</summary>
    /// <param name="resistance">The membrane resistance $R$ (Ω).</param>
    /// <param name="capacitance">The membrane capacitance $C$ (F).</param>
    /// <param name="threshold">The voltage of a spike (V).</param>
    /// <param name="reset">The voltage after a spike (V), below the threshold.</param>
    /// <param name="refractory">The time after a spike without integration (s); none if not given.</param>
    /// <param name="rest">The resting voltage $E$ (V); 0 if not given.</param>
    public LeakyNeuron(Si<ElectricResistance> resistance, Si<Capacitance> capacitance, Si<ElectricPotential> threshold,
        Si<ElectricPotential> reset, Si<Duration> refractory = default, Si<ElectricPotential> rest = default)
    {
        Resistance = BiologyMath.Positive(resistance.Value, nameof(resistance), "The resistance");
        Capacitance = BiologyMath.Positive(capacitance.Value, nameof(capacitance), "The capacitance");
        Threshold = threshold.Value.Simplify();
        Reset = reset.Value.Simplify();
        Refractory = BiologyMath.NotNegative(refractory.ValueOrNull ?? BiologyMath.N(Rational.Zero), nameof(refractory), "The refractory time");
        Rest = (rest.ValueOrNull ?? BiologyMath.N(Rational.Zero)).Simplify();
        BelowThreshold(Reset, nameof(reset), "reset voltage");
    }

    /// <summary>$R$ in Ω.</summary>
    public Expression Resistance { get; }

    /// <summary>$C$ in F.</summary>
    public Expression Capacitance { get; }

    /// <summary>The threshold in V.</summary>
    public Expression Threshold { get; }

    /// <summary>The reset voltage in V.</summary>
    public Expression Reset { get; }

    /// <summary>The refractory time in s.</summary>
    public Expression Refractory { get; }

    /// <summary>The resting voltage $E$ in V.</summary>
    public Expression Rest { get; }

    /// <summary>$\tau = RC$.</summary>
    public SiResult<Duration> TimeConstant => new((Resistance * Capacitance).Simplify());

    /// <summary>The largest current without a spike, $(\theta - E)/R$.</summary>
    public SiResult<ElectricCurrent> Rheobase => new(((Threshold - Rest) / Resistance).Simplify());

    private void BelowThreshold(Expression voltage, string name, string what)
    {
        var gap = (Threshold - voltage).Simplify();
        if (gap.GetVariables().Count == 0 && BiologyMath.Sign(gap) is not 1)
        {
            throw new ArgumentOutOfRangeException(name, $"The {what} {voltage} V must lie below the threshold {Threshold} V.");
        }
    }

    private Expression Steady(Expression current) => (Rest + Resistance * current).Simplify();

    // tau ln((V_inf - from)/(V_inf - threshold))
    private Expression Rise(Expression steady, Expression from) =>
        (TimeConstant.Value * Fn.Ln(((steady - from) / (steady - Threshold)).Simplify())).Simplify();

    /// <summary>
    /// The answer for a constant current in closed form:
    /// first spike $\tau\ln\frac{V_\infty - V_0}{V_\infty - \theta}$, interval
    /// $t_\text{ref} + \tau\ln\frac{V_\infty - V_\text{reset}}{V_\infty - \theta}$. With letters the neuron is taken to fire,
    /// under the condition $V_\infty > \theta$.
    /// </summary>
    /// <param name="current">The current (A).</param>
    /// <param name="initial">The voltage at time 0 (V), below the threshold; the resting voltage if not given.</param>
    public FiringResult Drive(Si<ElectricCurrent> current, Si<ElectricPotential> initial = default)
    {
        var start = (initial.ValueOrNull ?? Rest).Simplify();
        BelowThreshold(start, nameof(initial), "initial voltage");
        var steady = Steady(current.Value);
        var excess = (steady - Threshold).Simplify();
        var sign = BiologyMath.Sign(excess);
        if (sign is -1 or 0)
        {
            return new(FiringStatus.Silent, new(steady), null, null, new(BiologyMath.N(Rational.Zero)), []);
        }

        if (sign is null && excess.GetVariables().Count == 0)
        {
            throw new InvalidOperationException($"It cannot be decided whether {steady} V lies above the threshold {Threshold} V.");
        }

        ImmutableArray<Condition> conditions = sign is null
            ? [new Condition.Relation(excess, RelationKind.Greater, BiologyMath.N(Rational.Zero))]
            : [];
        var first = Rise(steady, start);
        var interval = (Refractory + Rise(steady, Reset)).Simplify();
        Steps.Add("solve V(t) = V_inf + (V0 - V_inf) e^(-t/tau) = threshold", first, "integrate and fire");
        return new(FiringStatus.Fires, new(steady), new(first), new(interval), new((1 / interval).Simplify()), conditions);
    }

    /// <summary>The current that makes the neuron fire at a rate: the inverse of <see cref="Drive"/>.</summary>
    /// <param name="rate">The firing rate (Hz), below $1/t_\text{ref}$.</param>
    public SiResult<ElectricCurrent> CurrentFor(Si<Frequency> rate)
    {
        var f = BiologyMath.Positive(rate.Value, nameof(rate), "The firing rate");
        var rise = (1 / f - Refractory).Simplify();
        if (rise.GetVariables().Count == 0 && BiologyMath.Sign(rise) is not 1)
        {
            throw new ArgumentOutOfRangeException(nameof(rate), $"A rate of {f} Hz is not below 1/{Refractory} s, the limit of the refractory time.");
        }

        var q = Expression.Exp(rise / TimeConstant.Value).Simplify();
        var steady = (q * Threshold - Reset) / (q - 1);
        return new(((steady - Rest) / Resistance).Simplify());
    }

    /// <summary>
    /// The spikes under a current that is constant in steps:
    /// <c>neuron.Spikes((2.Nanoamperes(), 50.Milliseconds()), (0, 20.Milliseconds()))</c>. The voltage starts at rest. A spike
    /// within $10^{-30}$ s of the end of a step counts for that step. All values must be numbers.
    /// </summary>
    /// <exception cref="InvalidOperationException">More than 100000 spikes.</exception>
    public SpikeTrain Spikes(params ReadOnlySpan<(Si<ElectricCurrent> Current, Si<Duration> Duration)> steps)
    {
        BelowThreshold(Rest, nameof(steps), "resting voltage at the start");
        var tau = TimeConstant.Value;
        var times = ImmutableArray.CreateBuilder<SiResult<Duration>>();
        Expression clock = BiologyMath.N(Rational.Zero);
        var voltage = Rest;
        Expression blocked = BiologyMath.N(Rational.Zero);
        foreach (var (current, duration) in steps)
        {
            var length = BiologyMath.NotNegative(duration.Value, nameof(steps), "The duration of a step");
            var steady = Steady(current.Value);
            var from = blocked;
            if (Number(blocked - length) >= 0)
            {
                blocked = (blocked - length).Simplify();
                clock = (clock + length).Simplify();
                continue;
            }

            blocked = BiologyMath.N(Rational.Zero);
            Expression? last = null;
            if (Number(steady - Threshold) > 0)
            {
                var first = (from + Rise(steady, voltage)).Simplify();
                if (Number(first - length) <= 0)
                {
                    var interval = (Refractory + Rise(steady, Reset)).Simplify();
                    var count = (Number(length - first) + Threshold0) / Number(interval);
                    if (count >= MostSpikes - times.Count)
                    {
                        throw new InvalidOperationException($"More than {MostSpikes} spikes.");
                    }

                    int more = (int)(count.Numerator / count.Denominator);
                    for (int k = 0; k <= more; k++)
                    {
                        last = (first + k * interval).Simplify();
                        times.Add(new((clock + last).Simplify()));
                    }
                }
            }

            if (last is null)
            {
                voltage = Relax(steady, voltage, (length - from).Simplify(), tau);
            }
            else if (Number(last + Refractory - length) >= 0)
            {
                blocked = (last + Refractory - length).Simplify();
                voltage = Reset;
            }
            else
            {
                voltage = Relax(steady, Reset, (length - last - Refractory).Simplify(), tau);
            }

            clock = (clock + length).Simplify();
        }

        return new(times.ToImmutable(), new(voltage));
    }

    private static Rational Threshold0 { get; } = new(BigInteger.One, BigInteger.Pow(10, CompareDigits - 10));

    // a value for comparisons; differences below 10^-30 count as zero
    private static Rational Number(Expression value)
    {
        var number = BiologyMath.Approximate(value.Simplify(), CompareDigits);
        return Rational.Abs(number) < Threshold0 ? Rational.Zero : number;
    }

    private static Expression Relax(Expression steady, Expression from, Expression time, Expression tau) =>
        (steady + (from - steady) * Expression.Exp(-time / tau)).Simplify();
}
