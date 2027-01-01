using AxiomSharp.Calculus;
using AxiomSharp.Units.Quantities;

namespace AxiomSharp.Biology;

/// <summary>The form of a voltage-dependent rate.</summary>
public enum GateRateForm
{
    /// <summary>$r\,e^{x}$.</summary>
    Exponential = 1,

    /// <summary>$r/(1 + e^{-x})$.</summary>
    Sigmoid = 2,

    /// <summary>$r\,x/(1 - e^{-x})$, with the value $r$ at $x = 0$.</summary>
    LinearOverExponential = 3,
}

/// <summary>A rate of a gate as a function of the voltage, with $x = (V - V_0)/k$.</summary>
public sealed record GateRate
{
    // below this the quotient x/(1 - e^-x) is taken from its series, which avoids cancellation
    private const double Series = 1e-4;

    private GateRate(GateRateForm form, Si<Frequency> rate, Si<ElectricPotential> midpoint, Si<ElectricPotential> slope)
    {
        Form = form;
        Rate = BiologyMath.Positive(rate.Value, nameof(rate), "The rate");
        Midpoint = midpoint.Value.Simplify();
        Slope = slope.Value.Simplify();
        if (Slope.GetVariables().Count == 0 && BiologyMath.Sign(Slope) is not (1 or -1))
        {
            throw new ArgumentOutOfRangeException(nameof(slope), "The slope must not be zero.");
        }
    }

    /// <summary>The form.</summary>
    public GateRateForm Form { get; }

    /// <summary>$r$ in 1/s.</summary>
    public Expression Rate { get; }

    /// <summary>$V_0$ in V.</summary>
    public Expression Midpoint { get; }

    /// <summary>$k$ in V; negative for a rate that falls with the voltage.</summary>
    public Expression Slope { get; }

    /// <summary>$r\,e^{(V - V_0)/k}$.</summary>
    public static GateRate Exponential(Si<Frequency> rate, Si<ElectricPotential> midpoint, Si<ElectricPotential> slope) =>
        new(GateRateForm.Exponential, rate, midpoint, slope);

    /// <summary>$r/(1 + e^{-(V - V_0)/k})$.</summary>
    public static GateRate Sigmoid(Si<Frequency> rate, Si<ElectricPotential> midpoint, Si<ElectricPotential> slope) =>
        new(GateRateForm.Sigmoid, rate, midpoint, slope);

    /// <summary>$r\,x/(1 - e^{-x})$: the quotient with the removable singularity at the midpoint.</summary>
    public static GateRate LinearOverExponential(Si<Frequency> rate, Si<ElectricPotential> midpoint, Si<ElectricPotential> slope) =>
        new(GateRateForm.LinearOverExponential, rate, midpoint, slope);

    /// <summary>The rate at a voltage, in 1/s. At the midpoint the singular form has its limit $r$.</summary>
    public SiResult<Frequency> At(Si<ElectricPotential> voltage)
    {
        var x = BiologyMath.Normal((voltage.Value - Midpoint) / Slope);
        Expression value = Form switch
        {
            GateRateForm.Exponential => Rate * Expression.Exp(x),
            GateRateForm.Sigmoid => Rate / (1 + Expression.Exp(-x)),
            _ => BiologyMath.IsZero(x) ? Rate : Rate * x / (1 - Expression.Exp(-x)),
        };
        return new(value.Simplify());
    }

    internal Func<T, T> Compile<T>()
        where T : struct, IFloatingPointIeee754<T>
    {
        var r = Numbers.Of<T>(Rate);
        var v0 = Numbers.Of<T>(Midpoint);
        var k = Numbers.Of<T>(Slope);
        var series = T.CreateChecked(Series);
        var (half, twelfth) = (T.One / T.CreateChecked(2), T.One / T.CreateChecked(12));
        return Form switch
        {
            GateRateForm.Exponential => v => r * T.Exp((v - v0) / k),
            GateRateForm.Sigmoid => v => r / (T.One + T.Exp((v0 - v) / k)),
            _ => v =>
            {
                var x = (v - v0) / k;
                return T.Abs(x) < series ? r * (T.One + x * (half + x * twelfth)) : r * x / (T.One - T.Exp(-x));
            }
            ,
        };
    }
}

// the number of an exact parameter in a floating-point type
internal static class Numbers
{
    public static T Of<T>(Expression value)
        where T : struct, IFloatingPointIeee754<T>
    {
        var number = BiologyMath.Approximate(value, 40);
        return T.CreateChecked(number.ToDouble());
    }
}

/// <summary>A gate $y' = \alpha(V)(1 - y) - \beta(V)\,y$ with the share $y$ of open gates.</summary>
public sealed record IonGate
{
    /// <summary>The gate with its opening rate $\alpha$ and closing rate $\beta$.</summary>
    public IonGate(GateRate opening, GateRate closing)
    {
        ArgumentNullException.ThrowIfNull(opening);
        ArgumentNullException.ThrowIfNull(closing);
        (Opening, Closing) = (opening, closing);
    }

    /// <summary>$\alpha$.</summary>
    public GateRate Opening { get; }

    /// <summary>$\beta$.</summary>
    public GateRate Closing { get; }

    /// <summary>The share of open gates that stays at a voltage, $\alpha/(\alpha + \beta)$.</summary>
    public Expression SteadyState(Si<ElectricPotential> voltage)
    {
        var alpha = Opening.At(voltage).Value;
        return (alpha / (alpha + Closing.At(voltage).Value)).Simplify();
    }

    /// <summary>The time constant $1/(\alpha + \beta)$.</summary>
    public SiResult<Duration> TimeConstant(Si<ElectricPotential> voltage) =>
        new((1 / (Opening.At(voltage).Value + Closing.At(voltage).Value)).Simplify());
}

/// <summary>A numerical run of a <see cref="HodgkinHuxley"/> membrane; times in seconds, voltages in volts.</summary>
public sealed class HodgkinHuxleyRun<T>
    where T : struct, IFloatingPointIeee754<T>
{
    private readonly HodgkinHuxley _model;
    private readonly ImmutableArray<ImmutableArray<T>> _states;

    internal HodgkinHuxleyRun(HodgkinHuxley model, ImmutableArray<T> times, ImmutableArray<ImmutableArray<T>> states,
        ImmutableArray<T> spikes)
        => (_model, Times, _states, SpikeTimes) = (model, times, states, spikes);

    /// <summary>The times of the accepted steps.</summary>
    public ImmutableArray<T> Times { get; }

    /// <summary>The voltage at every time.</summary>
    public ImmutableArray<T> Voltage => Column(0);

    /// <summary>The times at which the voltage rose through the spike level.</summary>
    public ImmutableArray<T> SpikeTimes { get; }

    /// <summary>The number of spikes.</summary>
    public int SpikeCount => SpikeTimes.Length;

    /// <summary>The share of open gates at every time: <c>run[cell.MGate]</c>.</summary>
    /// <exception cref="KeyNotFoundException">Not a gate of the model.</exception>
    public ImmutableArray<T> this[IonGate gate] =>
        ReferenceEquals(gate, _model.MGate) ? Column(1)
        : ReferenceEquals(gate, _model.HGate) ? Column(2)
        : ReferenceEquals(gate, _model.NGate) ? Column(3)
        : throw new KeyNotFoundException("The gate does not belong to the model of this run.");

    private ImmutableArray<T> Column(int index) => [.. _states.Select(s => s[index])];
}

/// <summary>
/// The membrane of Hodgkin and Huxley: $C V' = I - g_{Na} m^3 h (V - E_{Na}) - g_K n^4 (V - E_K) - g_L (V - E_L)$ with three
/// gates. Quantities are per membrane area. The parameters are measured values, not constants of nature: every one can be
/// changed with <c>with</c>.
/// </summary>
public sealed record HodgkinHuxley
{
    /// <summary>The membrane capacitance $C$ in F/m².</summary>
    public required Si<CapacitancePerArea> Capacitance
    {
        get;
        init => field = BiologyMath.Positive(value.Value, nameof(value), "The capacitance");
    }

    /// <summary>The largest sodium conductance in S/m².</summary>
    public required Si<ConductancePerArea> SodiumConductance
    {
        get;
        init => field = BiologyMath.NotNegative(value.Value, nameof(value), "A conductance");
    }

    /// <summary>The largest potassium conductance in S/m².</summary>
    public required Si<ConductancePerArea> PotassiumConductance
    {
        get;
        init => field = BiologyMath.NotNegative(value.Value, nameof(value), "A conductance");
    }

    /// <summary>The leak conductance in S/m².</summary>
    public required Si<ConductancePerArea> LeakConductance
    {
        get;
        init => field = BiologyMath.NotNegative(value.Value, nameof(value), "A conductance");
    }

    /// <summary>The sodium reversal potential in V.</summary>
    public required Si<ElectricPotential> SodiumReversal { get; init; }

    /// <summary>The potassium reversal potential in V.</summary>
    public required Si<ElectricPotential> PotassiumReversal { get; init; }

    /// <summary>The leak reversal potential in V.</summary>
    public required Si<ElectricPotential> LeakReversal { get; init; }

    /// <summary>The voltage at the start of a run; the gates start in their steady state there.</summary>
    public required Si<ElectricPotential> StartVoltage { get; init; }

    /// <summary>The activation gate $m$ of sodium.</summary>
    public required IonGate MGate { get; init; }

    /// <summary>The inactivation gate $h$ of sodium.</summary>
    public required IonGate HGate { get; init; }

    /// <summary>The activation gate $n$ of potassium.</summary>
    public required IonGate NGate { get; init; }

    /// <summary>
    /// A sample preset, not a standard: the values that A. L. Hodgkin and A. F. Huxley fitted in 1952 to measurements on the
    /// giant axon of the squid at 6.3 °C, written for a resting voltage of $-65$ mV. Other cells and temperatures need other
    /// values.
    /// </summary>
    public static HodgkinHuxley SquidAxonSample { get; } = Squid();

    private static HodgkinHuxley Squid()
    {
        static Si<ElectricPotential> Millivolts(int tenths) => new Rational(tenths, 10_000);
        return new()
        {
            Capacitance = new Rational(1, 100),
            SodiumConductance = 1200,
            PotassiumConductance = 360,
            LeakConductance = 3,
            SodiumReversal = Millivolts(500),
            PotassiumReversal = Millivolts(-770),
            LeakReversal = new Rational(-54_387, 1_000_000),
            StartVoltage = Millivolts(-650),
            MGate = new(GateRate.LinearOverExponential(1000, Millivolts(-400), Millivolts(100)),
                GateRate.Exponential(4000, Millivolts(-650), Millivolts(-180))),
            HGate = new(GateRate.Exponential(70, Millivolts(-650), Millivolts(-200)),
                GateRate.Sigmoid(1000, Millivolts(-350), Millivolts(100))),
            NGate = new(GateRate.LinearOverExponential(100, Millivolts(-550), Millivolts(100)),
                GateRate.Exponential(125, Millivolts(-650), Millivolts(-800))),
        };
    }

    /// <summary>
    /// The compiled right-hand side under a constant current, with the state $(V, m, h, n)$. It holds no mutable state and can
    /// be given to any integrator.
    /// </summary>
    public RateFunction<T> Compile<T>(Si<CurrentDensity> current)
        where T : struct, IFloatingPointIeee754<T>
    {
        var i = Numbers.Of<T>(current.Value);
        var c = Numbers.Of<T>(Capacitance.Value);
        var (gNa, gK, gL) = (Numbers.Of<T>(SodiumConductance.Value), Numbers.Of<T>(PotassiumConductance.Value), Numbers.Of<T>(LeakConductance.Value));
        var (eNa, eK, eL) = (Numbers.Of<T>(SodiumReversal.Value), Numbers.Of<T>(PotassiumReversal.Value), Numbers.Of<T>(LeakReversal.Value));
        var (am, bm) = (MGate.Opening.Compile<T>(), MGate.Closing.Compile<T>());
        var (ah, bh) = (HGate.Opening.Compile<T>(), HGate.Closing.Compile<T>());
        var (an, bn) = (NGate.Opening.Compile<T>(), NGate.Closing.Compile<T>());
        return (_, y, rate) =>
        {
            var (v, m, h, n) = (y[0], y[1], y[2], y[3]);
            var n2 = n * n;
            rate[0] = (i - gNa * m * m * m * h * (v - eNa) - gK * n2 * n2 * (v - eK) - gL * (v - eL)) / c;
            rate[1] = am(v) * (T.One - m) - bm(v) * m;
            rate[2] = ah(v) * (T.One - h) - bh(v) * h;
            rate[3] = an(v) * (T.One - n) - bn(v) * n;
        };
    }

    /// <summary>The state $(V, m, h, n)$ at the start: the gates in their steady state at <see cref="StartVoltage"/>.</summary>
    public ImmutableArray<T> StartState<T>()
        where T : struct, IFloatingPointIeee754<T>
    {
        var v = Numbers.Of<T>(StartVoltage.Value);
        T Steady(IonGate gate)
        {
            var (a, b) = (gate.Opening.Compile<T>()(v), gate.Closing.Compile<T>()(v));
            return a / (a + b);
        }

        return [v, Steady(MGate), Steady(HGate), Steady(NGate)];
    }

    /// <summary>A numerical run under a constant current: <c>cell.Simulate(10.MicroamperesPerSquareCentimeter(), 50.Milliseconds())</c>.</summary>
    public HodgkinHuxleyRun<double> Simulate(Si<CurrentDensity> current, Si<Duration> duration) => Simulate<double>([(current, duration)]);

    /// <summary>
    /// A numerical run under a current that is constant in steps; each step is integrated on its own, so the jumps cost no
    /// accuracy. A spike is the voltage rising through 0 V (or <paramref name="spikeLevel"/>).
    /// </summary>
    /// <param name="steps">Currents and their durations.</param>
    /// <param name="options">Tolerances; by default relative $10^{-8}$, absolute $10^{-10}$ and steps of at most 0.1 ms.</param>
    /// <param name="spikeLevel">The level of a spike (V).</param>
    public HodgkinHuxleyRun<T> Simulate<T>(ReadOnlySpan<(Si<CurrentDensity> Current, Si<Duration> Duration)> steps,
        IntegrationOptions<T>? options = null, Si<ElectricPotential> spikeLevel = default)
        where T : struct, IFloatingPointIeee754<T>
    {
        options ??= new IntegrationOptions<T>
        {
            RelativeTolerance = T.CreateChecked(1e-8),
            AbsoluteTolerance = T.CreateChecked(1e-10),
            MaximumStep = T.CreateChecked(1e-4),
        };
        var level = spikeLevel.ValueOrNull is { } given ? Numbers.Of<T>(given) : T.Zero;
        var spike = new CrossingEvent<T>((_, y) => y[0] - level, CrossingDirection.Rising);
        var state = StartState<T>();
        var times = ImmutableArray.CreateBuilder<T>();
        var states = ImmutableArray.CreateBuilder<ImmutableArray<T>>();
        var spikes = ImmutableArray.CreateBuilder<T>();
        var clock = T.Zero;
        times.Add(clock);
        states.Add(state);
        foreach (var (current, duration) in steps)
        {
            var length = Numbers.Of<T>(BiologyMath.NotNegative(duration.Value, nameof(steps), "The duration of a step"));
            if (T.IsZero(length))
            {
                continue;
            }

            var run = AdaptiveIntegrator.Integrate(Compile<T>(current), clock, state.AsSpan(), clock + length, options, spike);
            times.AddRange(run.Times.Skip(1));
            states.AddRange(run.States.Skip(1));
            spikes.AddRange(run.Events.Select(e => e.Time));
            state = run.States[^1];
            clock += length;
        }

        return new(this, times.ToImmutable(), states.ToImmutable(), spikes.ToImmutable());
    }
}
