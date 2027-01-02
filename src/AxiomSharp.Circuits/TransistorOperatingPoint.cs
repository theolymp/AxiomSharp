using AxiomSharp.Control;

namespace AxiomSharp.Circuits;

/// <summary>The region of a MOSFET.</summary>
public enum MosfetRegion
{
    /// <summary>$V_{GS} \le V_t$: no current.</summary>
    Cutoff = 1,

    /// <summary>$V_{DS} \lt V_{GS} - V_t$: $I = k(V_{ov} V_{DS} - V_{DS}^2/2)$.</summary>
    Triode,

    /// <summary>$V_{DS} \ge V_{GS} - V_t \gt 0$: $I = k V_{ov}^2/2$.</summary>
    Saturation,
}

/// <summary>The region of a bipolar transistor.</summary>
public enum BipolarRegion
{
    /// <summary>$V_{BE}$ below the junction voltage: no current.</summary>
    Cutoff = 1,

    /// <summary>$I_C = \beta I_B$ with $V_{CE} \ge V_{CE,sat}$.</summary>
    Active,

    /// <summary>$V_{CE} = V_{CE,sat}$ and $I_C \le \beta I_B$.</summary>
    Saturation,
}

/// <summary>Whether the circuit is consistent with an assumed region, and what speaks against it.</summary>
public sealed record RegionCheck<TRegion>(TRegion Region, bool Holds, string Reason)
    where TRegion : struct, Enum;

/// <summary>The DC state of a circuit with one transistor: the linear circuit that replaces it and its solution.</summary>
public abstract class TransistorOperatingPoint
{
    // the solution may carry a letter for a value that contains a root; `_at` inserts it
    private readonly Func<Expression, Expression> _at;

    private protected TransistorOperatingPoint(Circuit circuit, Circuit replaced, DcOperatingPoint solution,
        Func<Expression, Expression>? at = null) =>
        (Original, Replaced, Solution, _at) = (circuit, replaced, solution, at ?? (value => value));

    private protected Circuit Original { get; }

    /// <summary>The linear circuit with the transistor replaced by sources that carry the values found.</summary>
    public Circuit Replaced { get; }

    private protected DcOperatingPoint Solution { get; }

    /// <summary>The voltage of a node or pin against ground.</summary>
    public SiResult<ElectricPotential> Voltage(ConnectionPoint point)
    {
        var node = Original.NodeOf(point);
        return new(node.IsGround ? Expression.Constant(Rational.Zero) : _at(Solution.Voltage(node)));
    }

    /// <summary>The current through a two-terminal part, from its end <c>A</c> to <c>B</c>.</summary>
    public SiResult<ElectricCurrent> Current(TwoTerminal part) => new(_at(Solution.Current(Solved(Original.NameOf(part)))));

    /// <summary>
    /// The linear circuit for small deviations from this point: the transistor becomes a voltage-controlled current source with
    /// its transconductance and its output (and input) resistance. The independent sources stay; a transfer function switches the
    /// others off. No capacitances of the transistor are modelled.
    /// </summary>
    public Circuit SmallSignal(Si<Temperature> temperature = default) => Small((value, _) => value, temperature);

    // the element of the solved circuit with this name
    private protected virtual CircuitElement Solved(string name) => Replaced[name];

    // the small-signal circuit; every value of the transistor passes through `value` with a name for it
    private protected abstract Circuit Small(Func<Expression, string, Expression> value, Si<Temperature> temperature);

    /// <summary>
    /// $H(s) = v_{\text{output}} / v_{\text{source}}$ of the small-signal circuit; the temperature is needed for a bipolar transistor.
    /// </summary>
    public TransferFunction Gain(TwoTerminal source, ConnectionPoint output, Si<Temperature> temperature = default) =>
        SmallSignal(temperature).TransferFunction(Original.NameOf(source), Original.NodeOf(output));

    /// <summary>
    /// The small-signal gain $v_{\text{output}} / v_{\text{source}}$ at frequency zero (capacitors open, inductors shorted), exact
    /// also when $g_m$ contains a square root, where <see cref="Gain"/> has no transfer function with rational coefficients.
    /// </summary>
    /// <exception cref="ArgumentException">The part is not an independent source.</exception>
    public Expression DcGain(TwoTerminal source, ConnectionPoint output, Si<Temperature> temperature = default)
    {
        var name = Original.NameOf(source);
        var values = new Dictionary<string, Expression>();
        var small = Small((value, letter) =>
        {
            values[letter] = value;
            return Expression.Variable(letter);
        }, temperature);
        var one = Expression.Constant(Rational.One);
        var zero = Expression.Constant(Rational.Zero);
        if (small[name] is not (VoltageSource or CurrentSource))
        {
            throw new ArgumentException($"{name} is not an independent source.", nameof(source));
        }

        var elements = small.Elements.Select(e => e switch
        {
            VoltageSource v => v with { Voltage = v.Name == name ? one : zero },
            CurrentSource c => c with { Current = c.Name == name ? one : zero },
            _ => e,
        }).ToArray();
        var node = Original.NodeOf(output);
        if (node.IsGround)
        {
            return zero;
        }

        var result = Circuit.Create(elements).SolveDc().Voltage(node);
        foreach (var (letter, value) in values)
        {
            result = result.Substitute(letter, value);
        }

        return result.Simplify();
    }
}

/// <summary>The operating point of a MOSFET. Signs are those at the terminals: a p-channel device has negative $V_{GS}$ and $I_D$.</summary>
public sealed class MosfetOperatingPoint : TransistorOperatingPoint
{
    private readonly Mosfet _element;
    private readonly Rational _sign;
    private readonly Circuit _solved;

    private protected override CircuitElement Solved(string name) => _solved[name];

    internal MosfetOperatingPoint(Circuit circuit, Mosfet element, Circuit replaced, MosfetRegion region, Expression current,
        Expression gate, Expression drain, Circuit solved, DcOperatingPoint solution, Func<Expression, Expression> at)
        : base(circuit, replaced, solution, at)
    {
        _solved = solved;
        (_element, Region) = (element, region);
        _sign = element.Polarity == TransistorPolarity.Negative ? 1 : -1;
        var sign = Expression.Constant(_sign);
        DrainCurrent = new((sign * current).Simplify());
        GateSourceVoltage = new((sign * gate).Simplify());
        DrainSourceVoltage = new((sign * drain).Simplify());
    }

    /// <summary>The region.</summary>
    public MosfetRegion Region { get; }

    /// <summary>The current into the drain.</summary>
    public SiResult<ElectricCurrent> DrainCurrent { get; }

    /// <summary>$V_{GS}$.</summary>
    public SiResult<ElectricPotential> GateSourceVoltage { get; }

    /// <summary>$V_{DS}$.</summary>
    public SiResult<ElectricPotential> DrainSourceVoltage { get; }

    // |V_GS| - V_t and |V_DS|
    private Expression Overdrive => ((Expression.Constant(_sign) * GateSourceVoltage.Value) - Expression.Constant(_element.Threshold)).Simplify();

    private Expression Across => (Expression.Constant(_sign) * DrainSourceVoltage.Value).Simplify();

    /// <summary>$g_m = \partial I_D/\partial V_{GS}$: $k V_{ov}$ in saturation, $k V_{DS}$ in the triode region, 0 in cutoff.</summary>
    public SiResult<ElectricConductance> Transconductance => new((Region switch
    {
        MosfetRegion.Saturation => Expression.Constant(_element.Factor.Value) * Overdrive,
        MosfetRegion.Triode => Expression.Constant(_element.Factor.Value) * Across,
        _ => Expression.Constant(Rational.Zero),
    }).Simplify());

    /// <summary>
    /// $r_o = 1/(\partial I_D/\partial V_{DS})$: $V_A/I_D$ in saturation, $1/(k(V_{ov}-V_{DS}))$ in the triode region;
    /// <c>null</c> when it is infinite (cutoff, or saturation without Early voltage).
    /// </summary>
    public SiResult<ElectricResistance>? OutputResistance => Region switch
    {
        MosfetRegion.Triode => new((Expression.Constant(Rational.One) / (Expression.Constant(_element.Factor.Value) * (Overdrive - Across))).Simplify()),
        MosfetRegion.Saturation when _element.EarlyVoltage is { } early =>
            new((Expression.Constant(early * _sign) / DrainCurrent.Value).Simplify()),
        _ => null,
    };

    private protected override Circuit Small(Func<Expression, string, Expression> value, Si<Temperature> temperature)
    {
        var elements = Original.Elements.Where(e => e != _element).ToList();
        elements.Add(new VoltageControlledCurrentSource(_element.Name, _element.First, _element.Second, _element.Gate, _element.Second,
            value(Transconductance.Value, "g_m")));
        if (OutputResistance is { } resistance)
        {
            elements.Add(new Resistor($"{_element.Name}_ro", _element.First, _element.Second, value(resistance.Value, "r_o")));
        }

        return Circuit.Create(elements.ToArray());
    }
}

/// <summary>The operating point of a bipolar transistor. Signs are those at the terminals: a pnp device has negative values.</summary>
public sealed class BipolarOperatingPoint : TransistorOperatingPoint
{
    private readonly BipolarTransistor _element;

    internal BipolarOperatingPoint(Circuit circuit, BipolarTransistor element, Circuit replaced, DcOperatingPoint solution, BipolarRegion region,
        Expression baseCurrent, Expression collectorCurrent, Expression baseEmitter, Expression collectorEmitter)
        : base(circuit, replaced, solution)
    {
        (_element, Region) = (element, region);
        BaseCurrent = new(baseCurrent);
        CollectorCurrent = new(collectorCurrent);
        BaseEmitterVoltage = new(baseEmitter);
        CollectorEmitterVoltage = new(collectorEmitter);
    }

    /// <summary>The region.</summary>
    public BipolarRegion Region { get; }

    /// <summary>The current into the base.</summary>
    public SiResult<ElectricCurrent> BaseCurrent { get; }

    /// <summary>The current into the collector.</summary>
    public SiResult<ElectricCurrent> CollectorCurrent { get; }

    /// <summary>$V_{BE}$.</summary>
    public SiResult<ElectricPotential> BaseEmitterVoltage { get; }

    /// <summary>$V_{CE}$.</summary>
    public SiResult<ElectricPotential> CollectorEmitterVoltage { get; }

    // kT/e, exact by the SI definition of k and e
    private static Expression ThermalVoltage(Si<Temperature> temperature)
    {
        var t = temperature.ValueOrNull?.Simplify()
            ?? throw new ArgumentException("The small-signal values of a bipolar transistor need the temperature.", nameof(temperature));
        if (t is ConstantExpression { Value.IsPositive: false })
        {
            throw new ArgumentOutOfRangeException(nameof(temperature), $"The temperature must be positive, not {t}.");
        }

        var factor = new Rational(1_380_649, System.Numerics.BigInteger.Pow(10, 29))
            / new Rational(1_602_176_634, System.Numerics.BigInteger.Pow(10, 28));
        return (Expression.Constant(factor) * t).Simplify();
    }

    private void RequireActive()
    {
        if (Region != BipolarRegion.Active)
        {
            throw new InvalidOperationException($"{_element.Name} is in {Region.ToString().ToLowerInvariant()}: the small-signal model holds in the active region.");
        }
    }

    /// <summary>$g_m = |I_C| / V_T$ with $V_T = kT/e$.</summary>
    public SiResult<ElectricConductance> Transconductance(Si<Temperature> temperature)
    {
        RequireActive();
        var sign = Expression.Constant(new Rational(_element.Polarity == TransistorPolarity.Negative ? 1 : -1));
        return new((sign * CollectorCurrent.Value / ThermalVoltage(temperature)).Simplify());
    }

    /// <summary>$r_\pi = \beta / g_m$.</summary>
    public SiResult<ElectricResistance> InputResistance(Si<Temperature> temperature) =>
        new((Expression.Constant(_element.CurrentGain) / Transconductance(temperature).Value).Simplify());

    /// <summary>$r_o = V_A / |I_C|$; <c>null</c> without Early voltage.</summary>
    public SiResult<ElectricResistance>? OutputResistance
    {
        get
        {
            RequireActive();
            if (_element.EarlyVoltage is not { } early)
            {
                return null;
            }

            var sign = new Rational(_element.Polarity == TransistorPolarity.Negative ? 1 : -1);
            return new((Expression.Constant(early * sign) / CollectorCurrent.Value).Simplify());
        }
    }

    private protected override Circuit Small(Func<Expression, string, Expression> value, Si<Temperature> temperature)
    {
        var elements = Original.Elements.Where(e => e != _element).ToList();
        elements.Add(new VoltageControlledCurrentSource(_element.Name, _element.First, _element.Second, _element.Base, _element.Second,
            value(Transconductance(temperature).Value, "g_m")));
        elements.Add(new Resistor($"{_element.Name}_pi", _element.Base, _element.Second, value(InputResistance(temperature).Value, "r_pi")));
        if (OutputResistance is { } resistance)
        {
            elements.Add(new Resistor($"{_element.Name}_ro", _element.First, _element.Second, value(resistance.Value, "r_o")));
        }

        return Circuit.Create(elements.ToArray());
    }
}
